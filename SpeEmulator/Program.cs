using System.IO.Ports;
using System.Text;

namespace SpeEmulator;

internal static class Program
{
    private static volatile bool _exit;

    private static int Main(string[] args)
    {
        if (!TryParseArgs(args, out var options))
            return 1;

        if (options.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        Console.OutputEncoding = Encoding.UTF8;
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            _exit = true;
        };

        Console.WriteLine($"SpeEmulator on {options.Port} @ {options.Baud} baud (Ctrl+C to exit)");
        if (options.SimulateTx)
            Console.WriteLine("TX simulation: ON (CSV field TX + forward power)");
        if (options.Verbose)
            Console.WriteLine("Verbose: ON");

        SerialPort? sp = null;
        try
        {
            sp = new SerialPort(options.Port, options.Baud, Parity.None, 8, StopBits.One)
            {
                Handshake = Handshake.None,
                DtrEnable = true,
                RtsEnable = true,
                ReadTimeout = 50,
                WriteTimeout = 500,
                Encoding = Encoding.UTF8
            };
            sp.Open();
            sp.DiscardInBuffer();
            sp.DiscardOutBuffer();
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.Error.WriteLine($"Cannot open {options.Port}: {ex.Message} (port in use or access denied?)");
            return 2;
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"Invalid serial settings: {ex.Message}");
            return 2;
        }
        catch (IOException ex)
        {
            Console.Error.WriteLine($"Serial I/O error: {ex.Message}");
            return 2;
        }

        using (sp)
        {
            var engine = new EmulatorEngine(options.SimulateTx, options.Verbose);
            var buf = new byte[512];

            while (!_exit)
            {
                try
                {
                    int n = sp.BytesToRead;
                    if (n > 0)
                    {
                        int r = sp.Read(buf, 0, Math.Min(n, buf.Length));
                        if (r > 0)
                        {
                            engine.Append(buf.AsSpan(0, r));
                            engine.ConsumeCommands(line => sp.Write(line));
                        }
                    }
                    else
                    {
                        Thread.Sleep(5);
                    }
                }
                catch (TimeoutException)
                {
                    // ReadTimeout can surface; continue
                }
                catch (IOException ex) when (!_exit)
                {
                    Console.Error.WriteLine($"Serial I/O: {ex.Message}");
                    Thread.Sleep(250);
                }
            }
        }

        Console.WriteLine("Exiting.");
        return 0;
    }

    private sealed class Options
    {
        public string Port { get; set; } = "COM2";
        public int Baud { get; set; } = 9600;
        public bool SimulateTx { get; set; }
        public bool Verbose { get; set; }
        public bool ShowHelp { get; set; }
    }

    private static bool TryParseArgs(string[] args, out Options o)
    {
        o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a is "-h" or "--help" or "/?")
            {
                o.ShowHelp = true;
                return true;
            }
            if (a is "--port" or "-p" && i + 1 < args.Length)
                o.Port = args[++i];
            else if (a is "--baud" or "-b" && i + 1 < args.Length)
            {
                if (!int.TryParse(args[++i], out int b) || b < 300 || b > 230400)
                {
                    Console.Error.WriteLine("Invalid --baud (use 300..230400).");
                    return false;
                }
                o.Baud = b;
            }
            else if (a is "--tx" or "--simulate-tx")
                o.SimulateTx = true;
            else if (a is "-v" or "--verbose")
                o.Verbose = true;
            else if (!a.StartsWith("-", StringComparison.Ordinal))
                o.Port = a;
        }

        if (string.IsNullOrWhiteSpace(o.Port))
        {
            Console.Error.WriteLine("COM port is required.");
            return false;
        }

        return true;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            SpeEmulator — SPE-style serial peer for development (CSV status response to poll bytes).

            Usage:
              SpeEmulator [--port COMn] [--baud N] [--tx] [--verbose] [COMn]
              SpeEmulator --help

            Options:
              -p, --port COMn   Serial port (default COM2)
              -b, --baud N      Baud rate (default 9600)
              --tx              Simulate transmit in CSV (T + forward power)
              -v, --verbose     Log buffer trims and command handling
              -h, --help        Show this help

            Example:
              dotnet run --project SpeEmulator -- --port COM10 --baud 9600 --verbose
            """);
    }
}
