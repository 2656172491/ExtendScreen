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
