using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;

namespace ExtendScreen;

public partial class MainWindow : Window
{
    private record Adapter(string Ip, string Label, bool Wireless);
    private record Source(string Id, string Label, ScreenInfo Screen);
    private readonly Forms.NotifyIcon tray = new() {
        Text = "ExtendScreen · 双击打开", Icon = System.Drawing.SystemIcons.Application
    };
    private readonly Queue<string> history = new();
    private CancellationTokenSource? lifetime;
    private TaskCompletionSource<bool>? pending;
    private bool exiting;
    private readonly string settings = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "ExtendScreen", "preferences.txt");

    public MainWindow()
    {
        InitializeComponent();
        tray.DoubleClick += (_, _) => Dispatcher.InvokeAsync(Restore);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开扩展屏", null, (_, _) => Dispatcher.InvokeAsync(Restore));
        menu.Items.Add("退出", null, (_, _) => Dispatcher.InvokeAsync(Close));
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        Reload();
        try
        {
            if (File.Exists(settings))
            {
                var saved = File.ReadAllLines(settings);
                Addresses.SelectedItem = Addresses.Items.Cast<Adapter>().FirstOrDefault(a => a.Ip == saved.ElementAtOrDefault(0))
                    ?? Addresses.SelectedItem;
                Stats.IsChecked = saved.ElementAtOrDefault(1) == "stats";
            }
        }
        catch (Exception) { Hint.Text = "无法读取偏好，已使用默认配置。"; }
    }

    private void Refresh(object sender, RoutedEventArgs e) => Reload();
    private void Reload()
    {
        try
        {
            var previous = (Addresses.SelectedItem as Adapter)?.Ip;
            var addresses = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => new Adapter(a.Address.ToString(), $"{a.Address}   ·   {n.Name}",
                        n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)))
                .OrderByDescending(a => a.Wireless).ToList();
            addresses.Add(new("127.0.0.1","127.0.0.1   ·   本机测试 / USB 映射",false));
            Addresses.ItemsSource = addresses;
            Addresses.SelectedItem = addresses.FirstOrDefault(a => a.Ip == previous) ?? addresses[0];
            var monitors = Displays.List();
            var sources = new List<Source> { new("0", "动态测试图   ·   不共享桌面", ScreenInfo.Pattern) };
            for (int i = 0; i < monitors.Count; ++i)
                if (!monitors[i].Primary) sources.Add(new((i+1).ToString(), monitors[i].ToString(), monitors[i]));
            if (monitors.Count == 1) sources.Add(new("extend", "临时扩展   ·   需要已安装的虚拟驱动", ScreenInfo.Pattern));
            Screens.ItemsSource = sources;
            Screens.SelectedIndex = 0;
        }
        catch (Exception ex) { Hint.Text = "刷新失败：" + ex.Message; }
    }

    private void SourceChanged(object sender, SelectionChangedEventArgs e)
    {
        Touch.IsChecked = false;
        Touch.IsEnabled = Screens.SelectedItem is Source source && source.Id != "0";
    }

    private void Restore()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ToTray(object sender, RoutedEventArgs e)
    {
        if (pending == null) Hide();
    }

    private void Approve(object sender, RoutedEventArgs e) => pending?.TrySetResult(true);
    private void Deny(object sender, RoutedEventArgs e) => pending?.TrySetResult(false);
    private void CopyStats(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, history));
            Hint.Text = $"已复制最近 {history.Count} 条统计，不包含地址、配对码或指纹。";
        }
        catch (Exception) { Hint.Text = "剪贴板正忙，请稍后重试。"; }
    }

    private void Record(Sample s)
    {
        CaptureRate.Text = s.Input.ToString("F1");
        EncodeRate.Text = s.Encoded.ToString("F1");
        SendRate.Text = s.Mbps.ToString("F2");
        WriteTime.Text = s.WriteMs.ToString();
        history.Enqueue(FormattableString.Invariant(
            $"{DateTime.Now:HH:mm:ss}  采集 {s.Input:F1} fps | 编码 {s.Encoded:F1} fps | 发送 {s.Mbps:F2} Mbps | 最长写入 {s.WriteMs} ms"));
        if (history.Count > 15) history.Dequeue();
        Copy.IsEnabled = true;
    }

    private void SetPin(string value) => Pin.Text = value.Insert(8, " ").Insert(4, " ");

    private void Stop()
    {
        Toggle.IsEnabled = false;
        Status.Text = "正在停止";
        pending?.TrySetResult(false);
        lifetime?.Cancel();
    }

    private async void ToggleService(object sender, RoutedEventArgs e)
    {
        if (lifetime != null) { Stop(); return; }
        if (Addresses.SelectedItem is not Adapter address || Screens.SelectedItem is not Source source)
        {
            Hint.Text = "请刷新并选择地址和画面。";
            return;
        }
        var args = new List<string> { "screen", address.Ip, source.Id, "47832" };
        if (Touch.IsChecked == true) args.Add("--touch");
        var stats = Stats.IsChecked == true;
        Environment.SetEnvironmentVariable("EXTENDSCREEN_STATS", stats ? "1" : null);
        Environment.SetEnvironmentVariable("EXTENDSCREEN_SCALE", null);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
            File.WriteAllLines(settings, [address.Ip, stats ? "stats" : "normal"]);
        }
        catch (Exception) { Hint.Text = "未能保存偏好。"; }
        using var session = new CancellationTokenSource();
        lifetime = session;
        history.Clear();
        Copy.IsEnabled = false;
        CaptureRate.Text = EncodeRate.Text = SendRate.Text = WriteTime.Text = "—";
        Setup.IsEnabled = false;
        Toggle.Content = "停止服务";
        Status.Text = "正在启动";
        Hint.Text = stats ? "共享时每两秒采样，复制统计可获取最近 30 秒的数据。" : "统计未开启，原版播放参数保持不变。";
        void Post(Action action) => Dispatcher.InvokeAsync(() =>
        {
            if (lifetime == session && !session.IsCancellationRequested) action();
        });
        var panel = new HostPanel {
            Expected = source.Screen,
            Ready = (url, hash, code) => Post(() => {
                Address.Text = url;
                Fingerprint.Text = hash.Insert(32, Environment.NewLine);
                SetPin(code);
                Status.Text = "等待平板连接";
            }),
            NextPin = code => Post(() => SetPin(code)),
            State = text => Post(() => Status.Text = text),
            Update = sample => Post(() => Record(sample)),
            Confirm = async (text, token) =>
            {
                var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using var registration = token.Register(() => answer.TrySetResult(false));
                Post(() => {
                    if (token.IsCancellationRequested) return;
                    pending = answer;
                    RequestText.Text = text;
                    Request.Visibility = Visibility.Visible;
                    Restore();
                });
                bool accepted = await answer.Task;
                Post(() => {
                    if (pending != answer) return;
                    pending = null;
                    Request.Visibility = Visibility.Collapsed;
                });
                return accepted && !token.IsCancellationRequested;
            }
        };
        try
        {
            int code = await Task.Run(() => ScreenHost.Run(args.ToArray(), panel, session.Token));
            if (code != 0) Hint.Text = "无法启动，请刷新屏幕列表并检查端口 47832 是否已占用。";
        }
        catch (OperationCanceledException) when (session.IsCancellationRequested) { }
        catch (Exception ex) { Hint.Text = "启动或运行失败：" + ex.Message; }
        finally
        {
            lifetime = null;
            pending = null;
            Request.Visibility = Visibility.Collapsed;
            Setup.IsEnabled = Toggle.IsEnabled = true;
            Toggle.Content = "启动服务";
            Status.Text = "未启动";
            Pin.Text = "---- ---- ----";
            Fingerprint.Text = "—";
            Address.Text = "等待启动";
            if (exiting) Close();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (lifetime != null)
        {
            e.Cancel = true;
            exiting = true;
            Stop();
            return;
        }
        tray.Visible = false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
    }
}
