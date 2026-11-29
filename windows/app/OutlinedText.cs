using System.Globalization;
using System.Windows;
using System.Windows.Media;

internal sealed class OutlinedText : FrameworkElement
{
    public string Text { get; private set; }
    public FontFamily Family { get; private set; }
    public double Size { get; private set; }
    public Brush Foreground { get; private set; }
    public Brush Outline { get; private set; }

    public OutlinedText(string text, FontFamily family, double size, Brush foreground, Brush outline)
    {
        Text = text; Family = family; Size = size; Foreground = foreground; Outline = outline;
        IsHitTestVisible = false;
    }

    private FormattedText CreateText()
    {
        return new FormattedText(Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(Family, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), Size, Foreground, 1.0);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        FormattedText text = CreateText();
        return new Size(text.Width + 2, text.Height + 2);
    }

    protected override void OnRender(DrawingContext dc)
    {
        FormattedText text = CreateText();
        Geometry geometry = text.BuildGeometry(new Point((ActualWidth - text.Width) / 2, (ActualHeight - text.Height) / 2));
        Pen outline = new Pen(Outline, .85) { LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(Foreground, outline, geometry);
    }
}
