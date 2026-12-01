using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SettingsSensei.App.Services;

namespace SettingsSensei.App;

/// <summary>
/// Layout check for test builds: "SettingsSensei.exe --screenshots &lt;folder&gt;" opens each page at three window
/// sizes (normal window, full screen wide, full screen tall) in dark and light, saves a PNG of each, and closes.
/// It is used by the build machine only. It changes no game files and makes no connections.
/// </summary>
public partial class MainWindow
{
    public static string? ScreenshotFolder { get; set; }

    private static readonly (string Name, int Width, int Height)[] ShotSizes =
    {
        ("1-window", 1280, 800),
        ("2-wide", 1920, 1040),
        ("3-tall", 1080, 1880),
    };

    private async Task TakeScreenshotsAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        Network.SetEnabled(false);
        // Windows does not let a window grow bigger than the screen: lift that limit for this run only.
        if (PresentationSource.FromVisual(this) is HwndSource source) source.AddHook(AllowBigWindow);
        WindowState = WindowState.Normal;
        Left = 0;
        Top = 0;

        var pages = new (string Name, Action Show)[]
        {
            ("hardware", () => { PlanTab.IsChecked = true; ShowStep(Step.Hardware); }),
            ("games", () => { PlanTab.IsChecked = true; ShowStep(Step.Game); }),
            ("canrun", () => CanRunTab.IsChecked = true),
            ("fps", () => FpsTab.IsChecked = true),
            ("anticheat", () => AntiCheatTab.IsChecked = true),
        };

        foreach (var theme in new[] { ThemeChoice.Dark, ThemeChoice.Light })
        {
            Theme.Set(theme);
            foreach (var (sizeName, w, h) in ShotSizes)
            {
                Width = w;
                Height = h;
                foreach (var (page, show) in pages)
                {
                    show();
                    await Task.Delay(2500); // layout, pop-in and typewriter text
                    Save(Path.Combine(folder, $"{sizeName}-{theme.ToString().ToLowerInvariant()}-{page}.png"));
                }
                // The gear menu open, on the first page.
                PlanTab.IsChecked = true;
                ShowStep(Step.Hardware);
                SettingsMenu.IsOpen = true;
                await Task.Delay(800);
                SaveMenu(Path.Combine(folder, $"{sizeName}-{theme.ToString().ToLowerInvariant()}-menu.png"));
                SettingsMenu.IsOpen = false;
            }
        }
        Theme.Set(ThemeChoice.Windows);
        Application.Current.Shutdown(0);
    }

    private void Save(string path)
    {
        UpdateLayout();
        var element = (FrameworkElement)Content;
        WritePng(Render(element, element.ActualWidth, element.ActualHeight), path);
    }

    /// <summary>The window with the open gear menu drawn on top (a popup is its own window).</summary>
    private void SaveMenu(string path)
    {
        UpdateLayout();
        var element = (FrameworkElement)Content;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            if (SettingsMenu.Child is FrameworkElement menu && menu.IsVisible)
            {
                var at = GearButton.TranslatePoint(new Point(0, GearButton.ActualHeight + SettingsMenu.VerticalOffset), element);
                dc.DrawRectangle(new VisualBrush(menu), null, new Rect(at, new Size(menu.ActualWidth, menu.ActualHeight)));
            }
        }
        var bitmap = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        WritePng(bitmap, path);
    }

    private static RenderTargetBitmap Render(Visual visual, double width, double height)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static void WritePng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public int ReservedX, ReservedY, MaxSizeX, MaxSizeY, MaxPositionX, MaxPositionY, MinTrackX, MinTrackY, MaxTrackX, MaxTrackY;
    }

    private static IntPtr AllowBigWindow(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_GETMINMAXINFO = 0x0024;
        if (msg != WM_GETMINMAXINFO) return IntPtr.Zero;
        var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        info.MaxTrackX = info.MaxTrackY = 4000;
        Marshal.StructureToPtr(info, lParam, false);
        handled = true;
        return IntPtr.Zero;
    }
}
