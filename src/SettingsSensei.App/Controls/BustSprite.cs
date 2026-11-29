using System.Windows;
using System.Windows.Media;
using SettingsSensei.App.Art;

namespace SettingsSensei.App.Controls;

/// <summary>Draws one frame of Master RAMen's chest-up pixel art at a whole-number scale (crisp pixels).</summary>
public sealed class BustSprite : FrameworkElement
{
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(double), typeof(BustSprite),
        new FrameworkPropertyMetadata(5.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FrameProperty = DependencyProperty.Register(
        nameof(Frame), typeof(string), typeof(BustSprite),
        new FrameworkPropertyMetadata("idle", FrameworkPropertyMetadataOptions.AffectsRender));

    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }
    public string Frame { get => (string)GetValue(FrameProperty); set => SetValue(FrameProperty, value); }

    private static readonly Dictionary<string, Dictionary<char, StreamGeometry>> Cache = new();
    private static readonly Dictionary<char, Brush> Brushes = SenseiBustArt.Colors.ToDictionary(c => c.Key, c => MakeBrush(c.Value));

    public BustSprite()
    {
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    protected override Size MeasureOverride(Size available) =>
        new(SenseiBustArt.Width * Scale, SenseiBustArt.Height * Scale);

    protected override void OnRender(DrawingContext dc)
    {
        if (!SenseiBustArt.Frames.TryGetValue(Frame ?? "idle", out var rows)) rows = SenseiBustArt.Frames["idle"];
        if (!Cache.TryGetValue(Frame ?? "idle", out var layers))
            Cache[Frame ?? "idle"] = layers = Build(rows);
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        foreach (var (c, geometry) in layers)
            dc.DrawGeometry(Brushes[c], null, geometry);
        dc.Pop();
    }

    private static Brush MakeBrush(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    private static Dictionary<char, StreamGeometry> Build(string[] rows)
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
