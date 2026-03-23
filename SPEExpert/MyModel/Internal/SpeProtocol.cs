#nullable enable

namespace SPEExpert.MyModel.Internal
{
    /// <summary>
    /// Binary command templates observed in community SPE serial integrations (e.g. OH2GEK remote server).
    /// The authoritative specification is SPE's Application Programmer's Guide (see Docs/SPE_PROTOCOL.md).
    /// </summary>
    internal static class SpeProtocol
    {
        /// <summary>Default per SPE documentation; some third-party scripts use 115200 — override in configuration.</summary>
        public const int DefaultBaudRate = 9600;

        /// <summary>Request status (poll). Typically followed by a CSV status line response.</summary>
        public static readonly byte[] StatusPoll = { 0x55, 0x55, 0x55, 0x01, 0x90, 0x90 };

        public static readonly byte[] CmdOperateToggle = { 0x55, 0x55, 0x55, 0x01, 0x0D, 0x0D };
        public static readonly byte[] CmdAntennaToggle = { 0x55, 0x55, 0x55, 0x01, 0x04, 0x04 };
        public static readonly byte[] CmdInputToggle = { 0x55, 0x55, 0x55, 0x01, 0x01, 0x01 };
        public static readonly byte[] CmdTune = { 0x55, 0x55, 0x55, 0x01, 0x09, 0x09 };
        public static readonly byte[] CmdGainToggle = { 0x55, 0x55, 0x55, 0x01, 0x0B, 0x0B };
    }
}
