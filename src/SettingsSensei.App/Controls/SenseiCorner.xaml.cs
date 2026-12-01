using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SettingsSensei.App.Controls;

/// <summary>
/// Master RAMen's corner. Idle: an 8-bit, two-frame bounce. <see cref="Say"/> pops the speech bubble
/// in with a few hard steps and types the text letter by letter.
/// When Windows animations are turned off, Sensei stands still and the text shows at once.
/// </summary>
public partial class SenseiCorner : UserControl
{
    private static readonly double[] PopSteps = { 0.55, 0.85, 1.06, 1.0 };

    private readonly DispatcherTimer _bounce = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _pop = new() { Interval = TimeSpan.FromMilliseconds(45) };
    private readonly DispatcherTimer _type = new() { Interval = TimeSpan.FromMilliseconds(22) };
    private int _popStep;
    private bool _up;

    public SenseiCorner()
    {
        InitializeComponent();
        _bounce.Tick += (_, _) => { _up = !_up; Bob.Y = _up ? -6 : 0; };
        _pop.Tick += OnPopTick;
        _type.Tick += OnTypeTick;
        Loaded += (_, _) => { if (Animate) _bounce.Start(); PlaceTail(); };
        Sprite.CostumeChanged += PlaceTail;
        Unloaded += (_, _) => { _bounce.Stop(); _pop.Stop(); _type.Stop(); };
    }

    /// <summary>Keeps the bubble tail above Sensei's head when a costume adds pixels on his right side.</summary>
    private void PlaceTail() => Tail.Margin = new Thickness(0, -3, 52 + Sprite.RightExtra * Sprite.Scale, 0);

    /// <summary>
    /// Family rule: the full-body mascot is about 1/4 of the window's inner height, never under 180 px and never over
    /// 300 px, at a whole pixel scale (so the pixels stay sharp).
    /// </summary>
    public static double ScaleFor(double windowHeight, int rows = SenseiArtRows)
    {
        var target = Math.Clamp(windowHeight / 4, 180, 300);
        var scale = Math.Floor(target / rows);
        if (scale * rows < 180) scale = Math.Ceiling(180.0 / rows);
        if (scale * rows > 300) scale = Math.Floor(300.0 / rows);
        return Math.Max(1, scale);
    }

    private const int SenseiArtRows = 42; // SenseiArt.Rows.Length

    public void FitTo(double windowHeight)
    {
        var scale = ScaleFor(windowHeight, Art.SenseiArt.Rows.Length);
        if (scale == Sprite.Scale) return;
        Sprite.Scale = scale;
        PlaceTail();
    }

    private int _version;

    /// <summary>True when Sensei stands in his corner (not gone to the Can I run it? tab).</summary>
    public bool IsIn => Root.Visibility == Visibility.Visible;

    private static bool Animate => SystemParameters.ClientAreaAnimation;

    /// <summary>Shows a new speech bubble. The pixel font writes it in capital letters.</summary>
    public void Say(string text)
    {
        _pop.Stop();
        _type.Stop();
        Bubble.Visibility = Visibility.Visible;
        BubbleText.Text = text;

        if (!Animate)
        {
            BubbleScale.ScaleX = BubbleScale.ScaleY = 1;
            BubbleText.VisibleChars = int.MaxValue;
            return;
        }

        BubbleText.VisibleChars = 0;
        _popStep = 0;
        BubbleScale.ScaleX = BubbleScale.ScaleY = PopSteps[0];
        _pop.Start();
    }

    /// <summary>Sensei jumps up out of his corner (for Identify). He stays away until <see cref="ComeBackAsync"/>.</summary>
    public async Task HopAwayAsync()
    {
        _bounce.Stop();
        Bob.Y = 0;
        if (Animate)
        {
            double[] ys = { -14, -45, -100, -170 };
            double[] fade = { 1, 0.8, 0.45, 0.1 };
            for (var i = 0; i < ys.Length; i++) { Hop.Y = ys[i]; Root.Opacity = fade[i]; await Task.Delay(45); }
        }
        Root.Visibility = Visibility.Hidden;
    }

    /// <summary>Sensei falls through the floor (smooth, faster and faster). He stays away until he comes back.</summary>
    public async Task FallAsync()
    {
        var version = ++_version;
        _bounce.Stop();
        Bob.Y = 0;
        if (Animate && Root.Visibility == Visibility.Visible)
        {
            var done = new TaskCompletionSource();
            var fall = new System.Windows.Media.Animation.DoubleAnimation(0, ActualHeight + 40, TimeSpan.FromMilliseconds(380))
            {
                EasingFunction = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn },
            };
            fall.Completed += (_, _) => done.TrySetResult();
            Hop.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, fall);
            await done.Task;
        }
        if (version != _version) return; // he was called back while falling
        Root.Visibility = Visibility.Hidden;
        Hop.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
        Hop.Y = 0;
    }

    /// <summary>Sensei appears in his corner behind a puff of smoke.</summary>
    public async Task PuffInAsync()
    {
        ++_version;
        Hop.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
        Hop.Y = 0;
        Root.Opacity = 1;
        if (!Animate)
        {
            Root.Visibility = Visibility.Visible;
            return;
        }
        Sprite.Visibility = Visibility.Hidden;
        Bubble.Visibility = Visibility.Collapsed;
        Puff.Visibility = Visibility.Visible;
        Root.Visibility = Visibility.Visible;
        Puff.Frame = "smoke0"; await Task.Delay(70);
        Puff.Frame = "smoke1"; await Task.Delay(100);
        Sprite.Visibility = Visibility.Visible;   // he is back behind the smoke
        await Task.Delay(90);
        Puff.Frame = "smoke2"; await Task.Delay(110);
        Puff.Frame = "smoke3"; await Task.Delay(110);
        Puff.Visibility = Visibility.Hidden;
        _bounce.Start();
    }

    /// <summary>Sensei drops back into his corner.</summary>
    public async Task ComeBackAsync()
    {
        Root.Visibility = Visibility.Visible;
        if (Animate)
        {
            double[] ys = { -170, -90, -30, 4, 0 };
            double[] fade = { 0.2, 0.6, 1, 1, 1 };
            for (var i = 0; i < ys.Length; i++) { Hop.Y = ys[i]; Root.Opacity = fade[i]; await Task.Delay(45); }
            _bounce.Start();
        }
        Hop.Y = 0;
        Root.Opacity = 1;
    }

    private void OnPopTick(object? sender, EventArgs e)
    {
        _popStep++;
        if (_popStep >= PopSteps.Length)
        {
            _pop.Stop();
            BubbleText.UpdateLayout(); // wraps the text so TotalChars is known
            _type.Start();
            return;
        }
        BubbleScale.ScaleX = BubbleScale.ScaleY = PopSteps[_popStep];
    }

    private void OnTypeTick(object? sender, EventArgs e)
    {
        BubbleText.VisibleChars += 2;
        if (BubbleText.VisibleChars >= BubbleText.TotalChars)
        {
            BubbleText.VisibleChars = int.MaxValue;
            _type.Stop();
        }
    }
}
