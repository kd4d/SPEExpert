using System.Net.WebSockets;
using System.Text;

namespace PgTgDataProbe;

/// <summary>Connects to PgTgBridge /data WebSocket and prints meterConfig + meterData (forward power / SWR proof).</summary>
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        string host = "127.0.0.1";
        int port = 4990;
        int seconds = 20;
        bool dumpAll = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is "--host" && i + 1 < args.Length) host = args[++i];
            else if (args[i] is "--port" && i + 1 < args.Length) int.TryParse(args[++i], out port);
            else if (args[i] is "--seconds" && i + 1 < args.Length) int.TryParse(args[++i], out seconds);
            else if (args[i] is "--dump-all" or "-v")
                dumpAll = true;
            else if (args[i] is "-h" or "--help")
            {
                Console.WriteLine("Usage: PgTgDataProbe [--host 127.0.0.1] [--port 4990] [--seconds 20] [--dump-all]");
                return 0;
            }
        }

        var uri = new Uri($"ws://{host}:{port}/data");
        using var ws = new ClientWebSocket();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(5, seconds)));

        Console.WriteLine($"Connecting to {uri} (PgTgBridge must be running)...");
        try
        {
            await ws.ConnectAsync(uri, cts.Token);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Connect failed: {ex.Message}");
            Console.Error.WriteLine("Start PgTgBridge and ensure port 4990 matches Settings (firewall/ACL).");
            return 2;
        }

        Console.WriteLine("Connected. Printing messages until timeout...\n");

        var buf = new byte[64 * 1024];
        int meterDataCount = 0;
        int anyCount = 0;
        try
        {
            while (ws.State == WebSocketState.Open && !cts.IsCancellationRequested)
            {
                var seg = new ArraySegment<byte>(buf);
                WebSocketReceiveResult r;
                try
                {
                    r = await ws.ReceiveAsync(seg, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (r.MessageType == WebSocketMessageType.Close)
                    break;

                if (r.MessageType == WebSocketMessageType.Binary)
                {
                    int lenB = r.Count;
                    while (!r.EndOfMessage)
                    {
                        if (lenB >= buf.Length)
                        {
                            Console.Error.WriteLine("Binary message too large.");
                            break;
                        }

                        var more = await ws.ReceiveAsync(new ArraySegment<byte>(buf, lenB, buf.Length - lenB), cts.Token);
                        lenB += more.Count;
                        r = more;
                    }

                    Console.WriteLine($"--- binary frame ({lenB} bytes) — UTF-8 preview ---");
                    string tryText = Encoding.UTF8.GetString(buf, 0, lenB);
                    Console.WriteLine(tryText.Length > 500 ? tryText[..500] + "…" : tryText);
                    Console.WriteLine();
                    continue;
                }

                if (r.MessageType != WebSocketMessageType.Text)
                    continue;

                int len = r.Count;
                while (!r.EndOfMessage)
                {
                    if (len >= buf.Length)
                    {
                        Console.Error.WriteLine("Message too large; truncating read.");
                        break;
                    }

                    var more = await ws.ReceiveAsync(new ArraySegment<byte>(buf, len, buf.Length - len), cts.Token);
                    len += more.Count;
                    r = more;
                }

                string text = Encoding.UTF8.GetString(buf, 0, len);
                anyCount++;
                if (dumpAll)
                {
                    string preview = text.Length > 400 ? text[..400] + "…" : text;
                    Console.WriteLine($"--- message #{anyCount} ({len} bytes) ---\n{preview}\n");
                }

                if (text.Contains("meterData", StringComparison.OrdinalIgnoreCase)
                    && text.Contains("\"type\"", StringComparison.OrdinalIgnoreCase))
                {
                    meterDataCount++;
                    Console.WriteLine($"--- meterData #{meterDataCount} ---");
                    if (TryExtractReading(text, "AMP_FWD", out var fwd))
                        Console.WriteLine($"  AMP_FWD (forward power): {fwd}");
                    if (TryExtractReading(text, "AMP_RL", out var rl))
                        Console.WriteLine($"  AMP_RL (SWR): {rl}");
                    if (TryExtractReading(text, "AMP_TEMP", out var temp))
                        Console.WriteLine($"  AMP_TEMP: {temp}");
                    Console.WriteLine();
                }
                else if (text.Contains("meterConfig", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("--- meterConfig (truncated) ---");
                    Console.WriteLine(text.Length > 800 ? text[..800] + "…" : text);
                    Console.WriteLine();
                }
                else if (!dumpAll && anyCount <= 3)
                {
                    string preview = text.Length > 200 ? text[..200] + "…" : text;
                    Console.WriteLine($"--- other message #{anyCount} ---\n{preview}\n");
                }
                else if (text.Contains("txFrequency", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"--- txFrequency ---\n{text}\n");
                }
            }
        }
        finally
        {
            if (ws.State == WebSocketState.Open)
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
        }

        Console.WriteLine($"Done. Text messages: {anyCount}, meterData (parsed): {meterDataCount}.");
        if (anyCount == 0)
            Console.WriteLine("No WebSocket text received. Bridge may be stopped, or /data only streams when state is Running.");
        return meterDataCount > 0 ? 0 : (anyCount > 0 ? 0 : 1);
    }

    /// <summary>Very small JSON fragment helper — not a full parser.</summary>
    private static bool TryExtractReading(string json, string meterName, out string value)
    {
        value = "";
        // "AMP_FWD": { ... "value": 123.4
        string key = $"\"{meterName}\"";
        int i = json.IndexOf(key, StringComparison.Ordinal);
        if (i < 0) return false;
        int v = json.IndexOf("\"value\"", i, StringComparison.Ordinal);
        if (v < 0) return false;
        int colon = json.IndexOf(':', v);
        if (colon < 0) return false;
        int start = colon + 1;
        while (start < json.Length && char.IsWhiteSpace(json[start])) start++;
        int end = start;
        if (start < json.Length && json[start] == '"')
        {
            start++;
            end = json.IndexOf('"', start);
            if (end < 0) return false;
            value = json[start..end];
            return true;
        }

        while (end < json.Length && (char.IsDigit(json[end]) || json[end] is '.' or '-' or 'e' or 'E' or '+'))
            end++;
        if (end > start)
        {
            value = json[start..end];
            return true;
        }

        return false;
    }
}
