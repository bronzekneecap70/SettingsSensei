using System.IO;
using System.Windows;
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
        // Windows does not let a window grow bigger than the screen of the build machine. So the page is moved
        // into a Canvas (no size limit, no clip) and gets the test size itself. Resources stay the window's.
        var root = RootGrid;
        Content = null;
        var canvas = new System.Windows.Controls.Canvas();
        canvas.Children.Add(root);
        Content = canvas;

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
                root.Width = w;
                root.Height = h;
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
        // Setting Dojo cards, in both themes.
        var dojo = AppData.LoadDojo();
        foreach (var theme in new[] { ThemeChoice.Dark, ThemeChoice.Light })
        {
            Theme.Set(theme);
            foreach (var row in new[] { "Shadows", "Upscaling", "Motion blur" })
            {
                var card = DojoDialog.Create(this, row, dojo.Find(row)!);
                card.Show();
                await Task.Delay(600);
                card.UpdateLayout();
                var content = (FrameworkElement)card.Content;
                WritePng(Render(content, content.ActualWidth, content.ActualHeight),
                    Path.Combine(folder, $"4-dojo-{theme.ToString().ToLowerInvariant()}-{row.Replace(' ', '-').ToLowerInvariant()}.png"));
                card.Close();
            }
        }
        Theme.Set(ThemeChoice.Windows);
        Application.Current.Shutdown(0);
    }

    private void Save(string path) => SaveMenu(path);

    /// <summary>The page on the window background, with the gear menu drawn on top when it is open (a popup is its own window).</summary>
    private void SaveMenu(string path)
    {
        UpdateLayout();
        FrameworkElement element = RootGrid;
        var size = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        // RenderTargetBitmap draws each part at its real size (a VisualBrush would stretch it to its content bounds).
        var page = Render(element, size.Width, size.Height);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Background, null, size);
            dc.DrawImage(page, size);
            if (SettingsMenu.IsOpen && SettingsMenu.Child is FrameworkElement menu && menu.ActualWidth > 0)
            {
                var at = GearButton.TranslatePoint(new Point(0, GearButton.ActualHeight + SettingsMenu.VerticalOffset), element);
                dc.DrawImage(Render(menu, menu.ActualWidth, menu.ActualHeight), new Rect(at, new Size(menu.ActualWidth, menu.ActualHeight)));
            }
        }
        WritePng(Render(visual, size.Width, size.Height), path);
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
}
