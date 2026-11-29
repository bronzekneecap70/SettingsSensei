using System.Windows;
using System.Windows.Media;
using SettingsSensei.App.Art;

namespace SettingsSensei.App.Controls;

/// <summary>Draws Master RAMen's full-body pixel sprite at a whole-number scale (crisp pixels).</summary>
public sealed class PixelSprite : FrameworkElement
{
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(double), typeof(PixelSprite),
        new FrameworkPropertyMetadata(5.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }

    private static readonly Lazy<Dictionary<char, StreamGeometry>> Layers = new(BuildLayers);

    public PixelSprite()
    {
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    protected override Size MeasureOverride(Size available) =>
        new(SenseiArt.Rows[0].Length * Scale, SenseiArt.Rows.Length * Scale);

    protected override void OnRender(DrawingContext dc)
    {
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        foreach (var (c, geometry) in Layers.Value)
            dc.DrawGeometry(Brush(c), null, geometry);
        dc.Pop();
    }

    private static Brush Brush(char c)
    {
        var rgb = SenseiArt.Colors[c];
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    /// <summary>One geometry per color, one rectangle per run of same-colored pixels (built once).</summary>
    private static Dictionary<char, StreamGeometry> BuildLayers()
    {
        var contexts = new Dictionary<char, (StreamGeometry G, StreamGeometryContext Ctx)>();
        for (var y = 0; y < SenseiArt.Rows.Length; y++)
        {
            var row = SenseiArt.Rows[y];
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
