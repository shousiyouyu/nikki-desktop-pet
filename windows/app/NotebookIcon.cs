using System;
using System.Windows;
using System.Windows.Media;

// Vector artwork stays crisp when the pet is resized or the display DPI changes.
internal sealed class NotebookIcon : FrameworkElement
{
    static readonly SvgArtwork Art = SvgArtwork.Load("pink-notebook.svg", null, null, null, null, null, null, null, null, null);
    public NotebookIcon() { IsHitTestVisible = false; }
    protected override Size MeasureOverride(Size availableSize) { return new Size(64, 68); }
    protected override void OnRender(DrawingContext dc)
    {
        double scale = Math.Min(ActualWidth / Art.ViewBox.Width, ActualHeight / Art.ViewBox.Height);
        double width = Art.ViewBox.Width * scale, height = Art.ViewBox.Height * scale;
        SvgArtwork.Draw(dc, Art.Base, new Rect((ActualWidth - width) / 2, (ActualHeight - height) / 2, width, height), Art.ViewBox);
    }
}
