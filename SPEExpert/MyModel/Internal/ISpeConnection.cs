#nullable enable

using System;
using System.Threading.Tasks;
using PgTg.Plugins.Core;

namespace SPEExpert.MyModel.Internal
{
    /// <summary>Serial transport for SPE Expert binary commands and CSV status lines.</summary>
    internal interface ISpeConnection : IDisposable
    {
        event Action<string>? DataReceived;
        event Action<PluginConnectionState, PluginConnectionState>? ConnectionStateChanged;

        PluginConnectionState ConnectionState { get; }
        bool IsConnected { get; }

        void Configure(string portName, int baudRate);

        Task StartAsync();

        void Stop();

        /// <summary>Send a raw binary frame to the amplifier.</summary>
        bool Send(byte[] data);
    }
}
