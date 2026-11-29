using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.App.Controls;

/// <summary>
/// "Identify": Master RAMen hangs down (upside down) from the top-right corner of one monitor for a few seconds,
/// says which monitor it is, and goes back up. The window is click-through and never takes focus.
/// It only shows a picture; it does not change any setting.
/// </summary>
public sealed class PeekWindow : Window
{
    private const double W = 380, H = 240;
    private static readonly double[] DropSteps = { -215, -175, -135, -100, -88 };

    private readonly MonitorInfo _monitor;
    private readonly TranslateTransform _drop = new() { Y = -215 };
    private readonly FrameworkElement _bubble;

    private PeekWindow(MonitorInfo monitor)
    {
        _monitor = monitor;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Focusable = false;
        IsHitTestVisible = false;
        Width = W;
        Height = H;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000; // placed in physical pixels in OnSourceInitialized

        var sprite = new PixelSprite
        {
            Scale = 5,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 0, 28, 0),
            // Upside down, hanging from the top edge: his head comes into view first.
            RenderTransform = new TransformGroup
            {
                Children = { new ScaleTransform(1, -1, 0, 105), _drop },
            },
        };

        var text = new PixelText
        {
            PixelSize = 2,
            Foreground = new SolidColorBrush(Color.FromRgb(0x12, 0x0F, 0x1A)),
            Width = 168,
            Text = $"SENSEI IS HERE! THIS IS {monitor.DisplayName}.",
        };
        _bubble = new Border
        {
            BorderBrush = (Brush)Application.Current.FindResource("AccentBrush"),
            BorderThickness = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 56, 172, 0),
            Visibility = Visibility.Hidden,
            Child = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x12, 0x0F, 0x1A)),
                BorderThickness = new Thickness(3),
                Background = new SolidColorBrush(Color.FromRgb(0xF2, 0xEE, 0xF8)),
                Padding = new Thickness(10, 8, 10, 8),
                Child = text,
            },
        };

        var grid = new Grid { ClipToBounds = true, SnapsToDevicePixels = true };
        grid.Children.Add(sprite);
        grid.Children.Add(_bubble);
        Content = grid;
    }

    /// <summary>Shows Sensei on the monitor and returns when he has gone back up.</summary>
    public static async Task PeekAsync(MonitorInfo monitor)
    {
        if (monitor.PixelWidth <= 0 || monitor.PixelHeight <= 0) return;
        var window = new PeekWindow(monitor);
        window.Show();
        try { await window.RunAsync(); }
        finally { window.Close(); }
    }

    private async Task RunAsync()
    {
        var animate = SystemParameters.ClientAreaAnimation;
        if (animate)
        {
            foreach (var y in DropSteps) { _drop.Y = y; await Task.Delay(55); }
        }
        else _drop.Y = DropSteps[^1];

        _bubble.Visibility = Visibility.Visible;
        await Task.Delay(2600);
        _bubble.Visibility = Visibility.Hidden;

        if (animate)
        {
            foreach (var y in DropSteps.Reverse()) { _drop.Y = y; await Task.Delay(45); }
        }
    }

    // ---------- Placement in physical pixels on the chosen monitor ----------

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        // Click-through, no focus, not in Alt+Tab.
        var ex = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, ex | WsExTransparent | WsExToolWindow | WsExNoActivate);
        Place(hwnd);
        Loaded += (_, _) => Place(hwnd); // again, after Windows adjusted the size for the monitor's scale
    }

    private void Place(IntPtr hwnd)
    {
        var scale = 1.0;
        try
        {
            var center = new Point32 { X = _monitor.X + _monitor.PixelWidth / 2, Y = _monitor.Y + _monitor.PixelHeight / 2 };
            var hmon = MonitorFromPoint(center, MonitorDefaultToNearest);
            if (GetDpiForMonitor(hmon, 0, out var dpiX, out _) == 0 && dpiX > 0) scale = dpiX / 96.0;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }

        var w = (int)Math.Round(W * scale);
        var h = (int)Math.Round(H * scale);
        var x = _monitor.X + _monitor.PixelWidth - w;
        var y = _monitor.Y;
        SetWindowPos(hwnd, HwndTopmost, x, y, w, h, SwpNoActivate);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32 { public int X; public int Y; }

    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x20;
    private const int WsExToolWindow = 0x80;
    private const int WsExNoActivate = 0x08000000;
    private const uint SwpNoActivate = 0x10;
    private const uint MonitorDefaultToNearest = 2;
    private static readonly IntPtr HwndTopmost = new(-1);

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point32 pt, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint dpiX, out uint dpiY);
}
