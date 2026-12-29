using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

if (args.Length == 0 || args[0] == "screen" || args[0] == "list")
    return await ScreenHost.Run(args);

if (args.Length != 2 || !IPAddress.TryParse(args[0], out var address)
    || address.AddressFamily != AddressFamily.InterNetwork || address.Equals(IPAddress.Any)
    || !ushort.TryParse(args[1], out var port) || port == 0)
{
    Console.Error.WriteLine("用法: ExtendScreen.Host <本机 IPv4> <端口 1-65535>");
    return 2;
}

using var listener = new TcpListener(address, port);
try { listener.Start(); }
catch (SocketException ex)
{
    Console.Error.WriteLine($"监听失败: {ex.SocketErrorCode}");
    return 1;
}
Console.WriteLine($"监听中 {listener.LocalEndpoint}");
using var slots = new SemaphoreSlim(8);
while (true)
{
    var client = await listener.AcceptTcpClientAsync();
    if (!slots.Wait(0)) { client.Dispose(); continue; }
    _ = ServeAsync(client, slots);
}

static async Task ServeAsync(TcpClient client, SemaphoreSlim slots)
{
    using var connection = client;
    try
    {
        using var timer = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var stream = client.GetStream();
        var buffer = new byte[4097];
        int used = 0;
        while (true)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(used), timer.Token);
            if (n == 0) return;
            int end = Array.IndexOf(buffer, (byte)'\n', used, n);
            used += n;
            if (end < 0)
            {
                if (used == buffer.Length) throw new InvalidDataException();
                continue;
            }
            // v0.1 permits exactly one client message per connection.
            var version = ParseHello(buffer, end);
            string reply = version == 1
                ? "{\"type\":\"hello_ack\",\"version\":1}\n"
                : "{\"type\":\"error\",\"code\":\"unsupported_version\"}\n";
            await stream.WriteAsync(Encoding.UTF8.GetBytes(reply), timer.Token);
            if (version != 1 || end + 1 != used) return;
            break;
        }
        timer.CancelAfter(Timeout.Infinite);
        Console.WriteLine("握手成功");
        // Only EOF is expected after the handshake.
        if (await stream.ReadAsync(buffer.AsMemory()) > 0) throw new InvalidDataException();
        Console.WriteLine("连接已关闭");
    }
    catch (OperationCanceledException) { Console.WriteLine("握手超时"); }
    catch (Exception e) when (e is IOException or SocketException or JsonException
        or InvalidDataException or DecoderFallbackException or InvalidOperationException)
    {
        Console.WriteLine(e.GetType().Name);
    }
    finally { slots.Release(); }
}

static int ParseHello(byte[] data, int length)
{
    var text = new UTF8Encoding(false, true).GetString(data, 0, length);
    using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowDuplicateProperties = false });
    var root = doc.RootElement;
    if (root.ValueKind != JsonValueKind.Object ||
        !root.TryGetProperty("type", out var type) || !type.ValueEquals("hello") ||
        !root.TryGetProperty("version", out var version) || !version.TryGetInt32(out var v))
        throw new InvalidDataException();
    if (v != 1) return v;
    foreach (string name in new[] { "width", "height" })
        if (!root.TryGetProperty(name, out var value) || !value.TryGetInt32(out int pixels) || pixels <= 0)
            throw new InvalidDataException();
    return v;
}
