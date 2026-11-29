using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class PortableSetup
{
    private const string AppTitle = "桌面暖喵";
    private const string AppFile = "键盘小黑猫.exe";
    private const string OldUninstaller = "卸载键盘小黑猫.exe";
    private const string Uninstaller = "卸载桌面暖喵.exe";
    private const string AppKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KeycatDesktop.B48D8B";
    private const uint WmClose = 0x10;
    private const string AppResource = "DeskWarmInstaller.app.exe";
    private const string FontResource = "DeskWarmInstaller.gongfan.ttf";
    private const string UninstallerResource = "DeskWarmInstaller.uninstaller.exe";

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, IntPtr data);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int capacity);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    private delegate bool EnumWindow(IntPtr hwnd, IntPtr data);

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1 && args[0]=="--update-local") {
            string log=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"local-update-result.txt");
            try { using(var form=new SetupForm()) form.UpdateLocal();File.WriteAllText(log,"SUCCESS"); }
            catch(Exception error){File.WriteAllText(log,error.ToString());Environment.ExitCode=1;} return; }
        Application.Run(new SetupForm());
    }

    private sealed class SetupForm : Form
    {
        private readonly CheckBox desktopShortcut;
        private readonly Label status;
        private readonly ProgressBar progress;
        private readonly Button install;
        private readonly TextBox pathValue;
        private string folder;

        public SetupForm()
        {
            string registered = ReadInstallLocation();
            folder = !String.IsNullOrWhiteSpace(registered) && File.Exists(Path.Combine(registered, AppFile))
                ? registered : GetDefaultFolder();
            Text = "安装桌面暖喵";
            ClientSize = new Size(500, 292);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(255, 249, 246);
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

            var heading = new Label { Text = "安装桌面暖喵", Font = new Font("Microsoft YaHei UI", 21, FontStyle.Bold),
                ForeColor = Color.FromArgb(185, 76, 119), AutoSize = true, Location = new Point(30, 28) };
            var intro = new Label { Text = "暖暖和大喵会陪你敲键盘、移动鼠标。", Font = new Font("Microsoft YaHei UI", 10),
                ForeColor = Color.FromArgb(91, 76, 78), AutoSize = true, Location = new Point(33, 82) };
            var pathLabel = new Label { Text = "安装位置", Font = new Font("Microsoft YaHei UI", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(89, 78, 78), AutoSize = true, Location = new Point(33, 132) };
            pathValue = new TextBox { Text = folder, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Microsoft YaHei UI", 9), Location = new Point(34, 155), Size = new Size(335, 28),
                BackColor = Color.White };
            var browse = new Button { Text = "浏览…", Font = new Font("Microsoft YaHei UI", 9),
                Location = new Point(378, 153), Size = new Size(88, 31), BackColor = Color.White };
            browse.Click += delegate
            {
                using (FolderBrowserDialog picker = new FolderBrowserDialog())
                {
                    picker.Description = "选择桌面暖喵的安装文件夹";
                    picker.ShowNewFolderButton = true;
                    if (Directory.Exists(pathValue.Text)) picker.SelectedPath = pathValue.Text;
                    if (picker.ShowDialog(this) == DialogResult.OK) pathValue.Text = picker.SelectedPath;
                }
            };
            desktopShortcut = new CheckBox { Text = "在桌面创建快捷方式", Checked = ReadDesktopShortcut(), AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 9), Location = new Point(34, 199) };
            status = new Label { Text = "每日统计和外观设置会保留。", Font = new Font("Microsoft YaHei UI", 8),
                ForeColor = Color.FromArgb(120, 105, 106), AutoSize = true, Location = new Point(34, 248) };
            progress = new ProgressBar { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 0,
                Location = new Point(34, 232), Size = new Size(292, 6) };
            install = new Button { Text = "立即安装", Font = new Font("Microsoft YaHei UI", 10, FontStyle.Bold),
                BackColor = Color.FromArgb(224, 117, 157), ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Location = new Point(354, 222), Size = new Size(112, 38), UseVisualStyleBackColor = false };
            install.FlatAppearance.BorderSize = 0;
            install.Click += InstallClick;
            Controls.AddRange(new Control[] { heading, intro, pathLabel, pathValue, browse, desktopShortcut, progress, status, install });
        }

        private void InstallClick(object sender, EventArgs args)
        {
            install.Enabled = false;
            progress.MarqueeAnimationSpeed = 24;
            status.Text = "正在安装……";
            try
            {
                InstallNow();
                progress.MarqueeAnimationSpeed = 0;
                status.Text = "安装完成。";
                Process.Start(Path.Combine(folder, AppFile));
                MessageBox.Show(this, "桌面暖喵已安装并启动。", "安装完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                progress.MarqueeAnimationSpeed = 0;
                status.Text = "安装未完成。关闭桌宠后可以重试。";
                install.Enabled = true;
                MessageBox.Show(this, "安装失败：" + ex.Message, "桌面暖喵安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void UpdateLocal() { InstallNow(); }
        private void InstallNow()
        {
            folder=Path.GetFullPath(pathValue.Text.Trim());
            string original=ReadInstallLocation();
            using(var transaction=new InstallRollback(folder,original,AppKey))
            { InstallCore(); transaction.Commit(); }
        }
        private void InstallCore()
        {
            if (String.IsNullOrWhiteSpace(pathValue.Text)) throw new InvalidOperationException("请选择安装位置。");
            folder = Path.GetFullPath(pathValue.Text.Trim());
            string oldFolder = ReadInstallLocation();
            if (String.IsNullOrWhiteSpace(oldFolder))
            {
                string legacy = GetDefaultFolder();
                if (File.Exists(Path.Combine(legacy, AppFile)) && File.Exists(Path.Combine(legacy, OldUninstaller))) oldFolder = legacy;
            }
            string oldAppPath = String.IsNullOrWhiteSpace(oldFolder) ? null : Path.Combine(oldFolder, AppFile);
            string appPath = Path.Combine(folder, AppFile);
            if (!String.IsNullOrWhiteSpace(oldFolder) && File.Exists(oldAppPath))
            {
                StopInstalledApp(oldAppPath);
            }
            else if (File.Exists(appPath))
                throw new IOException("所选文件夹中已存在同名程序，但它不是已登记的桌面暖喵安装。请换一个文件夹。");
            if (File.Exists(appPath) && (String.IsNullOrWhiteSpace(oldFolder) || !SamePath(oldFolder, folder)))
                throw new IOException("所选文件夹中已存在程序文件。为避免覆盖其他文件，请换一个文件夹。");
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(Path.Combine(folder, "Fonts"));
            string stagedApp = appPath + ".new";
            CopyResource(AppResource, stagedApp);
            if (!String.IsNullOrWhiteSpace(oldFolder) && File.Exists(oldAppPath)) EnsureNotDowngrade(oldAppPath, stagedApp);
            if (File.Exists(appPath)) File.Replace(stagedApp, appPath, null);
            else File.Move(stagedApp, appPath);
            CopyResource(FontResource, Path.Combine(folder, "Fonts", "GongFanLeTao.ttf"));
            CopyResource("DeskWarmInstaller.panda",Path.Combine(folder,"Fonts","CutePanda.ttf"));
            CopyResource("DeskWarmInstaller.sourcehan",Path.Combine(folder,"Fonts","SourceHanSansCN-Medium.otf"));
            CopyResource(UninstallerResource, Path.Combine(folder, Uninstaller));
            string oldUninstaller = Path.Combine(folder, OldUninstaller);
            if (File.Exists(oldUninstaller)) File.Delete(oldUninstaller);

            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!String.IsNullOrWhiteSpace(oldFolder))
            {
                string oldTarget = Path.Combine(oldFolder, AppFile);
                DeleteOwnedShortcut(Path.Combine(programs, "桌面暖喵.lnk"), oldTarget);
                DeleteOwnedShortcut(Path.Combine(desktop, "桌面暖喵.lnk"), oldTarget);
                DeleteOwnedShortcut(Path.Combine(programs, "键盘小黑猫.lnk"), oldTarget);
                DeleteOwnedShortcut(Path.Combine(desktop, "键盘小黑猫.lnk"), oldTarget);
            }
            DeleteOwnedShortcut(Path.Combine(programs, "键盘小黑猫.lnk"), appPath);
            DeleteOwnedShortcut(Path.Combine(desktop, "键盘小黑猫.lnk"), appPath);
            EnsureShortcutAvailable(Path.Combine(programs, AppTitle + ".lnk"), appPath);
            SaveShortcut(Path.Combine(programs, AppTitle + ".lnk"), appPath);
            DeleteOwnedShortcut(Path.Combine(desktop, AppTitle + ".lnk"), appPath);
            if (desktopShortcut.Checked)
            {
                EnsureShortcutAvailable(Path.Combine(desktop, AppTitle + ".lnk"), appPath);
                SaveShortcut(Path.Combine(desktop, AppTitle + ".lnk"), appPath);
            }

            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(AppKey))
            {
                key.SetValue("DisplayName", AppTitle, Microsoft.Win32.RegistryValueKind.String);
                key.SetValue("DisplayVersion", FileVersionInfo.GetVersionInfo(appPath).FileVersion, Microsoft.Win32.RegistryValueKind.String);
                key.SetValue("InstallLocation", folder, Microsoft.Win32.RegistryValueKind.String);
                key.SetValue("DisplayIcon", appPath + ",0", Microsoft.Win32.RegistryValueKind.String);
                key.SetValue("UninstallString", "\"" + Path.Combine(folder, Uninstaller) + "\"", Microsoft.Win32.RegistryValueKind.String);
                key.SetValue("QuietUninstallString", "\"" + Path.Combine(folder, Uninstaller) + "\" /S", Microsoft.Win32.RegistryValueKind.String);
                key.SetValue("NoModify", 1, Microsoft.Win32.RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, Microsoft.Win32.RegistryValueKind.DWord);
                key.SetValue("DesktopShortcut", desktopShortcut.Checked ? 1 : 0, Microsoft.Win32.RegistryValueKind.DWord);
            }
            if (!String.IsNullOrWhiteSpace(oldFolder) && !SamePath(oldFolder, folder)) RemoveOwnedInstall(oldFolder);
        }

        private static string GetDefaultFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "KeycatDesktop");
        }

        private static string ReadInstallLocation()
        {
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AppKey))
                return key == null ? null : key.GetValue("InstallLocation") as string;
        }

        private static bool ReadDesktopShortcut()
        {
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AppKey))
            {
                if (key == null) return true;
                object value = key.GetValue("DesktopShortcut");
                return value == null || Convert.ToInt32(value) != 0;
            }
        }

        private static void EnsureNotDowngrade(string installedApp, string incomingApp)
        {
            Version installed, incoming;
            string oldVersion = FileVersionInfo.GetVersionInfo(installedApp).FileVersion;
            string newVersion = FileVersionInfo.GetVersionInfo(incomingApp).FileVersion;
            if (Version.TryParse(oldVersion, out installed) && Version.TryParse(newVersion, out incoming) && installed > incoming)
                throw new IOException("已安装版本比这个安装包更新。请使用较新的安装包。");
        }

        private static void EnsureShortcutAvailable(string shortcutPath, string target)
        {
            if (!File.Exists(shortcutPath)) return;
            Type shellType = Type.GetTypeFromProgID("WScript.Shell", true);
            object shell = Activator.CreateInstance(shellType); object shortcut = null;
            try
            {
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                string existing = (string)shortcut.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null);
                if (!SamePath(existing, target)) throw new IOException("快捷方式“" + Path.GetFileName(shortcutPath) + "”已被其他程序使用，请先移走该快捷方式再安装。");
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
            }
        }

        private static void RemoveOwnedInstall(string oldFolder)
        {
            string oldApp = Path.Combine(oldFolder, AppFile);
            if (File.Exists(oldApp)) File.Delete(oldApp);
            foreach (string name in new[] { Uninstaller, OldUninstaller })
                if (File.Exists(Path.Combine(oldFolder, name))) File.Delete(Path.Combine(oldFolder, name));
            string font = Path.Combine(oldFolder, "Fonts", "GongFanLeTao.ttf");
            if (File.Exists(font)) File.Delete(font);
            string fonts = Path.GetDirectoryName(font);
            if (Directory.Exists(fonts) && Directory.GetFileSystemEntries(fonts).Length == 0) Directory.Delete(fonts);
            if (Directory.Exists(oldFolder) && Directory.GetFileSystemEntries(oldFolder).Length == 0) Directory.Delete(oldFolder);
        }

        private static void CopyResource(string name, string destination)
        {
            using (Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (input == null) throw new InvalidOperationException("安装包缺少文件：" + name);
                using (FileStream output = File.Create(destination)) input.CopyTo(output);
            }
        }

        private static void SaveShortcut(string path, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Type shellType = Type.GetTypeFromProgID("WScript.Shell", true);
            object shell = Activator.CreateInstance(shellType);
            object shortcut = null;
            try
            {
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                Type linkType = shortcut.GetType();
                linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
                linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(target) });
                linkType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "启动桌面暖喵" });
                linkType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { target + ",0" });
                linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
            }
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

        private static bool SamePath(string first, string second)
        {
            if (String.IsNullOrEmpty(first) || String.IsNullOrEmpty(second)) return false;
            return String.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
        }

        private static void StopInstalledApp(string appPath)
        {
            string processName = Path.GetFileNameWithoutExtension(appPath);
            foreach (Process process in Process.GetProcessesByName(processName))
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
                    throw new IOException("请先退出正在运行的桌面暖喵，然后重试。");
                if (!process.WaitForExit(8000)) throw new IOException("桌面暖喵尚未退出，请关闭后重试。");
            }
        }
    }
}
