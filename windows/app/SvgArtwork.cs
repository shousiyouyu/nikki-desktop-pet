using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;

// Small, purpose-built SVG renderer for the supplied layered pet illustrations.
// It supports the SVG features used by these files (groups, transforms, paths,
// circles/ellipses and embedded PNG layers) while keeping each named layer drawable.
internal sealed class SvgArtwork
{
    public readonly DrawingGroup Base;
    public readonly DrawingGroup LeftArm, RightArm, LeftHand, RightHand, LeftEye, RightEye, LeftLid, RightLid, Shoulder, Stars;
    public readonly Point LeftGlint, RightGlint;
    public readonly Rect ViewBox;
    private readonly XmlDocument document;
    private readonly Dictionary<string, Style> styles = new Dictionary<string, Style>();
    private readonly HashSet<string> excluded;

    private sealed class Style
    {
        public Brush Fill;
        public Brush Stroke;
        public double StrokeWidth = 1;
    }

    private SvgArtwork(string resource, string[] omit, string leftArm, string rightArm,
                       string leftEye, string rightEye, string leftLid, string rightLid, string shoulder, string stars)
    {
        XmlDocument xml = new XmlDocument();
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KeycatDesktop.Assets." + resource))
        {
            if (stream == null) throw new InvalidOperationException("Missing SVG pet artwork: " + resource);
            xml.Load(stream);
        }
        document = xml;
        XmlElement root = xml.DocumentElement;
        string[] box = root.GetAttribute("viewBox").Split(new char[] { ' ', '\t', '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries);
        ViewBox = box.Length == 4 ? new Rect(Double.Parse(box[0], CultureInfo.InvariantCulture),
            Double.Parse(box[1], CultureInfo.InvariantCulture), Double.Parse(box[2], CultureInfo.InvariantCulture),
            Double.Parse(box[3], CultureInfo.InvariantCulture)) : new Rect(0, 0, 252.96, 261.6);
        ReadStyles(root);
        excluded = new HashSet<string>(omit ?? new string[0]);
        if (!String.IsNullOrEmpty(leftArm)) excluded.Add(leftArm);
        if (!String.IsNullOrEmpty(rightArm)) excluded.Add(rightArm);
        if (!String.IsNullOrEmpty(leftEye)) excluded.Add(leftEye);
        if (!String.IsNullOrEmpty(rightEye)) excluded.Add(rightEye);
        if (!String.IsNullOrEmpty(leftLid)) excluded.Add(leftLid);
        if (!String.IsNullOrEmpty(rightLid)) excluded.Add(rightLid);
        if (!String.IsNullOrEmpty(stars)) excluded.Add(stars);

        DrawingGroup baseGroup = new DrawingGroup();
        foreach (XmlNode child in root.ChildNodes)
            if (child is XmlElement) AddNode(baseGroup, (XmlElement)child, false);
        baseGroup.Freeze();
        Base = baseGroup;
        LeftArm = FindDrawing(xml, leftArm);
        RightArm = FindDrawing(xml, rightArm);
        LeftHand = FindDrawing(xml, String.IsNullOrEmpty(leftArm) ? null : leftArm + "_图像");
        RightHand = FindDrawing(xml, String.IsNullOrEmpty(rightArm) ? null : rightArm + "_图像");
        LeftEye = FindDrawing(xml, leftEye, true);
        RightEye = FindDrawing(xml, rightEye, true);
        LeftGlint = FindGlint(xml, leftEye);
        RightGlint = FindGlint(xml, rightEye);
        LeftLid = FindDrawing(xml, leftLid);
        RightLid = FindDrawing(xml, rightLid);
        Shoulder = FindDrawing(xml, shoulder);
        Stars = FindDrawing(xml, stars);
    }

    public static SvgArtwork Load(string resource, string[] omit, string leftArm, string rightArm,
                                  string leftEye, string rightEye, string leftLid, string rightLid, string shoulder, string stars)
    {
        return new SvgArtwork(resource, omit, leftArm, rightArm, leftEye, rightEye, leftLid, rightLid, shoulder, stars);
    }

    public DrawingGroup Layer(string id)
    {
        return FindDrawing(document, id);
    }

    private void ReadStyles(XmlElement root)
    {
        XmlNode styleNode = root.SelectSingleNode("//*[local-name()='style']");
        if (styleNode == null) return;
        MatchCollection rules = Regex.Matches(styleNode.InnerText, "\\.([A-Za-z0-9_-]+)\\s*\\{([^}]*)\\}");
        foreach (Match rule in rules)
        {
            Style value = new Style();
            MatchCollection declarations = Regex.Matches(rule.Groups[2].Value, "([A-Za-z-]+)\\s*:\\s*([^;]+)");
            foreach (Match declaration in declarations)
            {
                string name = declaration.Groups[1].Value.Trim();
                string text = declaration.Groups[2].Value.Trim();
                if (name == "fill") value.Fill = BrushOf(text);
                else if (name == "stroke") value.Stroke = BrushOf(text);
                else if (name == "stroke-width") Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value.StrokeWidth);
            }
            styles[rule.Groups[1].Value] = value;
        }
    }

    private DrawingGroup FindDrawing(XmlDocument xml, string id, bool omitSpecular = false)
    {
        if (String.IsNullOrEmpty(id)) return null;
        XmlNode node = xml.SelectSingleNode("//*[@id='" + id.Replace("'", "&apos;") + "']");
        if (!(node is XmlElement)) return null;
        DrawingGroup group = new DrawingGroup();
        AddNode(group, (XmlElement)node, true, omitSpecular);
        group.Freeze();
        return group;
    }

    private Point FindGlint(XmlDocument xml, string eyeId)
    {
        if (String.IsNullOrEmpty(eyeId)) return new Point();
        XmlNode eye = xml.SelectSingleNode("//*[@id='" + eyeId.Replace("'", "&apos;") + "']");
        if (eye == null) return new Point();
        foreach (XmlNode node in eye.SelectNodes(".//*[local-name()='circle']"))
        {
            XmlElement circle = node as XmlElement;
            if (circle != null && Math.Abs(Number(circle, "r") - 3.73) < .02)
                return new Point(Number(circle, "cx"), Number(circle, "cy"));
        }
        return new Point();
    }

    private void AddNode(DrawingGroup parent, XmlElement element, bool ignoreFilter, bool omitSpecular = false)
    {
        string id = element.GetAttribute("id");
        if (!ignoreFilter && excluded.Contains(id)) return;
        string tag = element.LocalName;
        if (omitSpecular && tag == "circle" && element.GetAttribute("class") == "cls-18" && Math.Abs(Number(element, "r") - 3.73) < .02) return;
        if (tag == "defs" || tag == "style" || tag == "title" || tag == "desc") return;
        DrawingGroup group = new DrawingGroup();
        Style inherited = StyleFor(element);
        if (tag == "g" || tag == "svg")
        {
            foreach (XmlNode child in element.ChildNodes)
                if (child is XmlElement) AddNode(group, (XmlElement)child, ignoreFilter, omitSpecular);
        }
        else if (tag == "path")
        {
            string data = element.GetAttribute("d");
            if (data.Length > 0)
            {
                try
                {
                    Geometry geometry = Geometry.Parse(data);
                    string rule = element.GetAttribute("fill-rule");
                    if (geometry is PathGeometry && rule == "evenodd") ((PathGeometry)geometry).FillRule = FillRule.EvenOdd;
                    group.Children.Add(new GeometryDrawing(inherited.Fill, MakePen(inherited), geometry));
                }
                catch { }
            }
        }
        else if (tag == "circle" || tag == "ellipse")
        {
            double cx = Number(element, "cx"), cy = Number(element, "cy");
            double rx = Number(element, tag == "circle" ? "r" : "rx");
            double ry = tag == "circle" ? rx : Number(element, "ry");
            group.Children.Add(new GeometryDrawing(inherited.Fill, MakePen(inherited), new EllipseGeometry(new Point(cx, cy), rx, ry)));
        }
        else if (tag == "rect")
        {
            double x = Number(element, "x"), y = Number(element, "y"), w = Number(element, "width"), h = Number(element, "height");
            group.Children.Add(new GeometryDrawing(inherited.Fill, MakePen(inherited), new RectangleGeometry(new Rect(x, y, w, h))));
        }
        else if (tag == "image")
        {
            ImageDrawing image = DecodeImage(element);
            if (image != null) group.Children.Add(image);
        }
        else if (tag == "line")
        {
            StreamGeometry line = new StreamGeometry();
            using (StreamGeometryContext c = line.Open())
            { c.BeginFigure(new Point(Number(element, "x1"), Number(element, "y1")), false, false); c.LineTo(new Point(Number(element, "x2"), Number(element, "y2")), true, false); }
            group.Children.Add(new GeometryDrawing(null, MakePen(inherited), line));
        }
        if (group.Children.Count == 0) return;
        Transform transform = ParseTransform(element.GetAttribute("transform"));
        if (transform != null) group.Transform = transform;
        string opacity = element.GetAttribute("opacity");
        double alpha;
        if (Double.TryParse(opacity, NumberStyles.Float, CultureInfo.InvariantCulture, out alpha)) group.Opacity = alpha;
        parent.Children.Add(group);
    }

    private Style StyleFor(XmlElement element)
    {
        Style value = new Style();
        string classNames = element.GetAttribute("class");
        foreach (string name in classNames.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            Style fromClass;
            if (styles.TryGetValue(name, out fromClass))
            {
                if (fromClass.Fill != null) value.Fill = fromClass.Fill;
                if (fromClass.Stroke != null) value.Stroke = fromClass.Stroke;
                if (fromClass.StrokeWidth != 1) value.StrokeWidth = fromClass.StrokeWidth;
            }
        }
        string inline = element.GetAttribute("style");
        foreach (Match declaration in Regex.Matches(inline, "([A-Za-z-]+)\\s*:\\s*([^;]+)"))
        {
            string name = declaration.Groups[1].Value.Trim(), text = declaration.Groups[2].Value.Trim();
            if (name == "fill") value.Fill = BrushOf(text);
            else if (name == "stroke") value.Stroke = BrushOf(text);
            else if (name == "stroke-width") Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value.StrokeWidth);
        }
        if (element.HasAttribute("fill")) value.Fill = BrushOf(element.GetAttribute("fill"));
        if (element.HasAttribute("stroke")) value.Stroke = BrushOf(element.GetAttribute("stroke"));
        if (element.HasAttribute("stroke-width")) Double.TryParse(element.GetAttribute("stroke-width"), NumberStyles.Float, CultureInfo.InvariantCulture, out value.StrokeWidth);
        return value;
    }

    private static Brush BrushOf(string text)
    {
        if (String.IsNullOrEmpty(text) || text == "none") return null;
        try { SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(text)); brush.Freeze(); return brush; }
        catch { return null; }
    }

    private static Pen MakePen(Style style)
    {
        if (style.Stroke == null) return null;
        Pen pen = new Pen(style.Stroke, style.StrokeWidth);
        pen.LineJoin = PenLineJoin.Round;
        pen.StartLineCap = PenLineCap.Round;
        pen.EndLineCap = PenLineCap.Round;
        pen.Freeze();
        return pen;
    }

    private static double Number(XmlElement element, string name)
    {
        double value;
        return Double.TryParse(element.GetAttribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : 0;
    }

    private static ImageDrawing DecodeImage(XmlElement element)
    {
        string data = element.GetAttribute("href", "http://www.w3.org/1999/xlink");
        if (data.Length == 0) data = element.GetAttribute("href");
        int comma = data.IndexOf(',');
        if (comma < 0 || !data.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            byte[] bytes = Convert.FromBase64String(data.Substring(comma + 1));
            BitmapImage bitmap = new BitmapImage();
            using (MemoryStream stream = new MemoryStream(bytes))
            { bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); }
            bitmap.Freeze();
            ImageDrawing drawing = new ImageDrawing(bitmap, new Rect(Number(element, "x"), Number(element, "y"), Number(element, "width"), Number(element, "height")));
            return drawing;
        }
        catch { return null; }
    }

    private static Transform ParseTransform(string value)
    {
        if (String.IsNullOrWhiteSpace(value)) return null;
        double tx = 0, ty = 0, sx = 1, sy = 1;
        MatchCollection matches = Regex.Matches(value, "([A-Za-z]+)\\s*\\(([^)]*)\\)");
        foreach (Match match in matches)
        {
            string[] args = match.Groups[2].Value.Split(new char[] { ' ', '\t', '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries);
            double a = args.Length > 0 ? Double.Parse(args[0], CultureInfo.InvariantCulture) : 0;
            double b = args.Length > 1 ? Double.Parse(args[1], CultureInfo.InvariantCulture) : a;
            if (match.Groups[1].Value == "translate") { tx = a; ty = args.Length > 1 ? b : 0; }
            else if (match.Groups[1].Value == "scale") { sx = a; sy = args.Length > 1 ? b : a; }
        }
        return new MatrixTransform(new Matrix(sx, 0, 0, sy, tx, ty));
    }

    public static void Draw(DrawingContext dc, Drawing drawing, Rect destination, Rect viewBox)
    {
        if (drawing == null) return;
        MatrixTransform fit = new MatrixTransform(new Matrix(destination.Width / viewBox.Width, 0, 0,
            destination.Height / viewBox.Height, destination.X - viewBox.X * destination.Width / viewBox.Width,
            destination.Y - viewBox.Y * destination.Height / viewBox.Height));
        dc.PushTransform(fit);
        dc.DrawDrawing(drawing);
        dc.Pop();
    }
}
