using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

internal static class ScreenHost
{
    private static readonly SemaphoreSlim Single = new(1);
    private static string pin = NewPin();
    private static string? resume;
    private static long disconnectedAt;
    private static string NewPin() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString()
        + RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

    private static X509Certificate2 Certificate(IPAddress ip)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=ExtendScreen", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(ip);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new("1.3.6.1.5.5.7.3.1") }, false));
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
        return X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx), null, OperatingSystem.IsWindows() ? X509KeyStorageFlags.UserKeySet : X509KeyStorageFlags.EphemeralKeySet);
    }

    private static void ListSources(List<ScreenInfo> monitors)
    {
        Console.WriteLine("0   动态测试图");
        if (monitors.Count == 1)
            Console.WriteLine("extend   临时启用唯一副屏，断开后恢复（需预装显示驱动）");
        for (int i = 0; i < monitors.Count; i++) Console.WriteLine($"{i+1}   {monitors[i]}");
        Console.WriteLine("可用地址");
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up))
            foreach (var a in nic.GetIPProperties().UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
                Console.WriteLine($"{a.Address}   {nic.Name}");
    }

    public static async Task<int> Run(string[] args, HostPanel? panel = null, CancellationToken shutdown = default)
    {
        if (panel == null) Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine(StreamStats.FastScale ? "实验模式 · FFmpeg 快速缩放" :
            StreamStats.Enabled ? "诊断模式 · 原版播放与缩放" : "原版播放 · 统计关闭");
        var monitors = Displays.List();
        if (args.Length == 0 || args[0] == "list")
        {
            ListSources(monitors);
            if (args.Length != 0) return 0;
            Console.Write("本机 IPv4 地址（回车仅本机测试）> ");
            string ip = Console.ReadLine()?.Trim() ?? "";
            Console.Write("画面编号（回车使用测试图）> ");
            string source = Console.ReadLine()?.Trim() ?? "";
            Console.Write("允许平板点击和滚动？输入 YES 启用，回车关闭 > ");
            args = ["screen", ip == "" ? "127.0.0.1" : ip, source == "" ? "0" : source, "47832"];
            if (Console.ReadLine() == "YES") args = [..args, "--touch"];
        }
        bool temporary = args.Length >= 3 && args[2] == "extend";
        if (temporary && monitors.Count != 1)
        {
            Console.Error.WriteLine("临时扩展要求初始布局为单屏。已有副屏请直接选择编号。");
            return 2;
        }
        if (args.Length is < 3 or > 5 || !IPAddress.TryParse(args[1], out var addr)
            || addr.AddressFamily != AddressFamily.InterNetwork || addr.Equals(IPAddress.Any)
            || !int.TryParse(temporary ? "0" : args[2], out int index) || index < 0 || index > monitors.Count
            || !ushort.TryParse(args.Length >= 4 ? args[3] : "47832", out var port) || port == 0
            || (args.Length == 5 && args[4] != "--touch"))
        {
            Console.Error.WriteLine("screen <本机 IPv4> <画面编号> [端口] [--touch]");
            return 2;
        }
        var selected = index == 0 ? ScreenInfo.Pattern : monitors[index-1];
        if (panel != null && selected != panel.Expected)
            throw new InvalidOperationException("屏幕布局已变化，请刷新后重新选择。");
        if (selected.Primary) { Console.Error.WriteLine("不能共享主屏。请先在 Windows 设置中扩展桌面。"); return 2; }
        bool touch = (temporary || index != 0) && args.Length == 5;
        pin = NewPin();
        resume = null;
        disconnectedAt = 0;
        using var cert = Certificate(addr);
        var builder = WebApplication.CreateSlimBuilder(Array.Empty<string>());
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Limits.MaxConcurrentConnections = 32;
            k.Limits.MaxConcurrentUpgradedConnections = 12;
            k.Limits.MaxRequestBodySize = 1024;
            k.Listen(addr, port, l =>
            {
                l.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
                l.UseHttps(cert);
            });
        });
        builder.Services.AddRateLimiter(o => o.AddFixedWindowLimiter("join", l =>
        {
            l.PermitLimit = 12;
            l.Window = TimeSpan.FromMinutes(1);
            l.QueueLimit = 0;
        }));
        await using var app = builder.Build();
        string host = $"{addr}:{port}";
        string origin = $"https://{host}";
        app.Use(async (ctx, next) =>
        {
            if (ctx.Request.Host.Value != host) { ctx.Response.StatusCode = 403; return; }
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.Headers.ContentSecurityPolicy = $"default-src 'self'; connect-src wss://{host}; media-src blob:; img-src blob: data:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            await next();
        });
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(5), KeepAliveTimeout = TimeSpan.FromSeconds(10) });
        app.UseRateLimiter();
        foreach (var file in new[] { "index.html", "app.js", "style.css" })
        {
            var assembly = typeof(ScreenHost).Assembly;
            using var stream = assembly.GetManifestResourceStream(assembly.GetManifestResourceNames().Single(n => n.EndsWith(".Viewer." + file)))!;
            using var reader = new StreamReader(stream);
            string body = reader.ReadToEnd();
            string mime = file.EndsWith("js") ? "text/javascript" : file.EndsWith("css") ? "text/css" : "text/html";
            app.MapGet(file == "index.html" ? "/" : "/" + file, () => Results.Text(body, mime));
        }
        app.MapGet("/view", async (HttpContext ctx) =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest || ctx.Request.Headers.Origin.ToString() != origin)
            { ctx.Response.StatusCode = 403; return; }
            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, app.Lifetime.ApplicationStopping);
            try { await Session(ws, selected, temporary, touch, stop, panel, ctx.Connection.RemoteIpAddress?.ToString() ?? ""); }
            catch (EndOfStreamException) { Console.WriteLine("平板已断开"); }
            catch (Exception e)
            {
                Console.WriteLine($"会话结束 · {e.GetType().Name}");
                if (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
                    Console.WriteLine(e.Message);
                if (ws.State == WebSocketState.Open)
                {
                    using var timeout = new CancellationTokenSource(1000);
                    try { await ws.CloseOutputAsync(WebSocketCloseStatus.InternalServerError, "stream stopped", timeout.Token); }
                    catch (Exception) { ws.Abort(); }
                }
            }
        }).RequireRateLimiting("join");
        try
        {
            await app.StartAsync(shutdown);
            panel?.Ready(origin, cert.GetCertHashString(HashAlgorithmName.SHA256), pin);
            Console.WriteLine($"ExtendScreen   {(temporary ? "临时扩展" : index == 0 ? "测试图" : selected.ToString())}   触控 {(touch ? "开" : "关")}");
            Console.WriteLine(origin);
            Console.WriteLine($"TLS SHA256 {cert.GetCertHashString(HashAlgorithmName.SHA256)}");
            Console.WriteLine($"PIN {pin}");
            Console.WriteLine("请先在平板核对证书指纹。Ctrl+C 停止并撤销配对。");
            await app.WaitForShutdownAsync(shutdown);
            return 0;
        }
        catch (IOException e) when (panel == null) { Console.Error.WriteLine(e.Message); return 1; }
    }

    private static async Task<JsonElement> Read(WebSocket ws, CancellationToken token)
    {
        byte[] buf = new byte[1024];
        int used = 0;
        while (used < buf.Length)
        {
            var r = await ws.ReceiveAsync(buf.AsMemory(used), token);
            if (r.MessageType == WebSocketMessageType.Close) throw new EndOfStreamException();
            if (r.MessageType != WebSocketMessageType.Text) throw new InvalidDataException();
            used += r.Count;
            if (r.EndOfMessage)
                return JsonSerializer.Deserialize<JsonElement>(buf.AsSpan(0, used), new JsonSerializerOptions { MaxDepth = 4, AllowDuplicateProperties = false });
        }
        throw new InvalidDataException();
    }

    private static async Task Session(WebSocket ws, ScreenInfo screen, bool temporary, bool touch, CancellationTokenSource stop, HostPanel? panel, string peer)
    {
        var token = stop.Token;
        stop.CancelAfter(8000);
        var request = await Read(ws, token);
        string? key = request.GetProperty("key").GetString();
        string mode = request.GetProperty("mode").GetString() ?? "";
        int width = request.GetProperty("width").GetInt32(), fps = request.GetProperty("fps").GetInt32();
        if (mode is not ("auto" or "cpu" or "jpeg") || width is not (1400 or 2100 or 2800 or 4096) ||
            fps is not (15 or 30 or 60)) throw new InvalidDataException();
        if (!await Single.WaitAsync(1800, token))
        {
            await ws.CloseOutputAsync((WebSocketCloseStatus)4009, "busy", token);
            return;
        }
        try
        {
            if (string.IsNullOrEmpty(key) || (key != pin && (key != resume || Environment.TickCount64 - disconnectedAt > 60000)))
            {
                await ws.CloseOutputAsync((WebSocketCloseStatus)4003, "pairing failed", token);
                return;
            }
            stop.CancelAfter(Timeout.Infinite);
            if (temporary || screen != ScreenInfo.Pattern)
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
                wait.CancelAfter(30000);
                string description = $"{peer}  ·  {(temporary ? "临时副屏" : screen.ToString())}  ·  触控 {(touch ? "开" : "关")}";
                bool allowed;
                if (panel != null) allowed = await panel.Confirm(description, wait.Token);
                else
                {
                    while (Console.KeyAvailable) Console.ReadKey(true);
                    Console.WriteLine($"请求共享 {description}。30 秒内输入 Y 确认。");
                    while (!Console.KeyAvailable) await Task.Delay(100, wait.Token);
                    allowed = Console.ReadKey(true).Key == ConsoleKey.Y;
                }
                if (!allowed || wait.IsCancellationRequested)
                {
                    await ws.CloseOutputAsync((WebSocketCloseStatus)4004, "denied", token);
                    return;
                }
            }
            if (key == pin)
            {
                resume = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                pin = NewPin();
                panel?.NextPin(pin);
                Console.WriteLine($"新设备配对 PIN {pin}");
            }
            await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { resume }), WebSocketMessageType.Text, true, token);
            using var desktop = temporary ? await TemporaryDesktop.Open(token) : null;
            if (desktop != null) screen = desktop.Monitor;
            disconnectedAt = 0;
            panel?.State("正在启动编码器");
            var send = Capture.Stream(ws, screen, mode, width, fps, touch, token, panel);
            var input = Controls(ws, screen, touch, token);
            var monitor = Watch(screen, token);
            var ended = await Task.WhenAny(send, input, monitor);
            disconnectedAt = Environment.TickCount64;
            await stop.CancelAsync();
            try { await Task.WhenAll(send, input, monitor); }
            catch { await ended; throw; }
        }
        finally { panel?.State("等待平板连接"); Single.Release(); }
    }

    private static async Task Watch(ScreenInfo screen, CancellationToken ct)
    {
        while (Displays.Available(screen)) await Task.Delay(200, ct);
        throw new IOException("显示布局已变化");
    }

    private static async Task Controls(WebSocket ws, ScreenInfo screen, bool touch, CancellationToken ct)
    {
        while (true)
        {
            var msg = await Read(ws, ct);
            if (!touch) throw new InvalidDataException();
            Displays.Point(screen, msg.GetProperty("kind").GetString() ?? "",
                msg.GetProperty("x").GetDouble(), msg.GetProperty("y").GetDouble());
            await Task.Delay(30, ct);
        }
    }
}
