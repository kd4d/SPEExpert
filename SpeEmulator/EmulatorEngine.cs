namespace SpeEmulator;

/// <summary>
/// Buffers RX bytes, finds earliest 6-byte SPE-style command anywhere in the stream,
/// strips leading noise, and yields status lines for polls. Hardened against split frames and garbage prefixes.
/// </summary>
internal sealed class EmulatorEngine
{
    private const int MaxBufferBytes = 4096;
    private const int TrimTargetBytes = 1024;

    private readonly List<byte> _rx = new(512);
    private readonly bool _verbose;

    private bool _operate = true;
    private readonly bool _simulateTx;

    private static readonly byte[] StatusPoll = { 0x55, 0x55, 0x55, 0x01, 0x90, 0x90 };
    private static readonly byte[] CmdOperateToggle = { 0x55, 0x55, 0x55, 0x01, 0x0D, 0x0D };
    private static readonly byte[] CmdAntennaToggle = { 0x55, 0x55, 0x55, 0x01, 0x04, 0x04 };
    private static readonly byte[] CmdInputToggle = { 0x55, 0x55, 0x55, 0x01, 0x01, 0x01 };
    private static readonly byte[] CmdTune = { 0x55, 0x55, 0x55, 0x01, 0x09, 0x09 };
    private static readonly byte[] CmdGainToggle = { 0x55, 0x55, 0x55, 0x01, 0x0B, 0x0B };

    private static readonly (byte[] Pattern, CommandKind Kind)[] Order =
    {
        (StatusPoll, CommandKind.StatusPoll),
        (CmdOperateToggle, CommandKind.OperateToggle),
        (CmdAntennaToggle, CommandKind.AntennaToggle),
        (CmdInputToggle, CommandKind.InputToggle),
        (CmdTune, CommandKind.Tune),
        (CmdGainToggle, CommandKind.GainToggle),
    };

    public EmulatorEngine(bool simulateTx, bool verbose)
    {
        _simulateTx = simulateTx;
        _verbose = verbose;
    }

    public void Append(ReadOnlySpan<byte> chunk)
    {
        for (int i = 0; i < chunk.Length; i++)
            _rx.Add(chunk[i]);
    }

    /// <summary>Process all complete commands currently in the buffer; each poll may emit one status line.</summary>
    public void ConsumeCommands(Action<string> sendStatusLine)
    {
        while (true)
        {
            if (!TryFindEarliest(out int index, out CommandKind kind))
            {
                TrimIfOvergrown();
                return;
            }

            if (index > 0)
            {
                if (_verbose)
                    Console.WriteLine($"[SpeEmulator] Discarding {index} bytes before command {kind}");
                _rx.RemoveRange(0, index);
            }

            if (_rx.Count < 6)
                return;

            switch (kind)
            {
                case CommandKind.StatusPoll:
                    sendStatusLine(BuildCsvLine());
                    break;
                case CommandKind.OperateToggle:
                    _operate = !_operate;
                    if (_verbose)
                        Console.WriteLine($"[SpeEmulator] Operate toggle -> {(_operate ? "OPER" : "STBY")}");
                    break;
                case CommandKind.AntennaToggle:
                    if (_verbose) Console.WriteLine("[SpeEmulator] Antenna toggle (no-op state)");
                    break;
                case CommandKind.InputToggle:
                    if (_verbose) Console.WriteLine("[SpeEmulator] Input toggle (no-op state)");
                    break;
                case CommandKind.Tune:
                    if (_verbose) Console.WriteLine("[SpeEmulator] Tune command (no-op state)");
                    break;
                case CommandKind.GainToggle:
                    if (_verbose) Console.WriteLine("[SpeEmulator] Gain toggle (no-op state)");
                    break;
            }

            _rx.RemoveRange(0, 6);
        }
    }

    private bool TryFindEarliest(out int index, out CommandKind kind)
    {
        index = -1;
        kind = default;

        foreach (var (pattern, k) in Order)
        {
            if (pattern.Length == 0) continue;
            if (_rx.Count < pattern.Length) continue;

            for (int i = 0; i <= _rx.Count - pattern.Length; i++)
            {
                if (!MatchAt(i, pattern)) continue;
                if (index < 0 || i < index)
                {
                    index = i;
                    kind = k;
                }
                break;
            }
        }

        return index >= 0;
    }

    private bool MatchAt(int offset, byte[] pattern)
    {
        for (int j = 0; j < pattern.Length; j++)
        {
            if (_rx[offset + j] != pattern[j])
                return false;
        }
        return true;
    }

    private void TrimIfOvergrown()
    {
        if (_rx.Count <= MaxBufferBytes)
            return;

        int sync = FindFirst0x55();
        int dropped;
        if (sync > 0)
        {
            dropped = sync;
            _rx.RemoveRange(0, sync);
        }
        else if (sync == 0)
        {
            dropped = 1;
            _rx.RemoveRange(0, 1);
        }
        else
        {
            dropped = _rx.Count - TrimTargetBytes;
            if (dropped < 1)
                dropped = Math.Min(512, _rx.Count);
            _rx.RemoveRange(0, dropped);
        }

        if (_verbose)
            Console.WriteLine($"[SpeEmulator] Buffer trim: dropped {dropped} bytes, len={_rx.Count}");
    }

    private int FindFirst0x55()
    {
        for (int i = 0; i < _rx.Count; i++)
        {
            if (_rx[i] == 0x55)
                return i;
        }
        return -1;
    }

    private string BuildCsvLine()
    {
        var fields = new string[22];
        for (int i = 0; i < 22; i++)
            fields[i] = "";

        fields[2] = _operate ? "O" : "S";
        fields[3] = _simulateTx ? "T" : "R";
        fields[5] = "A";
        fields[6] = "05";
        fields[7] = "1";
        fields[9] = "5";
        fields[10] = _simulateTx ? "750" : "0";
        fields[11] = "1.2";
        fields[12] = "1.2";
        fields[13] = "48";
        fields[14] = "5";
        fields[15] = "40";
        fields[18] = "N";
        fields[19] = "N";

        return string.Join(",", fields) + "\r\n";
    }

    private enum CommandKind
    {
        StatusPoll,
        OperateToggle,
        AntennaToggle,
        InputToggle,
        Tune,
        GainToggle,
    }
}
