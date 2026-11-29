using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
public static class DeskArt {
 private static readonly Dictionary<string,FormattedText> CapText=new Dictionary<string,FormattedText>();
 private static readonly Brush CapInk=Brushes.White,CapFill=new SolidColorBrush(Color.FromRgb(242,159,194)),CapShade=new SolidColorBrush(Color.FromRgb(217,121,162));
 private static readonly Pen CapOutline=new Pen(Brushes.White,1.1);
 public static Point KeyPoint(int vk){Point key=HeatmapCanvas.KeyCenter(vk);return new Point(355-(42+key.X*1.44)/1450*225,303-(34+key.Y*1.44)/454*55);}
 private static readonly SvgArtwork FlatBoard=SvgArtwork.Load("nikki-flat-keyboard.svg",null,null,null,null,null,null,null,null,null);
 public static void DrawKeyboard(DrawingContext dc,KeyboardStyle style,IDictionary<int,double> highlights){var board=style==KeyboardStyle.NikkiFlat?FlatBoard:MouseArt.Board;SvgArtwork.Draw(dc,board.Base,new Rect(130,248,225,55),board.ViewBox);}
 public static void DrawDesk(DrawingContext dc,IDictionary<int,double> highlights,double left,double right,KeyboardStyle keyboard,MouseStyle mouse,Vector offset=default(Vector)){
 DrawKeyboard(dc,keyboard,highlights);dc.PushTransform(new TranslateTransform(offset.X,offset.Y));MouseArt.Draw(dc,mouse,left,right);dc.Pop();}
    public static void DrawCap(DrawingContext dc, string label, Point center, double opacity, double angle)
    {
        if (String.IsNullOrEmpty(label) || opacity <= .001) return;
        FormattedText glyph;
        if (!CapText.TryGetValue(label, out glyph))
        {
            glyph = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(AppFonts.Body, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                label.Length > 3 ? 10.5 : 13.5, CapInk, 1.0);
            if (CapText.Count < 256) CapText.Add(label, glyph);
        }
        double width = Math.Max(25, glyph.Width + 9);
        const double height = 19;
        dc.PushOpacity(Math.Min(1, opacity));
        dc.PushTransform(new TranslateTransform(center.X, center.Y));
        dc.PushTransform(new RotateTransform(angle));
        dc.DrawRoundedRectangle(CapShade, CapOutline, new Rect(-width / 2 + .3, -height / 2 + 1.3, width, height), 4, 4);
        dc.DrawRoundedRectangle(CapFill, CapOutline, new Rect(-width / 2, -height / 2, width, height - .5), 4, 4);
        dc.DrawText(glyph, new Point(-glyph.Width / 2, -glyph.Height / 2 - .8));
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }
}
