using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;

[SupportedOSPlatform("windows")]
internal static class WindowsJpeg
{
    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [StructLayout(LayoutKind.Sequential)] private struct Cursor
    {
        public int Size, Flags;
        public nint Handle;
        public int X, Y;
    }
    [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref Cursor cursor);
    [DllImport("user32.dll")] private static extern bool DrawIconEx(nint dc, int x, int y, nint icon,
        int width, int height, int step, nint brush, uint flags);

    // Restore thread-local DPI awareness before each await.
    private static void Draw(ScreenInfo source, Graphics graphics, Font label, long ticks)
    {
        if (source == ScreenInfo.Pattern)
        {
            graphics.Clear(Color.FromArgb(15, 33, 52));
            graphics.DrawString("ExtendScreen   /   1400 × 920", label, Brushes.Aquamarine, 75, 105);
            graphics.DrawString(DateTime.Now.ToString("HH:mm:ss.fff"), label, Brushes.White, 75, 225);
            for (int i = 0; i < 10; i++)
            {
                using var color = new SolidBrush(Color.FromArgb(32+i*18, 200-i*10, 230));
                graphics.FillRectangle(color, 80+i*124, 440, 120, 220);
            }
            graphics.FillEllipse(Brushes.White, 80 + (int)(ticks / 3 % 1180), 720, 50, 50);
            return;
        }
        if (!Displays.Available(source)) throw new IOException("副屏不可用");
        var old = SetThreadDpiAwarenessContext(-4);
        try
        {
            graphics.CopyFromScreen(source.X, source.Y, 0, 0, new Size(source.Width, source.Height));
            Cursor cursor = new() { Size = Marshal.SizeOf<Cursor>() };
            if (!GetCursorInfo(ref cursor) || cursor.Flags != 1) return;
            var dc = graphics.GetHdc();
            try { DrawIconEx(dc, cursor.X-source.X, cursor.Y-source.Y, cursor.Handle, 0, 0, 0, 0, 3); }
            finally { graphics.ReleaseHdc(dc); }
        }
        finally { SetThreadDpiAwarenessContext(old); }
    }

    public static async Task Stream(WebSocket ws, ScreenInfo source, int width, int height, int fps, bool touch,
        CancellationToken ct, HostPanel? panel = null)
    {
        fps = Math.Min(fps, 15);
        using var stats = new StreamStats(panel);
        using var raw = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
        using var output = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using var drawing = Graphics.FromImage(raw);
        using var target = Graphics.FromImage(output);
        using var font = new Font(FontFamily.GenericSansSerif, 52, GraphicsUnit.Pixel);
        target.InterpolationMode = InterpolationMode.HighQualityBilinear;
        using var data = new MemoryStream();
        var clock = Stopwatch.StartNew();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1d / fps));
        panel?.State($"共享中  ·  JPEG  ·  {width}×{height}");
        Console.WriteLine($"Windows JPEG  {width}×{height}  {fps} fps");
        await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { encoder = "mjpeg", width, height, fps, touch }),
            WebSocketMessageType.Text, true, ct);
        do
        {
            ct.ThrowIfCancellationRequested();
            Draw(source, drawing, font, clock.ElapsedMilliseconds);
            stats.Captured();
            data.SetLength(0);
            if (width == raw.Width && height == raw.Height) raw.Save(data, ImageFormat.Jpeg);
            else
            {
                target.DrawImage(raw, new Rectangle(0, 0, width, height));
                output.Save(data, ImageFormat.Jpeg);
            }
            stats.Encoded();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(5000);
            long start = Stopwatch.GetTimestamp();
            await ws.SendAsync(data.GetBuffer().AsMemory(0, (int)data.Length), WebSocketMessageType.Binary, true, deadline.Token);
            stats.Sent((int)data.Length, start);
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
