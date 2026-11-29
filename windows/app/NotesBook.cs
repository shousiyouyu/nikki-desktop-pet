using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class PetTodo
{
    public string Id, Text, DueUtc;
    public bool Completed, Acknowledged;
    [ScriptIgnore]
    public DateTimeOffset Due { get { return DateTimeOffset.Parse(DueUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind); } }
}
internal sealed class NotesData
{
    public int Version = 1;
    public string Memo = "";
    public List<PetTodo> Todos = new List<PetTodo>();
}

// Separate from animation and model requests. Personal notes never enter chat context.
internal sealed class NotesBook
{
    readonly string path;
    bool writable = true, recovered;
    const int MaxBytes = 8 * 1024 * 1024;
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("DesktopNuanMiao.Notes.v1");
    public NotesData Data { get; private set; }
    public string Notice { get; private set; }
    public event Action Changed;
    public NotesBook() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeycatDesktop", "Notes", "便利贴.dat")) { }
    public NotesBook(string file) { path = file; Data = Load(); }
    static JavaScriptSerializer Serializer() { return new JavaScriptSerializer { MaxJsonLength = MaxBytes, RecursionLimit = 16 }; }
    NotesData Read(string file)
    {
        if (new FileInfo(file).Length > MaxBytes) throw new IOException("便利贴文件过大");
        byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(file), Entropy, DataProtectionScope.CurrentUser);
        var data = Serializer().Deserialize<NotesData>(new UTF8Encoding(false, true).GetString(plain));
        Validate(data); return data;
    }
    static void Validate(NotesData data)
    {
        DateTimeOffset due;
        if (data == null || data.Version != 1 || data.Memo == null || data.Todos == null || data.Todos.Any(t => t == null || String.IsNullOrEmpty(t.Id) || String.IsNullOrWhiteSpace(t.Text) || !DateTimeOffset.TryParse(t.DueUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out due)) || data.Todos.Select(t => t.Id).Distinct().Count() != data.Todos.Count)
            throw new IOException("便利贴格式无效");
    }
    NotesData Load()
    {
        if (!File.Exists(path) && !File.Exists(path + ".bak")) return new NotesData();
        try { return Read(path); } catch (Exception) { }
        try { var data = Read(path + ".bak"); recovered = true; Notice = "已从备份恢复便利贴"; return data; } catch (Exception) { }
        writable = false; Notice = "无法读取便利贴，原文件已保留；请先备份并检查记录文件";
        return new NotesData();
    }
    public void Change(Action<NotesData> edit)
    {
        if (!writable) throw new IOException(Notice);
        // Publish only after durable storage succeeds, including reminder acknowledgements.
        var next = Serializer().Deserialize<NotesData>(Serializer().Serialize(Data));
        edit(next); Validate(next);
        byte[] plain = Encoding.UTF8.GetBytes(Serializer().Serialize(next));
        if (plain.Length > MaxBytes - 1024) throw new IOException("便利贴内容过多，请减少部分文字后重试");
        byte[] bytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
            if (File.Exists(path)) File.Replace(temporary, path, recovered ? path + ".unreadable-" + Guid.NewGuid().ToString("N") : path + ".bak");
            else File.Move(temporary, path);
            recovered = false; Data = next; Notice = null;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        if (Changed != null) Changed();
    }
    public PetTodo NextDue(DateTimeOffset now)
    {
        return Data.Todos.Where(t => !t.Completed && !t.Acknowledged && t.Due <= now).OrderBy(t => t.Due).ThenBy(t => t.Id).FirstOrDefault();
    }
    public PetTodo Find(string id) { return Data.Todos.FirstOrDefault(t => t.Id == id); }
    public void Acknowledge(string id, bool complete)
    {
        Change(d => { var t = d.Todos.FirstOrDefault(x => x.Id == id); if (t != null) { t.Acknowledged = true; if (complete) t.Completed = true; } });
    }
    public static bool TryDue(DateTime? date, string clock, DateTimeOffset now, out DateTimeOffset due, out string error)
    {
        due = now; error = null; DateTime time;
        if (!date.HasValue || !DateTime.TryParseExact(clock.Trim(), new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out time)) { error = "请选择日期，并填写时间，例如 18:30"; return false; }
        DateTime local = DateTime.SpecifyKind(date.Value.Date.Add(time.TimeOfDay), DateTimeKind.Unspecified);
        if (TimeZoneInfo.Local.IsInvalidTime(local)) { error = "这个时间处于夏令时跳时区间，请换一个时间"; return false; }
        due = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
        if (due <= now) { error = "请选择未来的提醒时间"; return false; }
        return true;
    }
    public static string ReminderText(PetTodo todo, DateTimeOffset now)
    {
        DateTime local = todo.Due.LocalDateTime;
        string time = local.ToString(local.Date == now.LocalDateTime.Date ? "HH:mm" : "M月d日 HH:mm", CultureInfo.InvariantCulture);
        return time + "了，该完成" + todo.Text + "啦";
    }
}
