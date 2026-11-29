using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SettingsSensei.Core.Plan;

namespace SettingsSensei.App.Controls;

/// <summary>What Master RAMen does on the "Can I run it?" tab.</summary>
public enum BustMood { Neutral, Thinking, Green, Yellow, Red }

/// <summary>
/// Master RAMen, chest up. He jumps in from the corner to the middle of the tab (8-bit steps), and jumps back
/// when the user leaves the tab. Each result has its own action: green = staff raised and nodding,
/// yellow = "yes, but" with a rocking hand, red = sad eyes and a slow head shake.
/// When Windows animations are turned off, he appears and leaves at once and does not move.
/// </summary>
public partial class SenseiBust : UserControl
{
    // Jump path from the bottom-right corner to the middle: (x offset, y offset, scale) per step.
    private static readonly (double X, double Y, double S)[] JumpIn =
    {
        (520, 120, 0.35), (430, -40, 0.45), (330, -130, 0.58), (230, -160, 0.70),
        (140, -130, 0.82), (60, -60, 0.93), (0, 0, 1.0), (0, 10, 1.03), (0, 0, 1.0),
    };

    private static readonly double[] PopSteps = { 0.55, 0.85, 1.06, 1.0 };

    private readonly DispatcherTimer _anim = new();
    private readonly DispatcherTimer _type = new() { Interval = TimeSpan.FromMilliseconds(22) };
    private readonly DispatcherTimer _pop = new() { Interval = TimeSpan.FromMilliseconds(45) };
    private readonly Random _random = new();
    private BustMood _mood = BustMood.Neutral;
    private int _tick;
    private int _popStep;
    private int _jumpVersion;

    public SenseiBust()
    {
        InitializeComponent();
        _anim.Tick += OnAnimTick;
        _type.Tick += OnTypeTick;
        _pop.Tick += OnPopTick;
        Unloaded += (_, _) => { _anim.Stop(); _type.Stop(); _pop.Stop(); };
    }

    private static bool Animate => SystemParameters.ClientAreaAnimation;

    public bool IsIn => Root.Visibility == Visibility.Visible;

    private bool Typing => _type.IsEnabled || _pop.IsEnabled;

    /// <summary>Jumps from the bottom-right corner to the middle.</summary>
    public async Task EnterAsync()
    {
        var version = ++_jumpVersion;
        Root.Visibility = Visibility.Visible;
        SetMood(BustMood.Neutral);
        if (Animate)
        {
            Sprite.Frame = "cheer1";  // crouched: the jump looks like a jump
            foreach (var (x, y, s) in JumpIn)
            {
                if (version != _jumpVersion) return;
                Place(x, y, s);
                await Task.Delay(40);
            }
        }
        Place(0, 0, 1);
        Sprite.Frame = "idle";
    }

    /// <summary>Jumps back to the bottom-right corner and goes away.</summary>
    public async Task LeaveAsync()
    {
        var version = ++_jumpVersion;
        if (!IsIn) return;
        _anim.Stop(); _type.Stop(); _pop.Stop();
        Bubble.Visibility = Visibility.Collapsed;
        if (Animate)
        {
            Sprite.Frame = "cheer1";
            for (var i = JumpIn.Length - 3; i >= 0; i--)
            {
                if (version != _jumpVersion) return;
                var (x, y, s) = JumpIn[i];
                Place(x, y, s);
                Root.Opacity = 0.3 + 0.7 * i / (JumpIn.Length - 3);
                await Task.Delay(35);
            }
        }
        if (version != _jumpVersion) return;
        Root.Visibility = Visibility.Hidden;
        Root.Opacity = 1;
        Place(0, 0, 1);
    }

    private void Place(double x, double y, double s)
    {
        Move.X = x; Move.Y = y;
        Zoom.ScaleX = Zoom.ScaleY = s;
    }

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
                Bob.Y = _tick % 4 == 1 ? -6 : 0;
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
