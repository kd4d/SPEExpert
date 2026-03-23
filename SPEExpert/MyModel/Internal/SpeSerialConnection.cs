#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PgTg.Common;
using PgTg.Plugins.Core;

namespace SPEExpert.MyModel.Internal
{
    /// <summary>
    /// RS-232 connection: sends binary command frames; receives UTF-8 text lines (comma-separated status).
    /// </summary>
    internal sealed class SpeSerialConnection : ISpeConnection
    {
        private const string ModuleName = "SpeSerialConnection";

        private readonly CancellationToken _cancellationToken;
        private readonly object _lock = new();

        private SerialPort? _serialPort;
        private string _portName = string.Empty;
        private int _baudRate = SpeProtocol.DefaultBaudRate;
        private bool _isRunning;
        private bool _disposed;
        private readonly List<byte> _rxBuffer = new(512);

        public event Action<string>? DataReceived;
        public event Action<PluginConnectionState, PluginConnectionState>? ConnectionStateChanged;

        public PluginConnectionState ConnectionState { get; private set; } = PluginConnectionState.Disconnected;

        public bool IsConnected
        {
            get
            {
                lock (_lock)
                {
                    return _serialPort?.IsOpen == true;
                }
            }
        }

        public SpeSerialConnection(CancellationToken cancellationToken)
        {
            _cancellationToken = cancellationToken;
        }

        public void Configure(string portName, int baudRate)
        {
            _portName = portName;
            _baudRate = baudRate > 0 ? baudRate : SpeProtocol.DefaultBaudRate;
        }

        public Task StartAsync()
        {
            if (_isRunning) return Task.CompletedTask;

            _isRunning = true;
            _ = ConnectAndListenAsync();
            return Task.CompletedTask;
        }

        public void Stop()
        {
            _isRunning = false;
            Disconnect();
        }

        public bool Send(byte[] data)
        {
            if (data == null || data.Length == 0) return false;
            if (!IsConnected || _serialPort == null) return false;

            try
            {
                _serialPort.Write(data, 0, data.Length);
                return true;
            }
            catch (InvalidOperationException ex)
            {
                Logger.LogError(ModuleName, $"Send Error (port not open): {ex.Message}");
                return false;
            }
            catch (TimeoutException ex)
            {
                Logger.LogError(ModuleName, $"Send Timeout: {ex.Message}");
                return false;
            }
            catch (Exception ex)
            {
                Logger.LogVerbose(ModuleName, $"Error sending to device: {ex.Message}");
                return false;
            }
        }

        private async Task ConnectAndListenAsync()
        {
            while (_isRunning && !_cancellationToken.IsCancellationRequested)
            {
                try
                {
                    SetConnectionState(PluginConnectionState.Connecting);

                    lock (_lock)
                    {
                        _serialPort = new SerialPort(_portName, _baudRate, Parity.None, 8, StopBits.One)
                        {
                            ReadTimeout = 500,
                            WriteTimeout = 500,
                            Handshake = Handshake.None,
                            DtrEnable = true,
                            RtsEnable = true,
                            Encoding = Encoding.UTF8
                        };
                    }

                    Logger.LogInfo(ModuleName, $"Opening serial {_portName} at {_baudRate} baud");
                    _serialPort.Open();

                    if (_serialPort.IsOpen)
                    {
                        SetConnectionState(PluginConnectionState.Connected);
                        Logger.LogInfo(ModuleName, $"Serial open: {_portName}");

                        _serialPort.DataReceived += OnSerialDataReceived;

                        while (_isRunning && !_cancellationToken.IsCancellationRequested && _serialPort?.IsOpen == true)
                        {
                            await Task.Delay(100, _cancellationToken);
                        }

                        if (_serialPort != null)
                            _serialPort.DataReceived -= OnSerialDataReceived;
                    }
                    else
                    {
                        Logger.LogError(ModuleName, $"Failed to open {_portName}");
                        SetConnectionState(PluginConnectionState.Disconnected);
                        CleanupConnection();
                    }
                }
                catch (ObjectDisposedException) { break; }
                catch (OperationCanceledException) { break; }
                catch (UnauthorizedAccessException ex)
                {
                    Logger.LogError(ModuleName, $"Port {_portName} access denied: {ex.Message}");
                    SetConnectionState(PluginConnectionState.Reconnecting);
                    CleanupConnection();
                }
                catch (IOException ex)
                {
                    Logger.LogVerbose(ModuleName, $"Serial open failed: {ex.Message}");
                    SetConnectionState(PluginConnectionState.Reconnecting);
                    CleanupConnection();
                }
                catch (Exception ex)
                {
                    Logger.LogError(ModuleName, $"Connection error: {ex.Message}");
                    SetConnectionState(PluginConnectionState.Reconnecting);
                    CleanupConnection();
                }

                if (_isRunning && !_cancellationToken.IsCancellationRequested)
                    await Task.Delay(2000, _cancellationToken);
            }
        }

        private void OnSerialDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            if (_serialPort == null || !_serialPort.IsOpen) return;

            try
            {
                int n = _serialPort.BytesToRead;
                if (n <= 0) return;

                var chunk = new byte[n];
                int read = _serialPort.Read(chunk, 0, n);
                if (read <= 0) return;

                lock (_rxBuffer)
                {
                    for (int i = 0; i < read; i++)
                        _rxBuffer.Add(chunk[i]);

                    ExtractLines();
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ModuleName, $"Error reading serial: {ex.Message}");
            }
        }

        private void ExtractLines()
        {
            while (true)
            {
                int nl = -1;
                for (int i = 0; i < _rxBuffer.Count; i++)
                {
                    if (_rxBuffer[i] == (byte)'\n')
                    {
                        nl = i;
                        break;
                    }
                }

                if (nl < 0)
                    break;

                int end = nl;
                if (end > 0 && _rxBuffer[end - 1] == (byte)'\r')
                    end--;

                if (end > 0)
                {
                    string line = Encoding.UTF8.GetString(_rxBuffer.GetRange(0, end).ToArray());
                    DataReceived?.Invoke(line);
                }

                _rxBuffer.RemoveRange(0, nl + 1);
            }

            if (_rxBuffer.Count > 65536)
            {
                Logger.LogWarning(ModuleName, "Receive buffer overflow; clearing.");
                _rxBuffer.Clear();
            }
        }

        private void Disconnect()
        {
            SetConnectionState(PluginConnectionState.Disconnected);
            CleanupConnection();
        }

        private void CleanupConnection()
        {
            lock (_lock)
            {
                try
                {
                    if (_serialPort != null)
                    {
                        _serialPort.DataReceived -= OnSerialDataReceived;
                        if (_serialPort.IsOpen)
                            _serialPort.Close();
                        _serialPort.Dispose();
                    }
                }
                catch { }
                _serialPort = null;
            }

            lock (_rxBuffer)
            {
                _rxBuffer.Clear();
            }
        }

        private void SetConnectionState(PluginConnectionState state)
        {
            if (ConnectionState != state)
            {
                var previous = ConnectionState;
                ConnectionState = state;
                ConnectionStateChanged?.Invoke(previous, state);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _isRunning = false;
            CleanupConnection();

            DataReceived = null;
            ConnectionStateChanged = null;
        }
    }
}
