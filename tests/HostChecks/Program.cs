static void Check(bool condition, string label)
{
    if (!condition) throw new Exception(label);
}

Check(Displays.Map(0, -1400, 1400, -1400, 3320) == 0, "left edge");
Check(Displays.Map(1, 1920, 1400, 0, 3320) == 65535, "right edge");
Check(Displays.Map(.5, -920, 920, -920, 2000) < 32768, "above primary");
Check(Displays.Map(.5, 0, 1080, 0, 1080) == 32768, "center");
var left = new ScreenInfo("sample", -1400, -30, 1400, 920, false);
Check(!Displays.Available(left with { Primary = true }), "reject primary");
Check(Displays.Available(ScreenInfo.Pattern), "test source");
var command = Capture.Command(left, 1400, 920, 30, "h264_nvenc");
string Arg(string name) => command.ArgumentList[command.ArgumentList.IndexOf(name) + 1];
Check(Arg("-offset_x") == "-1400" && Arg("-offset_y") == "-30", "signed offsets");
Check(Arg("-video_size") == "1400x920" && Arg("-i") == "desktop", "capture bounds");
Check(Arg("-bf") == "0" && Arg("-c:v") == "h264_nvenc", "encoder selection");
Check(!command.UseShellExecute && command.RedirectStandardOutput, "isolated process");
Check(await ScreenHost.Run(["screen", "0.0.0.0", "0"]) == 2, "wildcard bind");
Check(await ScreenHost.Run(["screen", "127.0.0.1", "999999"]) == 2, "bad index");
Check(Arg("-g") == "30" && !command.ArgumentList.Contains("-delay"), "original GOP and NVENC buffering");
Check(Arg("-vf").Contains("flags=lanczos") && !command.RedirectStandardError, "default mode");
Environment.SetEnvironmentVariable("EXTENDSCREEN_STATS", "1");
var diagnostic = Capture.Command(left, 1400, 920, 30, "h264_nvenc");
Check(diagnostic.RedirectStandardError && diagnostic.ArgumentList.Contains("-stats_enc_post"), "statistics");
Environment.SetEnvironmentVariable("EXTENDSCREEN_SCALE", "fast");
var fast = Capture.Command(left, 1400, 920, 30, "h264_nvenc");
Check(fast.ArgumentList.SequenceEqual(diagnostic.ArgumentList.Select(a => a.Replace("lanczos", "fast_bilinear"))), "scale only");
Console.WriteLine("Host checks passed");

// Reuse the same port and process as the desktop start/stop buttons do.
var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
probe.Start();
var localPort = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
probe.Stop();
Environment.SetEnvironmentVariable("EXTENDSCREEN_STATS", null);
Environment.SetEnvironmentVariable("EXTENDSCREEN_SCALE", null);
string? previous = null;
for (int cycle = 0; cycle < 2; ++cycle)
{
    using var quit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
    var ready = new TaskCompletionSource<(string Url, string Hash, string Pin)>(TaskCreationOptions.RunContinuationsAsynchronously);
    var panel = new HostPanel {
        Expected = ScreenInfo.Pattern,
        Ready = (url, hash, pin) => ready.SetResult((url,hash,pin)),
        State = _ => {}, NextPin = _ => {}, Update = _ => {},
        Confirm = (_, _) => Task.FromResult(false)
    };
    var host = ScreenHost.Run(["screen","127.0.0.1","0",localPort.ToString()], panel, quit.Token);
    try
    {
        var info = await ready.Task.WaitAsync(quit.Token);
        Check(info.Pin.Length == 12 && info.Pin != previous, "new pairing");
        previous = info.Pin;
        using var handler = new HttpClientHandler {
            ServerCertificateCustomValidationCallback = (_, cert, _, _) =>
                cert?.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256) == info.Hash
        };
        using var client = new HttpClient(handler);
        Check((await client.GetStringAsync(info.Url, quit.Token)).Contains("ExtendScreen"), "viewer page");
        Check((await client.GetStringAsync(info.Url+"/app.js", quit.Token)).Contains("movieReader"), "viewer script");
    }
    finally { quit.Cancel(); }
    Check(await host.WaitAsync(TimeSpan.FromSeconds(10)) == 0, "panel shutdown");
}
Console.WriteLine("Desktop restart checks passed");
