using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class PortableUninstaller
{
    private const string AppFile = "键盘小黑猫.exe";
    private const string AppKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KeycatDesktop.B48D8B";
    private const uint WmClose = 0x10;
    private const uint MoveFileDelayUntilReboot = 0x4;

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, IntPtr data);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int capacity);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool MoveFileEx(string existing, string replacement, uint flags);
    private delegate bool EnumWindow(IntPtr hwnd, IntPtr data);

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        string folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string registeredFolder;
        using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AppKey))
            registeredFolder = key == null ? null : key.GetValue("InstallLocation") as string;
        if (!String.IsNullOrWhiteSpace(registeredFolder) && !SamePath(folder, registeredFolder))
        {
            MessageBox.Show("这个卸载入口属于旧安装位置。当前安装位置是：\r\n" + registeredFolder + "\r\n\r\n请从当前安装位置或 Windows 应用列表卸载。",
                "桌面暖喵", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        DialogResult answer = MessageBox.Show("要卸载桌面暖喵吗？每日统计和外观设置将保留。", "卸载桌面暖喵",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
        try
        {
            StopInstalledApp(Path.Combine(folder, AppFile));
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            DeleteOwnedShortcut(Path.Combine(programs, "桌面暖喵.lnk"), Path.Combine(folder, AppFile));
            DeleteOwnedShortcut(Path.Combine(programs, "键盘小黑猫.lnk"), Path.Combine(folder, AppFile));
            DeleteOwnedShortcut(Path.Combine(desktop, "桌面暖喵.lnk"), Path.Combine(folder, AppFile));
            DeleteOwnedShortcut(Path.Combine(desktop, "键盘小黑猫.lnk"), Path.Combine(folder, AppFile));
            File.Delete(Path.Combine(folder, AppFile));
            File.Delete(Path.Combine(folder, "卸载键盘小黑猫.exe"));
            foreach(string name in new[]{"CutePanda.ttf","SourceHanSansCN-Medium.otf"})File.Delete(Path.Combine(folder,"Fonts",name));
            string font = Path.Combine(folder, "Fonts", "GongFanLeTao.ttf");
            if (File.Exists(font)) File.Delete(font);
            string fontDirectory = Path.GetDirectoryName(font);
            if (Directory.Exists(fontDirectory) && Directory.GetFileSystemEntries(fontDirectory).Length == 0)
                Directory.Delete(fontDirectory);
            bool stillOwnsRegistration = false;
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AppKey))
                stillOwnsRegistration = key != null && SamePath(key.GetValue("InstallLocation") as string, folder);
            if (stillOwnsRegistration) Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(AppKey, false);
            if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            MoveFileEx(Assembly.GetExecutingAssembly().Location, null, MoveFileDelayUntilReboot);
            MessageBox.Show("桌面暖喵已卸载。每日统计与外观设置仍保存在本机。", "卸载完成",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("卸载失败：" + ex.Message, "桌面暖喵", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static bool SamePath(string first, string second)
    {
        if (String.IsNullOrEmpty(first) || String.IsNullOrEmpty(second)) return false;
        return String.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
    }

    private static void DeleteOwnedShortcut(string path, string target)
    {
        if (!File.Exists(path)) return;
        Type shellType = Type.GetTypeFromProgID("WScript.Shell", true);
        object shell = Activator.CreateInstance(shellType);
        object shortcut = null;
        try
        {
            shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
            string linkTarget = (string)shortcut.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null);
            if (SamePath(linkTarget, target)) File.Delete(path);
        }
        finally
        {
            if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
            if (shell != null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
        }
    }

    private static void StopInstalledApp(string appPath)
    {
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(appPath)))
        using (process)
        {
            try { if (process.HasExited || !SamePath(process.MainModule.FileName, appPath)) continue; }
            catch { continue; }
            IntPtr window = IntPtr.Zero;
            EnumWindows(delegate(IntPtr handle, IntPtr data)
            {
                uint pid;
                GetWindowThreadProcessId(handle, out pid);
                if (pid != (uint)process.Id) return true;
                StringBuilder title = new StringBuilder(128);
                GetWindowText(handle, title, title.Capacity);
                if (title.ToString() != "桌面暖喵" && title.ToString() != "键盘小黑猫") return true;
                window = handle;
                return false;
            }, IntPtr.Zero);
            if (window == IntPtr.Zero || !PostMessage(window, WmClose, IntPtr.Zero, IntPtr.Zero))
                throw new IOException("请先退出桌面暖喵，再重试卸载。");
            if (!process.WaitForExit(8000)) throw new IOException("桌面暖喵尚未退出，请关闭后重试。");
        }
    }
}
