using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SettingsSensei.Core.Dojo;

namespace SettingsSensei.App;

/// <summary>
/// The Setting Dojo: explains one graphics setting with a low and a high picture.
/// The pictures are small looping animations (a crane flies by, blossoms fall); both play in step.
/// When Windows animation effects are off, the card shows one still frame.
/// </summary>
public partial class DojoDialog : Window
{
    // Keep these the same as assets/make_dojo.py.
    private const int FrameWidth = 160, FrameHeight = 96, Columns = 8, FramesPerSecond = 12, StillFrame = 24;

    private IReadOnlyList<BitmapSource> _lowFrames = Array.Empty<BitmapSource>();
    private IReadOnlyList<BitmapSource> _highFrames = Array.Empty<BitmapSource>();
    private DispatcherTimer? _timer;
    private int _frame = StillFrame;

    private DojoDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => StartAnimation();
        Closed += (_, _) => _timer?.Stop();
    }

    /// <summary>Windows "Animation effects" (Settings > Accessibility > Visual effects).</summary>
    private static bool AnimationsOn => SystemParameters.ClientAreaAnimation;

    private void StartAnimation()
    {
        var count = Math.Min(_lowFrames.Count, _highFrames.Count);
        if (count < 2 || !AnimationsOn) return;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000.0 / FramesPerSecond) };
        _timer.Tick += (_, _) =>
        {
            _frame = (_frame + 1) % count;
            LowImage.Source = _lowFrames[_frame];
            HighImage.Source = _highFrames[_frame];
        };
        _timer.Start();
    }

    public static void Show(Window owner, string setting, DojoEntry lesson) => Create(owner, setting, lesson).ShowDialog();

    /// <summary>Builds the card (the screenshot check shows it without waiting for a click).</summary>
    public static DojoDialog Create(Window owner, string setting, DojoEntry lesson)
    {
        var dialog = new DojoDialog { Owner = owner };
        dialog.HeadingText.Text = setting;
        dialog.WhatText.Text = lesson.What;
        dialog.LowText.Text = lesson.Low;
        dialog.HighText.Text = lesson.High;
        dialog.TipText.Text = lesson.Tip;
        dialog.CostText.Text = "FPS cost: " + lesson.Cost;
        dialog.CostTag.ToolTip = "How much FPS this setting can take when you set it high, from Very low to Very high. " +
                                 "It is a typical value. Each game is different.";
        var (bg, fg) = lesson.Cost switch
        {
            "Very high" or "High" => ("RedTagBrush", "RedBrush"),
            "Medium" => ("GoldTagBrush", "GoldBrush"),
            _ => ("GreenTagBrush", "GreenBrush"),
        };
        dialog.CostTag.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, bg);
        dialog.CostText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, fg);

        var low = Frames(lesson.Scene, "low");
        var high = Frames(lesson.Scene, "high");
        if (low.Count > 0 && high.Count > 0)
        {
            dialog._lowFrames = low;
            dialog._highFrames = high;
            dialog.LowImage.Source = low[Math.Min(StillFrame, low.Count - 1)];
            dialog.HighImage.Source = high[Math.Min(StillFrame, high.Count - 1)];
            dialog.LowImage.Visibility = dialog.HighImage.Visibility = dialog.PictureNote.Visibility = Visibility.Visible;
        }
        return dialog;
    }

    /// <summary>
    /// The frames of a built-in Dojo picture (Assets/Dojo/&lt;scene&gt;-low.png, a sheet of frames),
    /// or an empty list when there is none.
    /// </summary>
    private static IReadOnlyList<BitmapSource> Frames(string scene, string side)
    {
        try
        {
            var info = Application.GetResourceStream(new Uri($"pack://application:,,,/Assets/Dojo/{scene}-{side}.png"));
            if (info is null) return Array.Empty<BitmapSource>();
            var sheet = new BitmapImage();
            sheet.BeginInit();
            sheet.StreamSource = info.Stream;
            sheet.CacheOption = BitmapCacheOption.OnLoad;
            sheet.EndInit();
            sheet.Freeze();
            var frames = new List<BitmapSource>();
            for (var y = 0; y + FrameHeight <= sheet.PixelHeight; y += FrameHeight)
            for (var x = 0; x + FrameWidth <= sheet.PixelWidth && x < Columns * FrameWidth; x += FrameWidth)
            {
                var frame = new CroppedBitmap(sheet, new Int32Rect(x, y, FrameWidth, FrameHeight));
                frame.Freeze();
                frames.Add(frame);
            }
            return frames;
        }
        catch (System.IO.IOException) { return Array.Empty<BitmapSource>(); }
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }
}
