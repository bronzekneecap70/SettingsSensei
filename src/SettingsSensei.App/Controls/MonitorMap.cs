using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SettingsSensei.Core.Hardware;

namespace SettingsSensei.App.Controls;

/// <summary>
/// Draws the monitors where Windows display settings has them (position, size, portrait or landscape).
/// Each tile has "Use this one" and "Identify". Read-only: it does not change any Windows setting.
/// </summary>
public sealed class MonitorMap : Canvas
{
    private const double MaxWidth_ = 640;
    private const double MaxHeight_ = 170;
    private const double MinTile = 118;
    private const double Gap = 4;

    public event Action<MonitorInfo>? UseRequested;
    public event Action<MonitorInfo>? IdentifyRequested;

    private IReadOnlyList<MonitorInfo> _monitors = Array.Empty<MonitorInfo>();
    private MonitorInfo? _inUse;
    private bool _identifyEnabled = true;
    private double _fitWidth = MaxWidth_;

    public MonitorMap()
    {
        // Fit the space of the parent (a ScrollViewer gives unlimited width, so read its real width).
        Loaded += (_, _) =>
        {
            if (Parent is FrameworkElement host)
            {
                host.SizeChanged += (_, e) => FitWidth = e.NewSize.Width - 2;
                FitWidth = host.ActualWidth - 2;
            }
        };
    }

    /// <summary>The width the map may use. The map shrinks to fit, so it never needs a scroll bar.</summary>
    public double FitWidth
    {
        get => _fitWidth;
        set
        {
            var w = Math.Max(200, Math.Min(MaxWidth_, value));
            if (Math.Abs(w - _fitWidth) < 1) return;
            _fitWidth = w;
            Build();
        }
    }

    public void Show(IReadOnlyList<MonitorInfo> monitors, MonitorInfo? inUse)
    {
        _monitors = monitors;
        _inUse = inUse;
        Build();
    }

    public bool IdentifyEnabled
    {
        get => _identifyEnabled;
        set { _identifyEnabled = value; Build(); }
    }

    private void Build()
    {
        Children.Clear();
        var list = _monitors.Where(m => m.PixelWidth > 0 && m.PixelHeight > 0).ToList();
        if (list.Count == 0) { Width = Height = 0; return; }

        double left = list.Min(m => m.X), top = list.Min(m => m.Y);
        double right = list.Max(m => m.X + m.PixelWidth), bottom = list.Max(m => m.Y + m.PixelHeight);
        var scale = Math.Min(_fitWidth / (right - left), MaxHeight_ / (bottom - top));
        // Keep the smallest tile big enough for its text and buttons, but never wider than the space.
        var smallest = list.Min(m => Math.Min(m.PixelWidth, m.PixelHeight));
        scale = Math.Min(Math.Max(scale, MinTile / smallest), _fitWidth / (right - left));

        Width = (right - left) * scale;
        Height = (bottom - top) * scale;

        foreach (var m in list)
        {
            var tile = Tile(m, m == _inUse);
            tile.Width = Math.Max(0, m.PixelWidth * scale - 2 * Gap);
            tile.Height = Math.Max(0, m.PixelHeight * scale - 2 * Gap);
            SetLeft(tile, (m.X - left) * scale + Gap);
            SetTop(tile, (m.Y - top) * scale + Gap);
            Children.Add(tile);
        }
    }

    private Border Tile(MonitorInfo m, bool inUse)
    {
        var stack = new StackPanel { Margin = new Thickness(10, 8, 10, 8) };
        stack.Children.Add(new TextBlock
        {
            Text = m.DisplayName,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        stack.Children.Add(new TextBlock
        {
            Text = $"{m.Native} · {m.RefreshHz} Hz" + (m.IsPortrait ? " · portrait" : ""),
            FontSize = 11,
            Foreground = Res("MutedBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 6),
        });

        var buttons = new WrapPanel();
        if (inUse)
        {
            buttons.Children.Add(new Border
            {
                Background = Res("GreenTagBrush"),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 0, 6, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "In use", FontSize = 11, Foreground = Res("GreenBrush") },
            });
        }
        else
        {
            buttons.Children.Add(SmallButton("Use this one", () => UseRequested?.Invoke(m)));
        }
        var identify = SmallButton("Identify", () => IdentifyRequested?.Invoke(m));
        identify.IsEnabled = _identifyEnabled;
        identify.ToolTip = "Sensei shows which screen this is.";
        buttons.Children.Add(identify);
        stack.Children.Add(buttons);

        return new Border
        {
            Background = Res("CardBrush"),
            BorderBrush = Res(inUse ? "AccentBrush" : "LineBrush"),
            BorderThickness = new Thickness(inUse ? 2 : 1),
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Child = stack,
        };
    }

    private Button SmallButton(string text, Action click)
    {
        var b = new Button
        {
            Content = text,
            Style = (Style)FindResource("GhostButton"),
            Padding = new Thickness(9, 3, 9, 3),
            FontSize = 11,
            Margin = new Thickness(0, 0, 6, 4),
        };
        b.Click += (_, _) => click();
        return b;
    }

    private Brush Res(string key) => (Brush)FindResource(key);
}
