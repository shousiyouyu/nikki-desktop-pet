using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
internal static class VectorDeskExport {
 static StringBuilder svg;static readonly CultureInfo CI=CultureInfo.InvariantCulture;
 static string N(double n){return n.ToString("0.###",CI);}
 static void Shape(string d,string fill,string edge,double width){svg.Append("<path d=\"").Append(d).Append("\" fill=\"").Append(fill).Append("\"");if(edge!=null)svg.Append(" stroke=\"").Append(edge).Append("\" stroke-width=\"").Append(N(width)).Append("\" stroke-linejoin=\"round\"");svg.AppendLine("/>");}
 static void Round(double x,double y,double w,double h,double r,string fill,string edge,double line){Shape("M"+N(x+r)+","+N(y)+" H"+N(x+w-r)+" Q"+N(x+w)+","+N(y)+" "+N(x+w)+","+N(y+r)+" V"+N(y+h-r)+" Q"+N(x+w)+","+N(y+h)+" "+N(x+w-r)+","+N(y+h)+" H"+N(x+r)+" Q"+N(x)+","+N(y+h)+" "+N(x)+","+N(y+h-r)+" V"+N(y+r)+" Q"+N(x)+","+N(y)+" "+N(x+r)+","+N(y)+" Z",fill,edge,line);}
 static void Text(string text,Rect bounds,string ink,Typeface typeface){if(text.Length==0)return;
 double cx=bounds.Left+bounds.Width/2,cy=bounds.Top+bounds.Height/2;
 if(text=="←" || text=="↑" || text=="↵" || text=="◇") {
 string d=text=="←"?"M"+N(cx+8)+","+N(cy)+" H"+N(cx-8)+" M"+N(cx-2)+","+N(cy-6)+" L"+N(cx-8)+","+N(cy)+" L"+N(cx-2)+","+N(cy+6):
 text=="↑"?"M"+N(cx)+","+N(cy+8)+" V"+N(cy-8)+" M"+N(cx-6)+","+N(cy-2)+" L"+N(cx)+","+N(cy-8)+" L"+N(cx+6)+","+N(cy-2):
 text=="↵"?"M"+N(cx+7)+","+N(cy-8)+" V"+N(cy+3)+" H"+N(cx-8)+" M"+N(cx-3)+","+N(cy-2)+" L"+N(cx-8)+","+N(cy+3)+" L"+N(cx-3)+","+N(cy+8):
 "M"+N(cx)+","+N(cy-7)+" L"+N(cx+7)+","+N(cy)+" L"+N(cx)+","+N(cy+7)+" L"+N(cx-7)+","+N(cy)+" Z";
 Shape(d,"none",ink,1.8);return; }
double size=text.Length>2?14:19;var ft=new FormattedText(text,CI,FlowDirection.LeftToRight,typeface,size,Brushes.Black,1);var geometry=PathGeometry.CreateFromGeometry(ft.BuildGeometry(new Point(bounds.Left+(bounds.Width-ft.Width)/2,bounds.Top+(bounds.Height-ft.Height)/2)));string path=geometry.ToString(CI);if(path.StartsWith("F0")||path.StartsWith("F1"))path=path.Substring(2);Shape(path,ink,null,0);}
 static void Begin(string box,string title){svg=new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\""+box+"\"><title>"+title+"</title>\n");}
 [STAThread]static void Main(string[] args){
 string project=args[0],assets=Path.Combine(project,"windows","app","assets");
 var assembly=Assembly.LoadFrom(Path.Combine(project,"windows","build","桌面暖喵.exe"));
 var canvas=assembly.GetType("HeatmapCanvas");var cells=(IEnumerable)canvas.GetField("Cells",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
 var face=new Typeface(new FontFamily(new Uri(Path.Combine(project,"windows","build","Fonts")+Path.DirectorySeparatorChar),"./#龚帆乐淘体"),FontStyles.Normal,FontWeights.Medium,FontStretches.Normal);
 Begin("0 0 1450 454","粉色奶油全键盘 · 纯矢量描绘");
 svg.AppendLine("<g transform=\"translate(1450,454) scale(-1,-1)\">");
 // Single flat shell. No inset rims, side walls, shadows or enamel highlights.
 Round(3,3,1444,448,64,"#E7C4CC","#C5A2A5",2.6);
 Round(1162,34,239,56,17,"#EED8DB",null,0);
 int count=0;
 foreach(object item in cells){Type t=item.GetType();Rect b=(Rect)t.GetField("Bounds").GetValue(item);string label=(string)t.GetField("Label").GetValue(item);int code=(int)t.GetField("Code").GetValue(item);Rect key=new Rect(42+b.X*1.44,34+b.Y*1.44,b.Width*1.44-2,b.Height*1.44-2);
 bool accent=code==27||code==13||code==0x100D;
 bool cream=(b.Y==96||b.Y==138||b.Y==180)&&label.Length==1 || code>=96&&code<=105 || code==32;
 string color=accent?"#D9AFBC":cream?"#FEF2ED":"#EED8DB";
 // Soft key shapes use one fill and a single subtle edge.
 Round(key.X,key.Y,key.Width,key.Height,15,color,"#CEB3B7",1.15);
 if(code==8)label="←";else if(code==13||code==0x100D)label="↵";
 else if(code==160||code==161)label="↑";else if(code==9)label="Tab";
 else if(code==91||code==92)label="◇";else if(code==93)label="";
 else if(label=="Pr"||label=="Sc"||label=="Ps"||label=="Caps"||label=="Num")label="";
 Text(label,key,"#B19398",face);count++;

 }
 svg.AppendLine("</g></svg>");File.WriteAllText(Path.Combine(assets,"pink-keyboard.svg"),svg.ToString(),new UTF8Encoding(false));
 Begin("0 0 200 340","粉色兔子鼠标 · 纯矢量描绘");
 // One rounded cream silhouette; the only division marks the two switches.
 Shape("M100,6 C42,6 9,53 9,131 L9,229 C9,295 41,334 100,334 C159,334 191,295 191,229 L191,131 C191,53 158,6 100,6 Z","#FEF2ED","#C5A2A5",2.6);
 Shape("M10,190 Q100,173 190,190 L190,230 C190,292 159,333 100,333 C41,333 10,292 10,230 Z","#EED8DB",null,0);
 Shape("M11,190 Q100,173 189,190 M100,182 L100,326","none","#C5A2A5",2.2);
 Round(88,218,24,53,12,"#D9AFBC",null,0);
 // Keep the rabbit as a quiet, single-color emblem rather than a detailed decal.
 Shape("M80,94 C68,87 71,72 85,70 C92,61 107,61 115,70 C129,72 132,87 120,94 L120,117 C120,133 105,133 105,117 L105,107 L95,107 L95,117 C95,133 80,133 80,117 Z","#E7C4CC",null,0);
 Shape("M88,84 A2,2 0 1 0 92,84 A2,2 0 1 0 88,84 Z M107,84 A2,2 0 1 0 111,84 A2,2 0 1 0 107,84 Z","#B19398",null,0);
 svg.AppendLine("</svg>");File.WriteAllText(Path.Combine(assets,"pink-rabbit-mouse.svg"),svg.ToString(),new UTF8Encoding(false));
 Console.WriteLine("Exported vector keyboard ("+count+" keys) and rabbit mouse; all labels outlined.");
 }
}
