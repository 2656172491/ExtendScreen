using System.Runtime.InteropServices;

internal sealed record ScreenInfo(string Name, int X, int Y, int Width, int Height, bool Primary)
{
    public static readonly ScreenInfo Pattern = new("test", 0, 0, 1400, 920, false);
    public override string ToString() => $"{Name}   {Width}×{Height}   ({X},{Y}) {(Primary ? "主屏" : "副屏")}";
}

internal static class Displays
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Info
    {
        public int Size;
        public Rect Bounds, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    private delegate bool Visit(nint monitor, nint dc, nint rect, nint data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint dc, nint clip, Visit visit, nint data);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref Info info);
    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    public static List<ScreenInfo> List()
    {
        List<ScreenInfo> result = [];
        if (!OperatingSystem.IsWindows()) return result;
        var old = SetThreadDpiAwarenessContext(-4);
        try
        {
            bool ok = EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
            {
                var info = new Info { Size = Marshal.SizeOf<Info>() };
                if (!GetMonitorInfoW(monitor, ref info)) return false;
                var r = info.Bounds;
                result.Add(new(info.Device, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, (info.Flags & 1) != 0));
                return true;
            }, 0);
            if (!ok) result.Clear();
            return result;
        }
        finally { SetThreadDpiAwarenessContext(old); }
    }

    public static bool Available(ScreenInfo s) => s == ScreenInfo.Pattern || (!s.Primary && List().Contains(s));

    [StructLayout(LayoutKind.Sequential)]
    private struct Mouse
    {
        public int X, Y, Data;
        public uint Flags, Time;
        public nuint Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public Mouse Mouse; }

    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);

    public static int Map(double position, int start, int length, int origin, int span)
        => (int)Math.Round((start - origin + position * (length - 1)) * 65535.0 / (span - 1));

    // Only a complete click or one wheel step. No keyboard or persistent button state.
    public static void Point(ScreenInfo s, string kind, double x, double y)
    {
        if (s == ScreenInfo.Pattern || !Available(s) || !double.IsFinite(x) || !double.IsFinite(y)
            || x < 0 || x > 1 || y < 0 || y > 1 || kind is not ("tap" or "up" or "down")) return;
        var old = SetThreadDpiAwarenessContext(-4);
        try
        {
            var move = new Input { Mouse = new Mouse {
                X = Map(x, s.X, s.Width, GetSystemMetrics(76), GetSystemMetrics(78)),
                Y = Map(y, s.Y, s.Height, GetSystemMetrics(77), GetSystemMetrics(79)),
                Flags = 0xC001
            }};
            Input[] batch = kind == "tap"
                ? [move, new() { Mouse = new() { Flags = 2 } }, new() { Mouse = new() { Flags = 4 } }]
                : [move, new() { Mouse = new() { Flags = 0x800, Data = kind == "up" ? 120 : -120 } }];
            if (SendInput((uint)batch.Length, batch, Marshal.SizeOf<Input>()) != batch.Length)
                throw new IOException("Windows 拒绝输入");
        }
        finally { SetThreadDpiAwarenessContext(old); }
    }
}
