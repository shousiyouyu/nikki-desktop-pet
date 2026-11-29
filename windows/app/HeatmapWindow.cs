using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Drawing = System.Drawing;

internal enum HeatmapPalette { MintCoral, Lavender, Aqua, Rose }

internal static class HeatmapColors
{
    private static readonly Dictionary<HeatmapPalette,Drawing.Bitmap> swatches = new Dictionary<HeatmapPalette,Drawing.Bitmap>();
    public static string Name(HeatmapPalette palette)
    {
        switch (palette) { case HeatmapPalette.MintCoral: return "薄荷珊瑚"; case HeatmapPalette.Lavender: return "蓝紫雾"; case HeatmapPalette.Aqua: return "冰川青"; default: return "蓝粉莓"; }
    }
    public static Color At(HeatmapPalette palette, double amount)
    {
        Color a, b, c;
        switch (palette)
        {
            case HeatmapPalette.Lavender: a=Color.FromRgb(0x91,0xCA,0xDF); b=Color.FromRgb(0xD7,0xD1,0xE7); c=Color.FromRgb(0x9B,0x7C,0xBC); break;
            case HeatmapPalette.Aqua: a=Color.FromRgb(0xA8,0xC3,0xD5); b=Color.FromRgb(0xD5,0xE8,0xE8); c=Color.FromRgb(0x50,0xC8,0xC3); break;
            case HeatmapPalette.Rose: a=Color.FromRgb(0xA9,0xD0,0xEA); b=Color.FromRgb(0xF0,0xD4,0xE0); c=Color.FromRgb(0xD3,0x4D,0x84); break;
            default: a=Color.FromRgb(0x6F,0xB4,0xA7); b=Color.FromRgb(0xE6,0xEA,0xDC); c=Color.FromRgb(0xDD,0x4C,0x3C); break;
        }
        amount = Math.Max(0, Math.Min(1, amount));
        return amount < .5 ? Blend(a,b,amount*2) : Blend(b,c,(amount-.5)*2);
    }
    public static Drawing.Bitmap Swatch(HeatmapPalette palette)
    {
        Drawing.Bitmap bitmap;
        if (swatches.TryGetValue(palette,out bitmap)) return bitmap;
        bitmap=new Drawing.Bitmap(64,14);
        for(int x=0;x<bitmap.Width;x++)
        {
            Color c=At(palette,x/(double)(bitmap.Width-1));
            for(int y=0;y<bitmap.Height;y++) bitmap.SetPixel(x,y,Drawing.Color.FromArgb(c.R,c.G,c.B));
        }
        swatches[palette]=bitmap;return bitmap;
    }
    private static Color Blend(Color x, Color y, double p)
    { return Color.FromRgb((byte)(x.R+(y.R-x.R)*p),(byte)(x.G+(y.G-x.G)*p),(byte)(x.B+(y.B-x.B)*p)); }
}

internal sealed class HeatmapWindow : Window
{
    private readonly HeatmapCanvas drawing;
    public HeatmapWindow(IDictionary<int,long> keys, long totalKeys, long mouseClicks, long[] hourly, HeatmapPalette palette, Preferences preferences)
    {
        FontFamily=AppFonts.Body;
        Title = "今日输入热力图"; Width = 1420; Height = 500; MinWidth = 1080; MinHeight = 400;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.CanResizeWithGrip;
        drawing = new HeatmapCanvas(keys, totalKeys, mouseClicks, hourly, palette);
        drawing.BackgroundOpacity=preferences.HeatmapOpacity;
        drawing.BackgroundColor=(Color)ColorConverter.ConvertFromString(preferences.HeatmapBackgroundColor);
        drawing.FontColor=(Color)ColorConverter.ConvertFromString(preferences.HeatmapTextColor);
        var layout = new Grid(); layout.Children.Add(drawing);
        var opacityPanel=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,20,75,0) };
        var backgroundButton=ColorButton("背景颜色","同时调整热力图与小时曲线背景颜色");
        var textButton=ColorButton("字体颜色","调整键位、次数及曲线文字颜色");
        backgroundButton.Click+=delegate { PickColor(preferences,true,backgroundButton); };
        textButton.Click+=delegate { PickColor(preferences,false,textButton); };
        opacityPanel.Children.Add(backgroundButton);opacityPanel.Children.Add(textButton);
        opacityPanel.Children.Add(new TextBlock {Text="背景不透明度",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
        var opacity=new Slider { Minimum=0,Maximum=1,Value=preferences.HeatmapOpacity,Width=130,Margin=new Thickness(10,0,0,0),ToolTip="仅调节背景不透明度，保留文字和键位" };
        opacity.ValueChanged+=delegate { drawing.BackgroundOpacity=opacity.Value;preferences.HeatmapOpacity=opacity.Value;drawing.InvalidateVisual(); };
        opacity.PreviewMouseLeftButtonUp+=delegate {preferences.Save();};
        Closed+=delegate {preferences.Save();};opacityPanel.Children.Add(opacity);layout.Children.Add(opacityPanel);
        var close = new Button { Content = "×", Width = 34, Height = 30, FontSize = 22, Padding = new Thickness(0),
            Foreground = Brushes.White, Background = new SolidColorBrush(Color.FromArgb(120, 20, 28, 36)),
            BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 14, 18, 0), Cursor = System.Windows.Input.Cursors.Hand };
        close.Click += delegate { Close(); }; layout.Children.Add(close); Content = layout;
        KeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
        MouseLeftButtonDown += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e) { if (e.GetPosition(this).Y < 70) DragMove(); };
    }
    private static Button ColorButton(string title,string hint)
    {
        var button=new Button {Content=new OutlinedText(title,AppFonts.Logo,20,
            new SolidColorBrush(Color.FromRgb(239,112,171)),new SolidColorBrush(Color.FromRgb(255,238,174))),
            Width=108,Height=34,Margin=new Thickness(0,0,12,0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),
            Cursor=System.Windows.Input.Cursors.Hand,ToolTip=hint};
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
        content.SetBinding(ContentPresenter.ContentProperty,new System.Windows.Data.Binding("Content") {RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.AppendChild(content);button.Template=new ControlTemplate(typeof(Button)) {VisualTree=border};
        return button;
    }
    private void PickColor(Preferences preferences,bool background,Button button)
    {
        Color current=background?drawing.BackgroundColor:drawing.FontColor;
        using(var picker=new System.Windows.Forms.ColorDialog())
        {
            picker.FullOpen=true;picker.Color=Drawing.Color.FromArgb(current.R,current.G,current.B);
            if(picker.ShowDialog(new NativeOwner(new System.Windows.Interop.WindowInteropHelper(this).Handle))!=System.Windows.Forms.DialogResult.OK)return;
            Color selected=Color.FromRgb(picker.Color.R,picker.Color.G,picker.Color.B);
            string hex=String.Format("#{0:X2}{1:X2}{2:X2}",selected.R,selected.G,selected.B);
            if(background){drawing.BackgroundColor=selected;preferences.HeatmapBackgroundColor=hex;}
            else {drawing.FontColor=selected;preferences.HeatmapTextColor=hex;}
            drawing.InvalidateVisual();preferences.Save();
        }
    }
    private sealed class NativeOwner : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle {get;private set;}
        public NativeOwner(IntPtr handle){Handle=handle;}
    }
    public void SetPalette(HeatmapPalette palette) { drawing.Palette = palette; drawing.InvalidateVisual(); }
    public void RefreshStats(IDictionary<int,long> keys, long totalKeys, long mouseClicks, long[] hourly) { drawing.RefreshStats(keys,totalKeys,mouseClicks,hourly); }
}

internal sealed class HeatmapCanvas : FrameworkElement
{
    private sealed class Cell
    {
        public readonly string Label; public readonly int Code; public readonly Rect Bounds;
        public Cell(string label,int code,double x,double y,double w,double h) { Label=label;Code=code;Bounds=new Rect(x,y,w,h); }
    }
    private const double DesignWidth = 1420, DesignHeight = 500;
    private const double KeyW = 40, KeyH = 40, Gap = 2;
    private static readonly List<Cell> Cells = CreateKeyboard();
    private IDictionary<int,long> keys;
    private long totalKeys, mouseClicks;
    private long[] hourly;
    public HeatmapPalette Palette;
    public double BackgroundOpacity=.78;
    private static readonly Brush White = Brushes.White;
    public Color BackgroundColor=Color.FromRgb(255,214,230);
    public Color FontColor=Colors.White;
    private Brush FontBrush {get {return new SolidColorBrush(FontColor);}}
    private Brush PanelBrush {get {Color color=BackgroundColor;color.A=(byte)Math.Round(255*Math.Max(0,Math.Min(1,BackgroundOpacity)));return new SolidColorBrush(color);}}
    private static readonly Pen CellOutline = new Pen(new SolidColorBrush(Color.FromRgb(255, 238, 174)), 1.25);
    public HeatmapCanvas(IDictionary<int,long> counts, long totalCount, long clicks, long[] hours, HeatmapPalette palette)
    { keys=counts; totalKeys=totalCount; mouseClicks=clicks; hourly=hours??new long[24]; Palette=palette; CellOutline.Freeze(); }
    public void RefreshStats(IDictionary<int,long> counts,long keyCount,long clicks,long[] hours)
    { keys=counts;totalKeys=keyCount;mouseClicks=clicks;hourly=hours??new long[24];InvalidateVisual(); }

    private static List<Cell> CreateKeyboard()
    {
        List<Cell> result = new List<Cell>();
        Action<string,int,double,double,double,double> add = (label,code,x,y,w,h) => result.Add(new Cell(label,code,x,y,w,h));
        Action<double,double,string[],int[],double[]> row = (x,y,labels,codes,widths) => {
            double cursor=x;
            for(int i=0;i<labels.Length;i++) { double width=widths==null?KeyW:widths[i]; add(labels[i],codes[i],cursor,y,width,KeyH); cursor+=width+Gap; }
        };
        // Geometry follows the supplied 104-key reference diagram (40 px key unit).
        add("Esc",27,0,0,KeyW,KeyH);
        row(86,0,new[]{"F1","F2","F3","F4"},new[]{112,113,114,115},null);
        row(274,0,new[]{"F5","F6","F7","F8"},new[]{116,117,118,119},null);
        row(464,0,new[]{"F9","F10","F11","F12"},new[]{120,121,122,123},null);
        row(644,0,new[]{"Pr","Sc","Ps"},new[]{44,145,19},null);
        row(0,54,new[]{"~","1","2","3","4","5","6","7","8","9","0","-","=","Back"},
            new[]{192,49,50,51,52,53,54,55,56,57,48,189,187,8},new[]{40d,40,40,40,40,40,40,40,40,40,40,40,40,84});
        row(644,54,new[]{"Ins","Hm","Pu"},new[]{45,36,33},null);
        row(778,54,new[]{"Num","/","*","-"},new[]{144,111,106,109},null);
        row(0,96,new[]{"Tab","Q","W","E","R","T","Y","U","I","O","P","[","]","\\"},
            new[]{9,81,87,69,82,84,89,85,73,79,80,219,221,220},new[]{62d,40,40,40,40,40,40,40,40,40,40,40,40,62});
        row(644,96,new[]{"Del","End","Pd"},new[]{46,35,34},null);
        row(778,96,new[]{"7","8","9"},new[]{103,104,105},null); add("+",107,904,96,40,82);
        row(0,138,new[]{"Caps","A","S","D","F","G","H","J","K","L",";","'","Enter"},
            new[]{20,65,83,68,70,71,72,74,75,76,186,222,13},new[]{72d,40,40,40,40,40,40,40,40,40,40,40,94});
        add("4",100,778,138,40,KeyH); add("5",101,820,138,40,KeyH); add("6",102,862,138,40,KeyH);
        add("↑",38,686,180,40,KeyH);
        row(0,180,new[]{"Shift","Z","X","C","V","B","N","M",",",".","/","Shift"},
            new[]{160,90,88,67,86,66,78,77,188,190,191,161},new[]{94d,40,40,40,40,40,40,40,40,40,40,114});
        add("1",97,778,180,40,KeyH); add("2",98,820,180,40,KeyH); add("3",99,862,180,40,KeyH); add("Enter",0x100D,904,180,40,82);
        row(0,222,new[]{"Ctrl","Win","Alt","","Alt","Win","Menu","Ctrl"},
            new[]{162,91,164,32,165,92,93,163},new[]{50d,52,50,258,50,50,52,54});
        row(644,222,new[]{"←","↓","→"},new[]{37,40,39},null);
        add("0",96,778,222,82,KeyH); add(".",110,862,222,40,KeyH);
        return result;
    }

    internal static Point KeyCenter(int code)
    { Cell cell=Cells.Find(k=>k.Code==code);return cell==null?new Point(310,180):new Point(cell.Bounds.Left+cell.Bounds.Width/2,cell.Bounds.Top+cell.Bounds.Height/2); }
    protected override void OnRender(DrawingContext dc)
    {
        double scale=Math.Min(ActualWidth/DesignWidth,ActualHeight/DesignHeight);
        if(scale<=0) return;
        dc.PushTransform(new TranslateTransform((ActualWidth-DesignWidth*scale)/2,(ActualHeight-DesignHeight*scale)/2));
        dc.PushTransform(new ScaleTransform(scale,scale));
        dc.DrawRoundedRectangle(PanelBrush,null,new Rect(14,80,986,350),18,18);
        DrawLogoTitle(dc,"今日输入热力图",new Point(30,16));
        DrawShadowText(dc,DateTime.Now.ToString("yyyy-MM-dd")+"  ·  "+HeatmapColors.Name(Palette),14,FontWeights.Medium,new Point(32,52));
        long max=keys.Count==0?0:keys.Values.Max();
        dc.PushTransform(new TranslateTransform(30,118));
        foreach(Cell cell in Cells) DrawCell(dc,cell,max);
        dc.Pop();
        DrawHourlyCurve(dc);
        DrawShadowText(dc,"当日总输入次数  "+(totalKeys+mouseClicks).ToString("N0")+"   按键 "+totalKeys.ToString("N0")+"  ·  鼠标 "+mouseClicks.ToString("N0"),19,FontWeights.SemiBold,new Point(30,444));
        DrawShadowText(dc,"按 Esc 或点击右上角关闭",12,FontWeights.Medium,new Point(1120,462));
        dc.Pop(); dc.Pop();
    }
    private void DrawCell(DrawingContext dc,Cell cell,long max)
    {
        long value;keys.TryGetValue(cell.Code,out value);
        double intensity=max==0||value==0?0:Math.Log(value+1)/Math.Log(max+1);
        Rect rect=cell.Bounds;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(74,255,255,255)),CellOutline,rect,7,7);
        if(value>0)
        {
            Color color=HeatmapColors.At(Palette,.12+intensity*.88);color.A=174;
            dc.DrawRoundedRectangle(new SolidColorBrush(color),null,rect,7,7);
        }
        double labelSize=cell.Label.Length>4?10:cell.Label.Length>2?11.5:14;
        var label=new FormattedText(cell.Label,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(cell.Label.Any(Char.IsLetterOrDigit)?AppFonts.Logo:AppFonts.Body,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),labelSize,FontBrush,1.0);
        double labelY=rect.Top+(value>0?7:((rect.Height-label.Height)/2));
        dc.DrawText(label,new Point(rect.Left+(rect.Width-label.Width)/2,labelY));
        if(value>0)
        {
            var count=Text(value.ToString("N0"),10,FontWeights.Medium);
            dc.DrawText(count,new Point(rect.Left+(rect.Width-count.Width)/2,rect.Bottom-14));
        }
    }
    private FormattedText Text(string text,double size,FontWeight weight,Brush brush=null)
    { return new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(AppFonts.Body,FontStyles.Normal,weight,FontStretches.Normal),size,brush??FontBrush,1.0); }
    private static void DrawLogoTitle(DrawingContext dc,string title,Point origin)
    {
        var text=new FormattedText(title,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(AppFonts.Logo,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),29,new SolidColorBrush(Color.FromRgb(239,112,171)),1.0);
        Geometry shape=text.BuildGeometry(origin);var edge=new Pen(new SolidColorBrush(Color.FromRgb(255,238,174)),1.15);edge.LineJoin=PenLineJoin.Round;
        dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(243,135,190)),edge,shape);
    }
    internal static long[] CompleteHourlyCounts(long[] source)
    {
        var counts=new long[24];
        if(source!=null)for(int hour=0;hour<Math.Min(24,source.Length);hour++)counts[hour]=Math.Max(0,source[hour]);
        return counts;
    }
    internal static Point[] HourlyPoints(long[] source,Rect plot)
    {
        long[] counts=CompleteHourlyCounts(source);double ceiling=Math.Max(1,counts.Max());var points=new Point[24];
        for(int hour=0;hour<24;hour++)points[hour]=new Point(plot.Left+plot.Width*hour/23.0,plot.Bottom-plot.Height*counts[hour]/ceiling);
        return points;
    }
    private void DrawHourlyCurve(DrawingContext dc)
    {
        Rect panel=new Rect(1035,82,350,350);
        Pen edge=new Pen(new SolidColorBrush(Color.FromArgb(190,255,238,174)),1.1);
        dc.DrawRoundedRectangle(PanelBrush,edge,panel,18,18);
        DrawShadowText(dc,"每小时输入",17,FontWeights.SemiBold,new Point(panel.Left+20,panel.Top+16));
        Rect plot=new Rect(panel.Left+38,panel.Top+65,panel.Width-64,panel.Height-116);
        long[] counts=CompleteHourlyCounts(hourly);long maximum=counts.Max();
        for(int row=0;row<=3;row++)
        {
            double y=plot.Top+plot.Height*row/3.0;
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(80,255,255,255)),.8),new Point(plot.Left,y),new Point(plot.Right,y));
        }
        Point[] points=HourlyPoints(counts,plot);var curve=new StreamGeometry();
        using(var line=curve.Open())
        {
            line.BeginFigure(points[0],false,false);
            for(int hour=1;hour<24;hour++)line.LineTo(points[hour],true,false);
        }
        curve.Freeze();Color curveColor=HeatmapColors.At(Palette,.87);
        // The underlay keeps the zero baseline visible against custom backgrounds.
        dc.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb(180,255,255,255)),4.8),curve);
        var curvePen=new Pen(new SolidColorBrush(curveColor),2.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        dc.DrawGeometry(null,curvePen,curve);
        for(int hour=0;hour<24;hour++)
        {
            dc.DrawEllipse(new SolidColorBrush(curveColor),new Pen(Brushes.White,1),points[hour],counts[hour]>0?3:2,counts[hour]>0?3:2);
            if(hour%3==0 || hour==23)
            {
                var tick=Text(hour.ToString("00"),10,FontWeights.Medium);
                dc.DrawText(tick,new Point(points[hour].X-tick.Width/2,plot.Bottom+12));
            }
        }
        var zero=Text("0",10,FontWeights.Medium);dc.DrawText(zero,new Point(plot.Left-zero.Width-8,plot.Bottom-zero.Height/2));
        if(maximum>0){var peak=Text(maximum.ToString("N0"),10,FontWeights.Medium);dc.DrawText(peak,new Point(plot.Left-peak.Width-8,plot.Top-peak.Height/2));}
        DrawShadowText(dc,"峰值 "+maximum.ToString("N0")+" / 小时 · 无记录为 0",12,FontWeights.Medium,new Point(panel.Left+50,panel.Bottom-24));
    }
    private void DrawShadowText(DrawingContext dc,string text,double size,FontWeight weight,Point point)
    {
        var foreground=Text(text,size,weight);var shadow=Text(text,size,weight,new SolidColorBrush(Color.FromArgb(180,0,0,0)));
        dc.DrawText(shadow,new Point(point.X+1,point.Y+1));dc.DrawText(foreground,point);
    }
}
