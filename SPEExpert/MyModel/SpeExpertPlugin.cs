#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PgTg.AMP;
using PgTg.Common;
using PgTg.Plugins;
using PgTg.Plugins.Core;
using SPEExpert.MyModel.Internal;

namespace SPEExpert.MyModel
{
    /// <summary>PgTgBridge plugin for SPE Expert amplifiers (RS-232 / USB serial protocol).</summary>
    [PluginInfo("spe.spe-expert", "SPE Expert Amplifier",
        Version = "0.1.0",
        Manufacturer = "SPE",
        Capability = PluginCapability.Amplifier,
        Description = "SPE Expert amplifier (serial). See README.md and Docs/SPE_PROTOCOL.md.",
        UiSections = PluginUiSection.Tcp | PluginUiSection.Serial | PluginUiSection.Reconnect)]
    public class SpeExpertPlugin : IAmplifierPlugin
    {
        public const string PluginId = "spe.spe-expert";
        private const string ModuleName = "SpeExpertPlugin";

        private readonly CancellationToken _cancellationToken;

        private ISpeConnection? _connection;
        private SpeCommandQueue? _commandQueue;
        private SpeStatusTracker? _statusTracker;
        private SpeExpertConfiguration? _config;

        private PluginConnectionState _lastConnectionState = PluginConnectionState.Disconnected;
        private bool _disableControlsOnDisconnect = true;
        private bool _stopped;
        private bool _disposed;

        #region IDevicePlugin

        public PluginInfo Info { get; } = new PluginInfo
        {
            Id = PluginId,
            Name = "SPE Expert Amplifier",
            Version = "0.1.0",
            Manufacturer = "SPE",
            Capability = PluginCapability.Amplifier,
            Description = "SPE Expert amplifier (serial). See README.md and Docs/SPE_PROTOCOL.md.",
            ConfigurationType = typeof(SpeExpertConfiguration),
            UiSections = PluginUiSection.Tcp | PluginUiSection.Serial | PluginUiSection.Reconnect
        };

        public PluginConnectionState ConnectionState => _connection?.ConnectionState ?? PluginConnectionState.Disconnected;

        public double MeterDisplayMaxPower => SpeConstants.MeterDisplayMaxPower;

        /// <summary>
        /// Set <c>"DisableControlsOnDisconnect": false</c> in plugin JSON if the UI should stay
        /// enabled when disconnected (same pattern as PgTgSamplePlugins SampleAmp).
        /// </summary>
        public bool DisableControlsOnDisconnect => _disableControlsOnDisconnect;

        public event EventHandler<PluginConnectionStateChangedEventArgs>? ConnectionStateChanged;
        public event EventHandler<MeterDataEventArgs>? MeterDataAvailable;
        public event EventHandler? DeviceDataChanged;

        #endregion

        #region IAmplifierPlugin

        public event EventHandler<AmplifierStatusEventArgs>? StatusChanged;

        #endregion

        public SpeExpertPlugin(CancellationToken cancellationToken)
        {
            _cancellationToken = cancellationToken;
        }

        #region Lifecycle

        public Task InitializeAsync(IPluginConfiguration configuration, CancellationToken cancellationToken)
        {
            _config = configuration as SpeExpertConfiguration ?? new SpeExpertConfiguration
            {
                IpAddress = configuration.IpAddress,
                Port = configuration.Port,
                Enabled = configuration.Enabled,
                ReconnectDelayMs = configuration.ReconnectDelayMs,
                ConnectionType = configuration.ConnectionType,
                SerialPort = configuration.SerialPort,
                BaudRate = configuration.BaudRate
            };

            _disableControlsOnDisconnect = _config.DisableControlsOnDisconnect;

            if (_config.ConnectionType != PluginConnectionType.Serial)
            {
                Logger.LogError(ModuleName, "SPE Expert supports serial connection only.");
                throw new InvalidOperationException("SPE Expert requires ConnectionType Serial.");
            }

            var serial = new SpeSerialConnection(_cancellationToken);
            serial.Configure(_config.SerialPort, _config.BaudRate);
            _connection = serial;

            _statusTracker = new SpeStatusTracker();
            _commandQueue = new SpeCommandQueue(_connection, _statusTracker, _cancellationToken);
            _commandQueue.Configure(_config.PollingIntervalRxMs);

            _connection.DataReceived += OnDataReceived;
            _connection.ConnectionStateChanged += OnConnectionStateChanged;

            Logger.LogInfo(ModuleName, $"Serial: {_config.SerialPort} at {_config.BaudRate} baud");
            return Task.CompletedTask;
        }

        public async Task StartAsync()
        {
            Logger.LogVerbose(ModuleName, "StartAsync");
            if (_connection == null || _commandQueue == null || _config == null)
                throw new InvalidOperationException("Plugin not initialized");

            if (_cancellationToken.IsCancellationRequested)
            {
                Logger.LogInfo(ModuleName, "Startup cancelled before start");
                return;
            }

            await _connection.StartAsync();

            if (_cancellationToken.IsCancellationRequested)
            {
                _connection.Stop();
                Logger.LogInfo(ModuleName, "Startup cancelled after connection start");
                return;
            }

            await _commandQueue.StartAsync();

            if (!_cancellationToken.IsCancellationRequested)
                Logger.LogInfo(ModuleName, "Plugin started");
        }

        public Task StopAsync()
        {
            if (_stopped) return Task.CompletedTask;

            Logger.LogInfo(ModuleName, "Stopping plugin");

            _statusTracker?.ZeroMeterValues();
            RaiseMeterDataEvent();

            _commandQueue?.Stop();

            if (_connection != null)
            {
                _connection.DataReceived -= OnDataReceived;
                _connection.ConnectionStateChanged -= OnConnectionStateChanged;
                _connection.Stop();
            }

            _stopped = true;
            Logger.LogInfo(ModuleName, "Plugin stopped");
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (!_stopped)
            {
                try
                {
                    StopAsync().Wait(TimeSpan.FromSeconds(5));
                }
                catch (Exception ex)
                {
                    Logger.LogError(ModuleName, $"StopAsync during Dispose: {ex.Message}");
                }
            }

            _commandQueue?.Dispose();

            if (_connection != null)
            {
                _connection.DataReceived -= OnDataReceived;
                _connection.ConnectionStateChanged -= OnConnectionStateChanged;
                _connection.Stop();
                _connection.Dispose();
            }
        }

        #endregion

        #region IDevicePlugin Wakeup/Shutdown

        public async Task WakeupDeviceAsync()
        {
            if (_connection?.IsConnected == true && _commandQueue != null)
            {
                Logger.LogInfo(ModuleName, "WakeupDeviceAsync: device refresh (status poll)");
                await _commandQueue.InitializeDeviceAsync();
            }
        }

        public Task ShutdownDeviceAsync()
        {
            return Task.CompletedTask;
        }

        #endregion

        #region IDevicePlugin Device Control

        public Dictionary<string, object> GetDeviceData()
        {
            return _statusTracker?.GetDeviceData() ?? new Dictionary<string, object>();
        }

        // GetDeviceControlDefinition / SendDeviceCommand — use IDevicePlugin defaults (null / false).
        // SPE uses binary frames; SampleAmp-style LED definitions are not applicable without a
        // documented text command mapping.

        #endregion

        #region IAmplifierPlugin

        public AmplifierStatusData GetStatus()
        {
            return _statusTracker?.GetAmplifierStatus() ?? new AmplifierStatusData();
        }

        public void SendPriorityCommand(AmpCommand command)
        {
            if (_commandQueue == null || _statusTracker == null) return;
            _commandQueue.SendPriorityCommand(command, _statusTracker.AmpState);
        }

        public void SetFrequencyKhz(int frequencyKhz)
        {
            _commandQueue?.SetFrequencyKhz(frequencyKhz);
        }

        public void SetRadioConnected(bool connected)
        {
            if (!connected && _commandQueue != null)
            {
                _commandQueue.ForceReleasesPtt();
                Logger.LogVerbose(ModuleName, "Radio disconnected (SPE uses hardware PTT; safety hook invoked)");
            }
        }

        public void SetOperateMode(bool operate)
        {
            _commandQueue?.SetOperateMode(operate);
            Logger.LogVerbose(ModuleName, $"SetOperateMode({operate})");
        }

        public void SetRadioPtt(bool isPtt)
        {
            if (_statusTracker != null && _statusTracker.SetRadioPtt(isPtt))
                RaiseMeterDataEvent();
        }

        public void SetTransmitMode(string mode)
        {
        }

        #endregion

        #region Handlers

        private void OnDataReceived(string line)
        {
            if (_statusTracker == null) return;

            if (!SpeCsvStatusParser.TryParse(line, out var parsed))
            {
                var preview = line.Length <= 160 ? line : line.Substring(0, 160) + "…";
                Logger.LogVerbose(ModuleName, $"CSV parse failed (len={line.Length}): {preview}");
                return;
            }

            bool changed = _statusTracker.ApplyParse(parsed);
            if (changed)
            {
                var status = _statusTracker.GetAmplifierStatus();
                status.WhatChanged = AmplifierStatusChange.General;
                StatusChanged?.Invoke(this, new AmplifierStatusEventArgs(status, PluginId));

                DeviceDataChanged?.Invoke(this, EventArgs.Empty);
            }

            RaiseMeterDataEvent();
        }

        private void OnConnectionStateChanged(PluginConnectionState state)
        {
            var previous = _lastConnectionState;
            _lastConnectionState = state;
            ConnectionStateChanged?.Invoke(this, new PluginConnectionStateChangedEventArgs(previous, state));

            if (state == PluginConnectionState.Connected)
                Logger.LogInfo(ModuleName, "Connected to device");
            else if (state == PluginConnectionState.Reconnecting)
                Logger.LogInfo(ModuleName, "Reconnecting to device");
            else if (state == PluginConnectionState.Disconnected)
                Logger.LogInfo(ModuleName, "Disconnected from device");
        }

        private void RaiseMeterDataEvent()
        {
            if (_statusTracker == null) return;

            var readings = _statusTracker.GetMeterReadings();
            bool isTransmitting = _statusTracker.IsPtt || _statusTracker.RadioPtt;
            MeterDataAvailable?.Invoke(this, new MeterDataEventArgs(readings, isTransmitting, PluginId));
        }

        #endregion
    }
}
