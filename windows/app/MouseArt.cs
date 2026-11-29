using System;
using System.Windows;
using System.Windows.Media;
public static class MouseArt {
 public static readonly Point Center=new Point(104,274);
 public static readonly Point PawTarget=new Point(104,264);
 internal static readonly SvgArtwork Board=SvgArtwork.Load("pink-keyboard.svg",null,null,null,null,null,null,null,null,null);
 internal static readonly SvgArtwork Mouse=SvgArtwork.Load("pink-rabbit-mouse.svg",null,null,null,null,null,null,null,null,null);
 internal static readonly SvgArtwork FlatMouse=SvgArtwork.Load("nikki-flat-mouse.svg",null,null,null,null,null,null,null,null,null);
 public static void Draw(DrawingContext dc,MouseStyle style,double left,double right) {
 var artwork=style==MouseStyle.NikkiFlat?FlatMouse:Mouse;
 SvgArtwork.Draw(dc,artwork.Base,new Rect(88,248,32,54),artwork.ViewBox);
 if(left>0 || right>0)dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(Math.Min(1,Math.Max(left,right))*65),255,255,255)),null,new Rect(left>=right?104:88,280,16,15),6,6);
 }
 public static void Draw(DrawingContext dc,MouseStyle style,double glow) {Draw(dc,style,glow,0);}
}
