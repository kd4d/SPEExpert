using System.Net;
using System.Net.Sockets;
using System.Text;

namespace RadioDiscoveryStub;

/// <summary>
/// Broadcasts FlexRadio-style discovery text on UDP so PgTgBridge (and other clients) can see a fake radio.
/// This does NOT implement the SmartSDR TCP/API or VITA streams — only discovery advertisement.
/// See README.md and https://wiki.flexradio.com/flexradio/smartsdr-api-docs/Discovery-protocol
/// </summary>
internal static class Program
{
    private static volatile bool _exit;

    public static int Main(string[] args)
    {
        var o = Options.Parse(args);
        if (o.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            _exit = true;
        };

        string localIp = GetPrimaryIPv4() ?? "127.0.0.1";
        // Flex discovery string shape (newer protocol): key=value pairs, spaces in name → underscores in some builds.
        string payload =
            $"model=FLEX-6600M serial=EMU-{unchecked((uint)Environment.MachineName.GetHashCode()):X8} version=3.7.4 " +
            $"name=SPEExpert_DevEmu callsign=TEST ip={localIp} port={o.ApiTcpPort}";

        byte[] bytes = Encoding.UTF8.GetBytes(payload);

        Console.WriteLine("RadioDiscoveryStub — UDP discovery only (not a full SmartSDR radio).");
        Console.WriteLine($"  Payload every {o.IntervalMs} ms → UDP broadcast port {o.UdpPort}");
        Console.WriteLine($"  Advertised API TCP port: {o.ApiTcpPort} (nothing listens here unless you add a TCP stub).");
        Console.WriteLine($"  Payload: {payload}");
        Console.WriteLine("Ctrl+C to exit.");

        using var udp = new UdpClient();
        udp.EnableBroadcast = true;

        IPEndPoint broadcastEp = new(IPAddress.Broadcast, o.UdpPort);

        while (!_exit)
        {
            try
            {
                udp.Send(bytes, bytes.Length, broadcastEp);
                if (o.Verbose)
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] sent {bytes.Length} bytes");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Send error: {ex.Message}");
            }

            if (o.Once)
                break;

            Thread.Sleep(o.IntervalMs);
        }

        return 0;
    }

    private static string? GetPrimaryIPv4()
    {
        foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up)
                continue;
            if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                continue;
            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                    return ua.Address.ToString();
            }
        }

        return null;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            RadioDiscoveryStub — UDP Flex-style discovery broadcaster for development.

            Usage:
              RadioDiscoveryStub [--udp N] [--interval MS] [--api-port P] [--once] [--verbose] [-h]

            Options:
              --udp N       UDP destination port (default 4992, PgTg RadioDiscovery listens here)
              --interval MS Milliseconds between broadcasts (default 1000)
              --api-port P  TCP port embedded in discovery text (default 4991); no server is started
              --once        Send one packet and exit
              --verbose     Log each send
              -h, --help    This help

            PgTgBridge may still show no meters until a real SmartSDR TCP session exists; this tool
            only helps test whether a fake radio appears in discovery lists.
            """);
    }

    private sealed class Options
    {
        public int UdpPort { get; set; } = 4992;
        public int IntervalMs { get; set; } = 1000;
        public int ApiTcpPort { get; set; } = 4991;
        public bool Once { get; set; }
        public bool Verbose { get; set; }
        public bool ShowHelp { get; set; }

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a is "-h" or "--help" or "/?")
                {
                    o.ShowHelp = true;
                    return o;
                }

                if (a is "--udp" && i + 1 < args.Length && int.TryParse(args[++i], out int up))
                    o.UdpPort = up;
                else if (a is "--interval" && i + 1 < args.Length && int.TryParse(args[++i], out int iv))
                    o.IntervalMs = Math.Max(100, iv);
                else if (a is "--api-port" && i + 1 < args.Length && int.TryParse(args[++i], out int ap))
                    o.ApiTcpPort = ap;
                else if (a is "--once")
                    o.Once = true;
                else if (a is "--verbose" or "-v")
                    o.Verbose = true;
            }

            return o;
        }
    }
}
