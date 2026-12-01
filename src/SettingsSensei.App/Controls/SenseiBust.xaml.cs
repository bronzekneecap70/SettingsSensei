using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SettingsSensei.App.Art;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.App.Controls;

/// <summary>What Master RAMen does on the "Can I run it?" tab.</summary>
public enum BustMood { Neutral, Thinking, Green, Yellow, Red }

/// <summary>
/// Master RAMen, chest up, at the bottom center of the "Can I run it?" tab (about half its height).
/// Arrival: he peeks up from the floor, looks left and right, then pulls himself up (smooth, eased movement).
/// Leaving: he disappears in a puff of smoke. Each result has its own action: green = staff raised and nodding,
/// yellow = "yes, but" with a rocking hand, red = sad eyes and a slow head shake.
/// When Windows animations are turned off, he appears and leaves at once and does not move.
/// </summary>
public partial class SenseiBust : UserControl
{
    private static readonly double[] PopSteps = { 0.55, 0.85, 1.06, 1.0 };

    private readonly DispatcherTimer _anim = new();
    private readonly DispatcherTimer _type = new() { Interval = TimeSpan.FromMilliseconds(22) };
    private readonly DispatcherTimer _pop = new() { Interval = TimeSpan.FromMilliseconds(45) };
    private readonly Random _random = new();
    private BustMood _mood = BustMood.Neutral;
    private int _tick;
    private int _popStep;
    private int _version;
    private bool _arriving;

    public SenseiBust()
    {
        InitializeComponent();
        _anim.Tick += OnAnimTick;
        _type.Tick += OnTypeTick;
        _pop.Tick += OnPopTick;
        Unloaded += (_, _) => { _anim.Stop(); _type.Stop(); _pop.Stop(); };
        FitTo(500);
    }

    private static bool Animate => SystemParameters.ClientAreaAnimation;

    public bool IsIn => Root.Visibility == Visibility.Visible;

    private bool Typing => _type.IsEnabled || _pop.IsEnabled;

    private double SpriteHeight => SenseiBustArt.Height * Sprite.Scale;

    /// <summary>The height Sensei takes on the tab (for the space above him).</summary>
    public double StandingHeight => SpriteHeight;

    /// <summary>Sizes Sensei to about half of the tab's height, at a whole-number scale (crisp pixels).</summary>
    public void FitTo(double tabHeight, double tabWidth = double.PositiveInfinity)
    {
        // Half the tab height, but never more than a third of its width (a tall window would make him huge).
        var scale = Math.Max(4, Math.Floor(Math.Min(tabHeight * 0.5 / SenseiBustArt.Height, tabWidth * 0.33 / SenseiBustArt.Width)));
        if (scale == Sprite.Scale) return;
        Sprite.Scale = Smoke.Scale = scale;
        var px = scale >= 10 ? 3.0 : 2.0;
        BubbleText.PixelSize = px;
        BubbleText.Width = px >= 3 ? 420 : 300;
        Spacer.Width = new GridLength(BubbleText.Width + 48);
        Bubble.Margin = new Thickness(0, scale * 4, 0, 0);
        if (!IsIn) SetY(SpriteHeight);
    }

    // ---------- Smooth movement ----------

    private void SetY(double y)
    {
        Move.BeginAnimation(TranslateTransform.YProperty, null);
        Move.Y = y;
    }

    private Task Slide(double to, int ms, IEasingFunction? ease)
    {
        var done = new TaskCompletionSource();
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease, FillBehavior = FillBehavior.HoldEnd };
        animation.Completed += (_, _) => done.TrySetResult();
        Move.BeginAnimation(TranslateTransform.YProperty, animation);
        return done.Task;
    }

    /// <summary>Peeks up from the floor, looks left and right, then pulls himself up.</summary>
    public async Task EnterAsync()
    {
        var version = ++_version;
        _anim.Stop();
        Bubble.Visibility = Visibility.Collapsed;
        Smoke.Visibility = Visibility.Hidden;
        Sprite.Visibility = Visibility.Visible;
        Root.Visibility = Visibility.Visible;
        if (!Animate)
        {
            SetY(0);
            SetMood(BustMood.Neutral);
            return;
        }

        _arriving = true;
        try
        {
            var h = SpriteHeight;
            SetY(h);
            Sprite.Frame = "grip";
            // Only the top of his head and his hands on the floor edge show (row 18 of 48 is the floor).
            await Slide(h * 30 / 48, 420, new CubicEase { EasingMode = EasingMode.EaseOut });
            if (version != _version) return;
            Sprite.Frame = "peekL"; await Task.Delay(320); if (version != _version) return;
            Sprite.Frame = "peekR"; await Task.Delay(320); if (version != _version) return;
            Sprite.Frame = "grip"; await Task.Delay(120); if (version != _version) return;
            // Pull up: a strong push, a small overshoot, then he settles.
            await Slide(-Sprite.Scale * 3, 520, new CubicEase { EasingMode = EasingMode.EaseOut });
            if (version != _version) return;
            Sprite.Frame = "idle";
            await Slide(0, 220, new QuadraticEase { EasingMode = EasingMode.EaseInOut });
        }
        finally { _arriving = false; }
        if (version != _version) return;
        SetMood(_mood);
    }

    /// <summary>Disappears in a puff of smoke.</summary>
    public async Task LeaveAsync()
    {
        var version = ++_version;
        if (!IsIn) return;
        _anim.Stop(); _type.Stop(); _pop.Stop();
        if (Animate)
        {
            Smoke.Visibility = Visibility.Visible;
            Smoke.Frame = "smoke0"; await Task.Delay(70); if (version != _version) return;
            Smoke.Frame = "smoke1"; await Task.Delay(90); if (version != _version) return;
            Sprite.Visibility = Visibility.Hidden;      // he is gone behind the smoke
            Bubble.Visibility = Visibility.Collapsed;
            await Task.Delay(110); if (version != _version) return;
            Smoke.Frame = "smoke2"; await Task.Delay(110); if (version != _version) return;
            Smoke.Frame = "smoke3"; await Task.Delay(110); if (version != _version) return;
        }
        Root.Visibility = Visibility.Hidden;
        Smoke.Visibility = Visibility.Hidden;
        Sprite.Visibility = Visibility.Visible;
        Bubble.Visibility = Visibility.Collapsed;
        SetY(SpriteHeight);
    }

    // ---------- Speech and moods ----------

    /// <summary>Sensei says the text and starts the action of the mood.</summary>
    public void Say(string text, BustMood mood)
    {
        SetMood(mood);
        _pop.Stop(); _type.Stop();
        Bubble.Visibility = Visibility.Visible;
        BubbleText.Text = text;
        BubbleFrame.BorderBrush = (Brush)FindResource(mood switch
        {
            BustMood.Green => "GreenBrush",
            BustMood.Yellow => "GoldBrush",
            BustMood.Red => "RedBrush",
            _ => "AccentBrush",
        });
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

    public void SetMood(BustMood mood)
    {
        _mood = mood;
        if (_arriving) return; // the mood starts when he stands
        _tick = 0;
        Bob.Y = 0;
        Sprite.Frame = FirstFrame(mood);
        _anim.Interval = TimeSpan.FromMilliseconds(mood switch
        {
            BustMood.Thinking => 220,
            BustMood.Green => 260,
            BustMood.Yellow => 380,
            BustMood.Red => 650,
            _ => 160,
        });
        if (Animate && IsIn) _anim.Start(); else _anim.Stop();
    }

    private static string FirstFrame(BustMood mood) => mood switch
    {
        BustMood.Thinking => "think0",
        BustMood.Green => "cheer0",
        BustMood.Yellow => "soso0",
        BustMood.Red => "sad0",
        _ => "idle",
    };

    private void OnAnimTick(object? sender, EventArgs e)
    {
        _tick++;
        switch (_mood)
        {
            case BustMood.Thinking:
                Sprite.Frame = "think" + (_tick % 3);
                break;
            case BustMood.Green:
                // Nods (two frames) and hops a little on every second nod.
                Sprite.Frame = _tick % 2 == 0 ? "cheer0" : "cheer1";
                Bob.Y = _tick % 4 == 1 ? -Sprite.Scale : 0;
                break;
            case BustMood.Yellow:
                Sprite.Frame = _tick % 2 == 0 ? "soso0" : "soso1";
                break;
            case BustMood.Red:
                Sprite.Frame = _tick % 2 == 0 ? "sad0" : "sad1";
                break;
            default:
                // Talks while the bubble types, then blinks now and then.
                if (Typing) Sprite.Frame = _tick % 2 == 0 ? "talk" : "idle";
                else Sprite.Frame = _random.Next(18) == 0 ? "blink" : "idle";
                break;
        }
    }

    private void OnPopTick(object? sender, EventArgs e)
    {
        _popStep++;
        if (_popStep >= PopSteps.Length)
        {
            _pop.Stop();
            BubbleText.UpdateLayout();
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

    public static BustMood MoodOf(FpsColor color) => color switch
    {
        FpsColor.Green => BustMood.Green,
        FpsColor.Yellow => BustMood.Yellow,
        FpsColor.Red => BustMood.Red,
        _ => BustMood.Neutral,
    };
}
