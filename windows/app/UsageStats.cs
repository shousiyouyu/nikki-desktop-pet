using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

// Stores aggregate input counts only. No typed text or cursor data is recorded.
internal static class UsageStats
{
    private static readonly object gate = new object();
    private static readonly Dictionary<int, long> keys = new Dictionary<int, long>();
    private static readonly InputRateCounter rate = new InputRateCounter();
    private static readonly long[] hourly = new long[24];
    private static readonly string directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeycatDesktop", "Statistics");
    private static DateTime day = DateTime.Now.Date;
    private static long totalKeys, mouseClicks;
    private static bool dirty;

    static UsageStats()
    {
        // A rolling hour may cross midnight or an application restart.
        string previous=Path.Combine(directory,DateTime.Now.Date.AddDays(-1).ToString("yyyy-MM-dd")+".csv");
        try{if(File.Exists(previous))foreach(string line in File.ReadAllLines(previous,Encoding.UTF8))RestoreMinute(line.Split(','));}catch(IOException){}catch(UnauthorizedAccessException){}
        LoadToday();
    }
    private static void RestoreMinute(string[] fields)
    {
        long minute,count;
        if(fields.Length>=3&&fields[0]=="minute"&&Int64.TryParse(fields[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out minute)&&Int64.TryParse(fields[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out count))rate.Restore(minute,count,DateTime.UtcNow);
    }
    public static long RecentHourKeys {get{lock(gate){EnsureDay();return rate.Count(DateTime.UtcNow);}}}
    public static long RecentMinuteKeys {get{lock(gate){EnsureDay();return rate.CountLastMinute(DateTime.UtcNow);}}}

    public static void Key(int vk)
    {
        lock (gate) { EnsureDay(); long count; keys.TryGetValue(vk, out count); keys[vk] = count + 1; totalKeys++; rate.Add(DateTime.UtcNow); hourly[DateTime.Now.Hour]++; dirty = true; }
    }
    public static void Click()
    {
        lock (gate) { EnsureDay(); mouseClicks++; hourly[DateTime.Now.Hour]++; dirty = true; }
    }
    public static Dictionary<int, long> Snapshot()
    {
        lock (gate) { EnsureDay(); return new Dictionary<int, long>(keys); }
    }
    public static long TotalKeys { get { lock (gate) { EnsureDay(); return totalKeys; } } }
    public static long MouseClicks { get { lock (gate) { EnsureDay(); return mouseClicks; } } }
    public static long[] HourlySnapshot() { lock (gate) { EnsureDay(); return (long[])hourly.Clone(); } }
    public static void Save()
    {
        lock (gate) { EnsureDay(); if (dirty) Write(); }
    }
    public static string TodayReport()
    {
        lock (gate)
        {
            EnsureDay();
            var lines = new List<string> { "日期：" + day.ToString("yyyy-MM-dd"), "总按键次数：" + totalKeys, "鼠标点击次数：" + mouseClicks, "", "各键次数：" };
            foreach (var pair in keys.OrderByDescending(x => x.Value).ThenBy(x => x.Key))
                lines.Add((KeyLabels.Get(pair.Key) ?? ("VK " + pair.Key)) + "：" + pair.Value);
            lines.Add(""); lines.Add("每日 CSV 文件夹：" + directory);
            return string.Join(Environment.NewLine, lines.ToArray());
        }
    }
    public static string Folder { get { return directory; } }
    private static void EnsureDay()
    {
        DateTime today = DateTime.Now.Date;
        if (today == day) return;
        if (dirty) Write();
        day = today; keys.Clear(); Array.Clear(hourly, 0, hourly.Length); totalKeys = mouseClicks = 0; dirty = false; LoadToday();
    }
    private static string FilePath { get { return Path.Combine(directory, day.ToString("yyyy-MM-dd") + ".csv"); } }
    private static void LoadToday()
    {
        try
        {
            string source=File.Exists(FilePath)?FilePath:FilePath+".bak";
            if (!File.Exists(source)) return;
            foreach (string line in File.ReadAllLines(source, Encoding.UTF8).Skip(1))
            {
                string[] p = line.Split(','); RestoreMinute(p); long n; int code;
                if (p.Length < 3 || !long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) continue;
                if (p[0] == "key" && int.TryParse(p[1], out code)) keys[code] = n;
                else if (p[0] == "total") totalKeys = n;
                else if (p[0] == "mouse") mouseClicks = n;
                else if (p[0] == "hour" && int.TryParse(p[1], out code) && code >= 0 && code < hourly.Length) hourly[code] = n;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    private static void Write()
    {
        try
        {
            Directory.CreateDirectory(directory);
            string temp = FilePath + ".tmp";
            var lines = new List<string> { "type,code,count,label" };
            lines.Add("total,," + totalKeys.ToString(CultureInfo.InvariantCulture));
            lines.Add("mouse,," + mouseClicks.ToString(CultureInfo.InvariantCulture));
            for (int hour = 0; hour < hourly.Length; hour++)
                lines.Add("hour," + hour.ToString(CultureInfo.InvariantCulture) + "," + hourly[hour].ToString(CultureInfo.InvariantCulture));
            foreach(var minute in rate.Snapshot(DateTime.UtcNow))lines.Add("minute,"+minute.Key.ToString(CultureInfo.InvariantCulture)+","+minute.Value.ToString(CultureInfo.InvariantCulture));
            foreach (var pair in keys)
            {
                string label = KeyLabels.Get(pair.Key) ?? ("VK " + pair.Key);
                lines.Add("key," + pair.Key.ToString(CultureInfo.InvariantCulture) + "," + pair.Value.ToString(CultureInfo.InvariantCulture) + ",\"" + label.Replace("\"", "\"\"") + "\"");
            }
            File.WriteAllLines(temp, lines.ToArray(), new UTF8Encoding(true));
            if (File.Exists(FilePath)) File.Replace(temp,FilePath,FilePath+".bak");
            else File.Move(temp, FilePath); dirty = false;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
