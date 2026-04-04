#nullable enable

using PgTg.Common;
using PgTg.Plugins.Core;

namespace SPEExpert.MyModel
{
    /// <summary>PgTgBridge configuration for SPE Expert serial plugin.</summary>
    public class SpeExpertConfiguration : IAmplifierConfiguration
    {
        public string PluginId { get; set; } = SpeExpertPlugin.PluginId;
        public bool Enabled { get; set; }
        public PluginConnectionType ConnectionType { get; set; } = PluginConnectionType.Serial;
        public string IpAddress { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 8080;
        public string SerialPort { get; set; } = "COM1";
        public int BaudRate { get; set; } = 9600;
        public int ReconnectDelayMs { get; set; } = 5000;
        public bool TcpSupported { get; set; } = true;
        public bool SerialSupported { get; set; } = true;
        public bool WolSupported { get; set; }
        public bool SkipDeviceWakeup { get; set; }
        public bool DisableControlsOnDisconnect { get; set; } = true;

        public int PollingIntervalRxMs { get; set; } = 500;
        public int PollingIntervalTxMs { get; set; } = 250;
        public int PttWatchdogIntervalMs { get; set; } = 5000;
    }
}
