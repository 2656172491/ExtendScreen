using System.Diagnostics;

// All counters are per session. No image data, client addresses or PINs are logged.
internal sealed class StreamStats : IDisposable
{
    public static bool Enabled => Environment.GetEnvironmentVariable("EXTENDSCREEN_STATS") == "1";
    public static bool FastScale => Environment.GetEnvironmentVariable("EXTENDSCREEN_SCALE") == "fast";
    private long input, encoded, bytes, slowest;
    private readonly CancellationTokenSource stop = new();
    private readonly Task report;

    public StreamStats(HostPanel? panel = null)
    {
        report = Enabled ? Report(panel) : Task.CompletedTask;
    }

    public void Captured() => Interlocked.Increment(ref input);
    public void Encoded() => Interlocked.Increment(ref encoded);
    public void Sent(int count, long start)
    {
        if (!Enabled) return;
        Interlocked.Add(ref bytes, count);
        long ms = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (ms > Interlocked.Read(ref slowest)) Interlocked.Exchange(ref slowest, ms);
    }

    public async Task Drain(StreamReader reader)
    {
        while (await reader.ReadLineAsync() is string line)
        {
            if (line.Contains("showinfo@capture") && line.Contains(" n:") && line.Contains(" pts:"))
                Captured();
            else if (line.StartsWith("ESpacket:", StringComparison.Ordinal))
                Encoded();
            else if (line.Contains("Unrecognized option") || line.Contains("Option not found"))
                Console.Error.WriteLine("FFmpeg 不支持当前参数，请改用原版入口或更新 FFmpeg。");
            else if (line.Contains("Error") || line.Contains("Cannot load"))
                Console.Error.WriteLine(line);
        }
    }

    private async Task Report(HostPanel? panel)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        var last = Stopwatch.GetTimestamp();
        try
        {
            while (await timer.WaitForNextTickAsync(stop.Token))
            {
                var now = Stopwatch.GetTimestamp();
                double seconds = Stopwatch.GetElapsedTime(last, now).TotalSeconds;
                last = now;
                var a = Interlocked.Exchange(ref input, 0) / seconds;
                var b = Interlocked.Exchange(ref encoded, 0) / seconds;
                var mbps = Interlocked.Exchange(ref bytes, 0) * 8e-6 / seconds;
                var wait = Interlocked.Exchange(ref slowest, 0);
                panel?.Update(new(a, b, mbps, wait));
                Console.WriteLine($"采集 {a:F1} fps | 编码 {b:F1} fps | 发送 {mbps:F2} Mbps | 最长写入 {wait} ms");
            }
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
    }
}
