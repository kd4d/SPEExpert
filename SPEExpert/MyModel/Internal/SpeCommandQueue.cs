#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using PgTg.AMP;
using PgTg.Common;
using Timer = System.Timers.Timer;

namespace SPEExpert.MyModel.Internal
{
    /// <summary>Polls status via binary <see cref="SpeProtocol.StatusPoll"/>; applies operate toggle when requested.</summary>
    internal sealed class SpeCommandQueue : IDisposable
    {
        private const string ModuleName = "SpeCommandQueue";

        private readonly ISpeConnection _connection;
        private readonly SpeStatusTracker _tracker;
        private readonly CancellationTokenRegistration _tokenRegistration;

        private Timer? _pollTimer;
        private bool _disposed;
        private int _pollingMs = 500;
        private bool _pendingOperateToggle;

        public SpeCommandQueue(ISpeConnection connection, SpeStatusTracker tracker, CancellationToken cancellationToken)
        {
            _connection = connection;
            _tracker = tracker;

            _tokenRegistration = cancellationToken.Register(() =>
            {
                _pollTimer?.Stop();
            });
        }

        public void Configure(int pollingIntervalMs)
        {
            _pollingMs = pollingIntervalMs > 50 ? pollingIntervalMs : 500;
        }

        public Task StartAsync()
        {
            _pollTimer = new Timer(_pollingMs) { AutoReset = true };
            _pollTimer.Elapsed += (_, _) => OnPollTick();
            _pollTimer.Start();

            _connection.Send(SpeProtocol.StatusPoll);
            return Task.CompletedTask;
        }

        private void OnPollTick()
        {
            if (_disposed || !_connection.IsConnected) return;

            if (_pendingOperateToggle)
            {
                _pendingOperateToggle = false;
                _connection.Send(SpeProtocol.CmdOperateToggle);
            }

            _connection.Send(SpeProtocol.StatusPoll);
        }

        /// <summary>
        /// SPE operate/standby is typically a toggle command; we send one toggle when host state disagrees with last reported state.
        /// </summary>
        public void SetOperateMode(bool operate)
        {
            var current = _tracker.AmpState;
            bool wantOperate = operate;
            bool isOperate = current == AmpOperateState.Operate;

            if (current == AmpOperateState.Unknown)
            {
                Logger.LogVerbose(ModuleName, "SetOperateMode: amp state unknown; ignored until first CSV status");
                return;
            }

            if (wantOperate == isOperate)
                return;

            _pendingOperateToggle = true;
            Logger.LogVerbose(ModuleName, $"Queued operate toggle (want {(operate ? "OPER" : "STBY")}, was {(isOperate ? "OPER" : "STBY")})");
        }

        public void SendPriorityCommand(AmpCommand command, AmpOperateState currentState)
        {
            _ = currentState;
            switch (command)
            {
                case AmpCommand.TX:
                case AmpCommand.TXforTuneCarrier:
                case AmpCommand.RX:
                    Logger.LogVerbose(ModuleName,
                        "Software PTT (AmpCommand) is not mapped to SPE binary commands in this build; use RF/hardware PTT or extend SpeCommandQueue per SPE documentation.");
                    break;
            }
        }

        /// <summary>
        /// Re-initializes the SPE link from the bridge (same as a status poll; no $KEY protocol).
        /// </summary>
        public Task InitializeDeviceAsync()
        {
            if (_connection.IsConnected)
                _connection.Send(SpeProtocol.StatusPoll);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Template parity: sample hardware releases PTT when the radio disconnects. SPE
        /// typically uses hardware PTT; no binary RX command is sent here.
        /// </summary>
        public void ForceReleasesPtt()
        {
            Logger.LogVerbose(ModuleName, "ForceReleasesPtt (no software PTT mapping for SPE serial)");
        }

        public void SetFrequencyKhz(int frequencyKhz)
        {
            Logger.LogVerbose(ModuleName, $"SetFrequencyKhz({frequencyKhz}) not implemented for SPE serial MVP");
        }

        public void Stop()
        {
            _pollTimer?.Stop();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _pollTimer?.Stop();
            _pollTimer?.Dispose();
            _pollTimer = null;
            _tokenRegistration.Dispose();
        }
    }
}
