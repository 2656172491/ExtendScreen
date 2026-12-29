using System.ComponentModel;
using System.Runtime.InteropServices;

internal sealed class TemporaryDesktop : IDisposable
{
    private const uint Active = 2, Extend = 4, Apply = 0x80, Supplied = 0x20, Validate = 0x40;
    [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint paths,
        [Out] byte[] pathData, ref uint modes, [Out] byte[] modeData, nint topology);
    [DllImport("user32.dll")] private static extern int SetDisplayConfig(uint paths,
        byte[]? pathData, uint modes, byte[]? modeData, uint flags);

    private readonly uint paths, modes;
    private readonly byte[] pathData, modeData;
    private List<ScreenInfo>? extended;
    private bool changed;
    public ScreenInfo Monitor { get; private set; } = ScreenInfo.Pattern;

    private static void Check(int error)
    {
        if (error != 0) throw new Win32Exception(error);
    }

    private TemporaryDesktop()
    {
        if (!OperatingSystem.IsWindows() || Displays.List().Count != 1)
            throw new InvalidOperationException("临时扩展仅适用于 Windows 单屏布局");
        Check(GetDisplayConfigBufferSizes(Active, out paths, out modes));
        // Opaque native arrays. Allocate extra space; Windows uses its own packed element stride.
        pathData = new byte[checked(paths * 128)];
        modeData = new byte[checked(modes * 128)];
        Check(QueryDisplayConfig(Active, ref paths, pathData, ref modes, modeData, 0));
        if (paths != 1 || modes == 0) throw new InvalidOperationException("不修改克隆或多屏布局");
        Check(SetDisplayConfig(paths, pathData, modes, modeData, Validate | Supplied));
    }

    public static async Task<TemporaryDesktop> Open(CancellationToken ct)
    {
        var desktop = new TemporaryDesktop();
        try
        {
            Check(SetDisplayConfig(0, null, 0, null, Apply | Extend));
            desktop.changed = true;
            for (int i = 0; i < 20; i++)
            {
                await Task.Delay(200, ct);
                var screens = Displays.List();
                if (screens.Count != 2 || screens.Count(s => !s.Primary) != 1) continue;
                desktop.extended = screens;
                desktop.Monitor = screens.Single(s => !s.Primary);
                Console.WriteLine($"临时扩展至 {desktop.Monitor}");
                return desktop;
            }
            throw new InvalidOperationException("未发现唯一副屏，请检查虚拟显示驱动");
        }
        catch { desktop.Dispose(); throw; }
    }

    public void Dispose()
    {
        if (!changed) return;
        changed = false;
        if (extended != null && !extended.SequenceEqual(Displays.List()))
        {
            Console.WriteLine("布局已被更改，保留当前设置。需要时请用 Win+P 恢复。");
            return;
        }
        var result = SetDisplayConfig(paths, pathData, modes, modeData, Apply | Supplied);
        Console.WriteLine(result == 0 ? "已恢复原有显示布局" : $"恢复失败 ({result})，请使用 Win+P。");
    }
}
