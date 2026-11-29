using System;
using System.Globalization;
using System.IO;
using System.Xml.Linq;

internal sealed class Preferences
{
    public const int MinPercent = 1, MaxPercent = 200;
    public int FastTypingThreshold = 60;
    public bool FastTypingEnabled = true;
    public double HeatmapOpacity = .78;
    public string HeatmapBackgroundColor = "#FFD6E6", HeatmapTextColor = "#FFFFFF";
    public double X = double.NaN, Y = double.NaN, Scale = 1.0;
    public bool Labels = true, ClickThrough = false, OnTop = true;
    public HeatmapPalette Heatmap = HeatmapPalette.MintCoral;
    public string ChatProvider="OpenAI", ChatEndpoint="https://api.openai.com/v1/responses", ChatProtocol="Responses";
    public bool ChatKnowledgeEnabled=true;
    public string ChatModel = "gpt-6.2-astra";
    public CatStyle Cat = CatStyle.Nuannuan;
    public KeyboardStyle Keyboard = KeyboardStyle.NikkiFlat;
    public MouseStyle Mouse = MouseStyle.NikkiFlat;
    private static string FileName
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                  "KeycatDesktop", "preferences.xml"); }
    }
    public static Preferences Load()
    {
        Preferences p = new Preferences();
        try
        {
            if (File.Exists(FileName))
            {
                XElement root = XElement.Load(FileName);
                p.X = (double?)root.Attribute("x") ?? double.NaN;
                p.Y = (double?)root.Attribute("y") ?? double.NaN;
                double scale;
                if (double.TryParse((string)root.Attribute("scale"), NumberStyles.Float,
                                    CultureInfo.InvariantCulture, out scale) && Finite(scale))
                    p.Scale = Math.Max(MinPercent / 100.0, Math.Min(MaxPercent / 100.0, scale));
                int threshold;
                if(Int32.TryParse((string)root.Attribute("fastTypingThreshold"),out threshold))
                {
                    if ((string)root.Attribute("fastTypingUnit") != "minute")
                        threshold = threshold == 4000 ? 60 : (int)Math.Round(threshold / 60.0);
                    p.FastTypingThreshold = Math.Max(1, Math.Min(10000, threshold));
                }
                p.FastTypingEnabled=(bool?)root.Attribute("fastTypingEnabled")??true;
                p.Labels = (bool?)root.Attribute("labels") ?? true;
                p.ClickThrough = (bool?)root.Attribute("clickThrough") ?? false;
                p.OnTop = (bool?)root.Attribute("onTop") ?? true;
                p.Cat = ReadStyle(root, "catStyle", p.Cat);
                p.Keyboard = ReadStyle(root, "keyboard", p.Keyboard);
                p.Mouse = ReadStyle(root, "mouse", p.Mouse);
                if (p.Cat != CatStyle.Nuannuan && p.Cat != CatStyle.Daming && p.Cat != CatStyle.NuannuanSolo) p.Cat = CatStyle.Nuannuan;
                // Before this revision the keyboard selector was absent and its
                // saved enum did not select artwork. Introduce the new default once.
                if (((int?)root.Attribute("keyboardAppearanceVersion") ?? 0) < 2 ||
                    (p.Keyboard != KeyboardStyle.Round && p.Keyboard != KeyboardStyle.NikkiFlat)) p.Keyboard = KeyboardStyle.NikkiFlat;
                if (((int?)root.Attribute("mouseAppearanceVersion") ?? 0) < 1 ||
                    (p.Mouse != MouseStyle.Classic && p.Mouse != MouseStyle.NikkiFlat)) p.Mouse = MouseStyle.NikkiFlat;
                double opacity;
                if(double.TryParse((string)root.Attribute("heatmapOpacity"), NumberStyles.Float, CultureInfo.InvariantCulture,out opacity) && Finite(opacity)) p.HeatmapOpacity=Math.Max(0,Math.Min(1,opacity));
                p.HeatmapBackgroundColor=ReadColor((string)root.Attribute("heatmapBackgroundColor"),p.HeatmapBackgroundColor);
                p.HeatmapTextColor=ReadColor((string)root.Attribute("heatmapTextColor"),p.HeatmapTextColor);
                p.Heatmap = ReadStyle(root, "heatmap", p.Heatmap);
                p.ChatModel = (string)root.Attribute("chatModel") ?? p.ChatModel;
                p.ChatProvider=(string)root.Attribute("chatProvider")??p.ChatProvider;
                p.ChatEndpoint=(string)root.Attribute("chatEndpoint")??p.ChatEndpoint;
                p.ChatProtocol=(string)root.Attribute("chatProtocol")??p.ChatProtocol;
                p.ChatKnowledgeEnabled=(bool?)root.Attribute("chatKnowledgeEnabled")??true;
            }
        }
        catch (Exception) { return new Preferences(); }
        return p;
    }
    internal static string ReadColor(string value,string fallback)
    {
        uint rgb;
        return value!=null && value.Length==7 && value[0]=='#' && UInt32.TryParse(value.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out rgb)
            ? "#"+rgb.ToString("X6",CultureInfo.InvariantCulture) : fallback;
    }
    public static bool Finite(double number) { return !double.IsInfinity(number) && !double.IsNaN(number); }
    private static T ReadStyle<T>(XElement settings, string attribute, T fallback) where T : struct
    {
        T value;
        return Enum.TryParse((string)settings.Attribute(attribute), out value) && Enum.IsDefined(typeof(T), value)
            ? value : fallback;
    }
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            var settings = new XElement("cat", new XAttribute("x", X), new XAttribute("y", Y),
                new XAttribute("fastTypingThreshold",FastTypingThreshold),new XAttribute("fastTypingUnit","minute"),new XAttribute("fastTypingEnabled",FastTypingEnabled),
                new XAttribute("scale", Scale), new XAttribute("labels", Labels),
                new XAttribute("clickThrough", ClickThrough), new XAttribute("onTop", OnTop),
                new XAttribute("heatmapBackgroundColor",ReadColor(HeatmapBackgroundColor,"#FFD6E6")),
                new XAttribute("heatmapTextColor",ReadColor(HeatmapTextColor,"#FFFFFF")),
                new XAttribute("heatmapOpacity", HeatmapOpacity), new XAttribute("catStyle", Cat),
                new XAttribute("keyboard", Keyboard), new XAttribute("keyboardAppearanceVersion", 2), new XAttribute("mouse", Mouse), new XAttribute("mouseAppearanceVersion", 1), new XAttribute("heatmap", Heatmap),
                new XAttribute("chatProvider",ChatProvider),new XAttribute("chatEndpoint",ChatEndpoint),new XAttribute("chatProtocol",ChatProtocol),
                new XAttribute("chatKnowledgeEnabled",ChatKnowledgeEnabled),
                new XAttribute("chatModel", String.IsNullOrWhiteSpace(ChatModel) ? "gpt-6.2-astra" : ChatModel.Trim()));
            string tmp = FileName + ".tmp";
            settings.Save(tmp);
            if (File.Exists(FileName)) File.Replace(tmp, FileName, null);
            else File.Move(tmp, FileName);
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }
}
