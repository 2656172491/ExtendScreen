using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;

internal static class Capture
{
    private static string? FindFfmpeg()
    {
        var name = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
        foreach (var dir in dirs.Prepend(AppContext.BaseDirectory))
        {
            if (!Path.IsPathFullyQualified(dir)) continue;
            var path = Path.Combine(dir, name);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    internal static ProcessStartInfo Command(ScreenInfo source, int width, int height, int rate, string encoder)
    {
        var exe = FindFfmpeg() ?? throw new FileNotFoundException("需要 FFmpeg");
        var p = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = StreamStats.Enabled, CreateNoWindow = true
        };
        void Add(params string[] args) { foreach (var a in args) p.ArgumentList.Add(a); }
        Add("-nostdin", "-hide_banner", "-loglevel", StreamStats.Enabled ? "info" : "error", "-filter_threads", "2");
        if (source == ScreenInfo.Pattern)
            Add("-re", "-f", "lavfi", "-i", $"testsrc2=size={source.Width}x{source.Height}:rate={rate}");
        else
            Add("-f", "gdigrab", "-draw_mouse", "1", "-framerate", rate.ToString(),
                "-offset_x", source.X.ToString(), "-offset_y", source.Y.ToString(),
                "-video_size", $"{source.Width}x{source.Height}", "-i", "desktop");
        string scale = StreamStats.FastScale ? "fast_bilinear" : "lanczos";
        string probe = StreamStats.Enabled ? "showinfo@capture=checksum=0," : "";
        Add("-an", "-vf", $"{probe}scale={width}:{height}:flags={scale},setsar=1");
        if (StreamStats.Enabled) Add("-nostats", "-stats_enc_post", "pipe:2", "-stats_enc_post_fmt", "ESpacket:{n}");
        if (encoder == "mjpeg")
            Add("-c:v", "mjpeg", "-q:v", "4", "-threads", "2", "-pix_fmt", "yuvj420p", "-f", "image2pipe");
        else
        {
            int kbps = Math.Clamp(width * height / 1000 * rate / 9, 3000, 42000);
            Add("-pix_fmt", "yuv420p", "-c:v", encoder, "-profile:v", "main", "-bf", "0",
                "-g", rate.ToString(), "-b:v", $"{kbps}k", "-maxrate", $"{kbps}k", "-bufsize", $"{kbps / 2}k");
            if (encoder == "h264_nvenc")
                Add("-preset", "p2", "-tune", "ull", "-rc", "cbr", "-zerolatency", "1", "-rc-lookahead", "0");
            else
                Add("-preset", "ultrafast", "-tune", "zerolatency", "-threads", "4");
            Add("-movflags", "+empty_moov+default_base_moof+frag_every_frame", "-f", "mp4");
        }
        Add("-flush_packets", "1", "pipe:1");
        return p;
    }

    public static async Task Stream(WebSocket ws, ScreenInfo source, string mode, int maxWidth, int fps,
        bool touch, CancellationToken token, HostPanel? panel = null)
    {
        int width = Math.Min(maxWidth, source.Width) & ~1;
        int height = (int)Math.Round(source.Height * (double)width / source.Width / 2) * 2;
        if (OperatingSystem.IsWindows() && (mode == "jpeg" || FindFfmpeg() is null))
        {
            await WindowsJpeg.Stream(ws, source, width, height, fps, touch, token, panel);
            return;
        }
        if (mode == "jpeg") fps = Math.Min(15, fps);
        string[] encoders = mode switch {
            "jpeg" => ["mjpeg"], "cpu" => ["libx264"], _ => ["h264_nvenc", "libx264"]
        };
        foreach (var encoder in encoders)
        {
            token.ThrowIfCancellationRequested();
            if (!Displays.Available(source)) throw new IOException("副屏布局已变化");
            using var stats = new StreamStats(panel);
            using var process = Process.Start(Command(source, width, height, fps, encoder))!;
            var drain = StreamStats.Enabled ? stats.Drain(process.StandardError) : Task.CompletedTask;
            try
            {
                var output = process.StandardOutput.BaseStream;
                var buffer = new byte[64 * 1024];
                bool started = false;
                while (true)
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
                    limit.CancelAfter(TimeSpan.FromSeconds(started ? 6 : 12));
                    int n = await output.ReadAsync(buffer.AsMemory(), limit.Token);
                    if (n == 0) break;
                    if (!started)
                    {
                        started = true;
                        panel?.State($"共享中  ·  {encoder}  ·  {width}×{height}");
                        Console.WriteLine($"已开始 {encoder}  {width}×{height}  {fps} fps");
                        await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { encoder, width, height, fps, touch }),
                            WebSocketMessageType.Text, true, limit.Token);
                    }
                    var start = Stopwatch.GetTimestamp();
                    await ws.SendAsync(buffer.AsMemory(0, n), WebSocketMessageType.Binary, true, limit.Token);
                    stats.Sent(n, start);
                }
                if (started) throw new IOException("视频流中断");
            }
            finally
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                await drain;
            }
        }
        if (OperatingSystem.IsWindows() && ws.State == WebSocketState.Open && !token.IsCancellationRequested)
        {
            await WindowsJpeg.Stream(ws, source, width, height, fps, touch, token, panel);
            return;
        }
        throw new IOException("编码器已退出，请检查 FFmpeg 或切换兼容模式");
    }
}
