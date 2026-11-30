using System.Windows;
using System.Windows.Media;
using SettingsSensei.App.Art;
using SettingsSensei.App.Services;
using SettingsSensei.Core;

namespace SettingsSensei.App.Controls;

/// <summary>
/// Draws Master RAMen's full-body pixel sprite at a whole-number scale (crisp pixels).
/// Near a holiday he wears his costume (see <see cref="HolidayCostume"/>).
/// </summary>
public sealed class PixelSprite : FrameworkElement
{
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(double), typeof(PixelSprite),
        new FrameworkPropertyMetadata(5.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }

    private sealed record Look(string[] Rows, Dictionary<char, int> Colors, int OriginX, Dictionary<char, StreamGeometry> Layers);

    private static readonly Dictionary<Holiday, Look> Looks = new();

    private static Look LookFor(Holiday holiday)
    {
        if (Looks.TryGetValue(holiday, out var look)) return look;
        var rows = holiday switch
        {
            Holiday.Halloween => SenseiHolidayArt.Halloween,
            Holiday.Christmas => SenseiHolidayArt.Christmas,
            Holiday.NewYear => SenseiHolidayArt.NewYear,
            Holiday.Valentine => SenseiHolidayArt.Valentine,
            Holiday.StPatrick => SenseiHolidayArt.StPatrick,
            Holiday.Easter => SenseiHolidayArt.Easter,
            Holiday.July4 => SenseiHolidayArt.July4,
            Holiday.Thanksgiving => SenseiHolidayArt.Thanksgiving,
            _ => SenseiArt.Rows,
        };
        var colors = holiday == Holiday.None ? SenseiArt.Colors : SenseiHolidayArt.Colors;
        var originX = holiday == Holiday.None ? 0 : SenseiHolidayArt.Origins[holiday.ToString()].X;
        look = new Look(rows, colors, originX, BuildLayers(rows));
        Looks[holiday] = look;
        return look;
    }

    private Look Current => LookFor(HolidayCostume.Current);

    /// <summary>How many sprite pixels the costume adds on the right of the normal sprite (a flag, a heart).</summary>
    public int RightExtra => Current.Rows[0].Length - Current.OriginX - SenseiArt.Rows[0].Length;

    /// <summary>Raised after the costume changes, so a parent can move the bubble tail.</summary>
    public event Action? CostumeChanged;

    public PixelSprite()
    {
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        Loaded += (_, _) => HolidayCostume.Changed += OnCostumeChanged;
        Unloaded += (_, _) => HolidayCostume.Changed -= OnCostumeChanged;
    }

    private void OnCostumeChanged()
    {
        InvalidateMeasure();
        InvalidateVisual();
        CostumeChanged?.Invoke();
    }

    protected override Size MeasureOverride(Size available) =>
        new(Current.Rows[0].Length * Scale, Current.Rows.Length * Scale);

    protected override void OnRender(DrawingContext dc)
    {
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        var look = Current;
        foreach (var (c, geometry) in look.Layers)
            dc.DrawGeometry(Brush(look.Colors[c]), null, geometry);
        dc.Pop();
    }

    private static Brush Brush(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    /// <summary>One geometry per color, one rectangle per run of same-colored pixels (built once).</summary>
    private static Dictionary<char, StreamGeometry> BuildLayers(string[] rows)
    {
        var contexts = new Dictionary<char, (StreamGeometry G, StreamGeometryContext Ctx)>();
        for (var y = 0; y < rows.Length; y++)
        {
            var row = rows[y];
            var x = 0;
            while (x < row.Length)
            {
                var c = row[x];
                if (c == '.') { x++; continue; }
                var run = 1;
                while (x + run < row.Length && row[x + run] == c) run++;
                if (!contexts.TryGetValue(c, out var entry))
                {
                    var g = new StreamGeometry();
                    entry = (g, g.Open());
                    contexts[c] = entry;
                }
                PixelText.AddRect(entry.Ctx, x, y, run, 1);
                x += run;
            }
        }
        var result = new Dictionary<char, StreamGeometry>();
        foreach (var (c, (g, ctx)) in contexts)
        {
            ctx.Close();
            g.Freeze();
            result[c] = g;
        }
        return result;
    }
}
