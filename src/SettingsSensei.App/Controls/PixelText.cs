using System.Windows;
using System.Windows.Media;
using SettingsSensei.Core.Art;

namespace SettingsSensei.App.Controls;

/// <summary>
/// Draws text in Sensei's 8-bit pixel font (always upper case). It wraps to the available width.
/// <see cref="VisibleChars"/> shows only the first characters, for the typewriter effect.
/// </summary>
public sealed class PixelText : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(PixelText),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PixelSizeProperty = DependencyProperty.Register(
        nameof(PixelSize), typeof(double), typeof(PixelText),
        new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(PixelText),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VisibleCharsProperty = DependencyProperty.Register(
        nameof(VisibleChars), typeof(int), typeof(PixelText),
        new FrameworkPropertyMetadata(int.MaxValue, FrameworkPropertyMetadataOptions.AffectsRender));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double PixelSize { get => (double)GetValue(PixelSizeProperty); set => SetValue(PixelSizeProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public int VisibleChars { get => (int)GetValue(VisibleCharsProperty); set => SetValue(VisibleCharsProperty, value); }

    private IReadOnlyList<string> _lines = Array.Empty<string>();

    public PixelText()
    {
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); // hard pixel edges, no blur between pixels
    }

    /// <summary>Number of characters after wrapping (what the typewriter counts to).</summary>
    public int TotalChars => _lines.Sum(l => l.Length);

    protected override Size MeasureOverride(Size available)
    {
        var px = PixelSize;
        var maxChars = double.IsInfinity(available.Width)
            ? int.MaxValue
            : Math.Max(1, (int)((available.Width + px) / (PixelFont.Advance * px)));
        _lines = PixelFont.Wrap(Text ?? "", maxChars);
        var widest = _lines.Count == 0 ? 0 : _lines.Max(l => l.Length);
        var width = Math.Max(0, widest * PixelFont.Advance * px - px);
        var height = Math.Max(0, _lines.Count * PixelFont.LineAdvance * px - 3 * px);
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var px = PixelSize;
        var left = VisibleChars;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            for (var li = 0; li < _lines.Count && left > 0; li++)
            {
                var line = _lines[li];
                for (var ci = 0; ci < line.Length && left > 0; ci++, left--)
                {
                    var glyph = PixelFont.Glyph(line[ci]);
                    var ox = ci * PixelFont.Advance * px;
                    var oy = li * PixelFont.LineAdvance * px;
                    for (var y = 0; y < PixelFont.GlyphHeight; y++)
                    {
                        var row = glyph[y];
                        var x = 0;
                        while (x < row.Length)
                        {
                            if (row[x] != '#') { x++; continue; }
                            var run = 1;
                            while (x + run < row.Length && row[x + run] == '#') run++;
                            AddRect(ctx, ox + x * px, oy + y * px, run * px, px);
                            x += run;
                        }
                    }
                }
            }
        }
        geometry.Freeze();
        dc.DrawGeometry(Foreground, null, geometry);
    }

    internal static void AddRect(StreamGeometryContext ctx, double x, double y, double w, double h)
    {
        ctx.BeginFigure(new Point(x, y), true, true);
        ctx.PolyLineTo(new[] { new Point(x + w, y), new Point(x + w, y + h), new Point(x, y + h) }, false, false);
    }
}
