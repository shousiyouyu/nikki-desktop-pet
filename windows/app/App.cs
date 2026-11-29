using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("桌面暖喵")]
[assembly: AssemblyDescription("会跟着键盘和鼠标一起动的桌面暖喵")]
[assembly: AssemblyVersion("2.0.0.0")]
internal static class Program
{
    [STAThread]
    public static void Main()
    {
        bool first;
        using (var mutex = new Mutex(true, @"Local\KeycatDesktop.B48D8B", out first))
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\KeycatDesktop.B48D8B.Show"))
        {
            if (!first) { show.Set(); return; }
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            var pet = new PetWindow();
            RegisteredWaitHandle wake = ThreadPool.RegisterWaitForSingleObject(show,
                delegate { pet.Dispatcher.BeginInvoke(new Action(pet.Reveal)); }, null, Timeout.Infinite, false);
            try { app.Run(pet); }
            finally { wake.Unregister(null); mutex.ReleaseMutex(); }
        }
    }
}

internal sealed class PetWindow : Window
{
    private readonly Preferences settings = Preferences.Load();
    private readonly CatScene cat = new CatScene();
    private readonly Canvas stage = new Canvas();
    private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
    // GDI+ font resources must outlive every menu item using them.
    private readonly Drawing.Text.PrivateFontCollection menuFonts = new Drawing.Text.PrivateFontCollection();
    private Drawing.FontFamily menuFontFamily;
    private Drawing.Font menuFont;
    private readonly StyleMenu styleMenu = new StyleMenu();
    private readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    private readonly Button statsButton = new Button();
    private readonly Button chatButton = new Button();
    private readonly Button notesButton = new Button();
    private readonly NotesBook notes;
    private NotesWindow notesWindow;
    private TodoReminderWindow reminderWindow;
    private readonly DispatcherTimer reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    private HeatmapWindow heatmapWindow;
    private CompanionChatWindow chatWindow;
    private readonly Drawing.Icon icon;
    private IntPtr hwnd, inputBuffer;
    private Drawing.Rectangle cursorMonitor;
    private bool listening, menuOpen, cleaningUp;
    private readonly DispatcherTimer statsTimer = new DispatcherTimer { Interval=TimeSpan.FromSeconds(2) };
    private Point? dragStart;
    private Point dragOrigin;
    private bool dragging;
    private HwndSource source;

    public PetWindow() : this(new NotesBook()) { }
    internal PetWindow(NotesBook notesBook)
    {
        notes = notesBook;
        Title = "桌面暖喵";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = settings.OnTop;
        ShowActivated = false;
        ShowInTaskbar = false;
        Focusable = false;
        Content = stage;
        stage.ClipToBounds = true;
        stage.Children.Add(cat);
        statsButton.Width = 126; statsButton.Height = 36;
        statsButton.Padding = new Thickness(6, 1, 6, 1);
        Brush titlePink = new SolidColorBrush(Color.FromRgb(239, 112, 171));
        Brush titleOutline = new SolidColorBrush(Color.FromRgb(255, 238, 174));
        statsButton.Content = new OutlinedText("输入统计", AppFonts.Logo, 20, titlePink, titleOutline);
        statsButton.Background = Brushes.Transparent;
        statsButton.BorderBrush = Brushes.Transparent; statsButton.BorderThickness = new Thickness(0);
        statsButton.Cursor = Cursors.Hand; statsButton.ToolTip = "查看当日键盘输入热力图";
        statsButton.Click += delegate { ToggleHeatmap(); };
        stage.Children.Add(statsButton); Canvas.SetLeft(statsButton, 0); Canvas.SetTop(statsButton, 216);
        chatButton.Width = 126; chatButton.Height = 36;
        chatButton.Padding = new Thickness(5, 1, 5, 1);
        chatButton.Content = new OutlinedText("和暖暖聊聊", AppFonts.Logo, 20, titlePink, titleOutline);
        chatButton.Background = Brushes.Transparent;
        chatButton.BorderBrush = Brushes.Transparent; chatButton.BorderThickness = new Thickness(0);
        chatButton.Cursor = Cursors.Hand; chatButton.ToolTip = "和暖暖聊天";
        chatButton.Click += delegate { OpenChat(); };
        stage.Children.Add(chatButton); Canvas.SetLeft(chatButton, 0); Canvas.SetTop(chatButton, 178);
        notesButton.Width = 68; notesButton.Height = 72; notesButton.Padding = new Thickness(2);
        notesButton.Content = new NotebookIcon();
        System.Windows.Automation.AutomationProperties.SetName(notesButton, "便利贴");
        var notesTemplate = new ControlTemplate(typeof(Button));
        var notesBorder = new FrameworkElementFactory(typeof(Border)); notesBorder.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var notesContent = new FrameworkElementFactory(typeof(ContentPresenter)); notesContent.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
        notesBorder.AppendChild(notesContent); notesTemplate.VisualTree = notesBorder; notesButton.Template = notesTemplate;
        notesButton.Background = Brushes.Transparent; notesButton.BorderBrush = Brushes.Transparent; notesButton.BorderThickness = new Thickness(0);
        notesButton.Cursor = Cursors.Hand; notesButton.ToolTip = "记事本与待办提醒"; notesButton.Click += delegate { OpenNotes(); }; stage.Children.Add(notesButton);
        cat.LabelsEnabled = settings.Labels;
        cat.Cat = settings.Cat;
        cat.Keyboard = settings.Keyboard;
        cat.Mouse = settings.Mouse;
        ApplySize();
        icon = Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray.Icon = icon;
        tray.Text = "桌面暖喵 · 右键设置";
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { Reveal(); };
        menuFonts.AddFontFile(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"Fonts","SourceHanSansCN-Medium.otf"));
        menuFontFamily=menuFonts.Families[0];
        menuFont=new Drawing.Font(menuFontFamily,9f);
        menu.Font=menuFont;
        menu.Opening += BuildMenu;
        menu.Closed += delegate { menuOpen = false; };
        MouseLeftButtonDown += BeginDrag;
        MouseMove += ContinueDrag;
        MouseLeftButtonUp += delegate { EndDrag(); };
        LostMouseCapture += delegate { if (dragStart.HasValue) EndDrag(); };
        MouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            menu.Show(Forms.Cursor.Position); e.Handled = true;
        };
        Cursor = Cursors.Hand;
        timer.Interval = TimeSpan.FromMilliseconds(1000.0 / 40);
        timer.Tick += delegate { Tick(); };
        statsTimer.Tick += delegate { UsageStats.Save(); if(heatmapWindow!=null) heatmapWindow.RefreshStats(UsageStats.Snapshot(),UsageStats.TotalKeys,UsageStats.MouseClicks,UsageStats.HourlySnapshot()); };
        statsTimer.Start();
        // Keep due-time checks independent of pet animation, visibility and chat windows.
        reminderTimer.Tick += delegate { CheckReminders(); }; reminderTimer.Start();
        notes.Changed += NotesChanged;
        LocationChanged += delegate { PositionReminder(); }; SizeChanged += delegate { PositionReminder(); };
        MouseWheel += delegate(object sender,MouseWheelEventArgs e) { double bottom=Top+Height,right=Left+Width; settings.Scale=Math.Max(.2,Math.Min(2,settings.Scale*Math.Pow(1.08,e.Delta/120.0)));ApplySize();Left=right-Width;Top=bottom-Height;Save();e.Handled=true; };
        Closed += delegate { CleanUp(); };
    }

    protected override void OnSourceInitialized(EventArgs args)
    {
        base.OnSourceInitialized(args);
        hwnd = new WindowInteropHelper(this).Handle;
        source = HwndSource.FromHwnd(hwnd);
        source.AddHook(Messages);
        ApplyStyle();
        inputBuffer = Marshal.AllocHGlobal(128);
        tray.Visible = true;
        try { WindowsInput.Listen(hwnd, true); listening = true; }
        catch (Win32Exception e)
        {
            tray.ShowBalloonTip(4500, Title, "键鼠输入监听未能启动。请退出后重开。\n" + e.Message, Forms.ToolTipIcon.Warning);
        }
        if (Preferences.Finite(settings.X) && Preferences.Finite(settings.Y))
        {
            Left = settings.X; Top = settings.Y;
            if (!InView()) DockToCorner();
        }
        else DockToCorner();
        // Older versions saved a narrower window at the right edge. Keep the new
        // head-side entry visible when restoring that position after an update.
        Rect restoredArea = LogicalArea(Forms.Screen.FromHandle(hwnd).WorkingArea);
        Left = Math.Max(restoredArea.Left, Math.Min(Left, restoredArea.Right - Width - 8));
        timer.Start();
    }

    private IntPtr Messages(IntPtr window, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0xFF && listening && inputBuffer != IntPtr.Zero)
        {
            WindowsInput.Process(lParam, inputBuffer, IsVisible && !menuOpen ? cat : null, clock.Elapsed.TotalSeconds);
        }
        if (msg == 0x21) { handled = true; return new IntPtr(3); } // MA_NOACTIVATE
        if (msg == 0x7E) Dispatcher.BeginInvoke(new Action(delegate
        {
            cursorMonitor = Drawing.Rectangle.Empty;
            if (!InView()) DockToCorner();
        }));
        return IntPtr.Zero;
    }

    private void ApplyStyle()
    {
        int style = WindowsInput.GetWindowLong(hwnd, -20) | 0x08000000 | 0x80;
        style = settings.ClickThrough ? style | 0x20 : style & ~0x20;
        WindowsInput.SetWindowLong(hwnd, -20, style);
    }
    private void ApplySize()
    {
        double s = settings.Scale;
        Width = 356 * s; Height = (284 + DeskLayout.Forward) * s;
        cat.Width = 480 * s; cat.Height = 320 * s;
        Canvas.SetLeft(cat, -75 * s); Canvas.SetTop(cat, -9 * s);
        statsButton.RenderTransform = new ScaleTransform(s, s);
        Canvas.SetLeft(statsButton, 0); Canvas.SetTop(statsButton, 216 * s);
        chatButton.RenderTransform = new ScaleTransform(s, s);
        Canvas.SetLeft(chatButton, 0); Canvas.SetTop(chatButton, 178 * s);
        notesButton.RenderTransform = new ScaleTransform(s, s);
        Canvas.SetLeft(notesButton, 255 * s); Canvas.SetTop(notesButton, 52 * s);
    }
    private void Tick()
    {
        WindowsInput.ScreenPoint screen;
        double now = clock.Elapsed.TotalSeconds;
        if (WindowsInput.GetCursorPos(out screen))
        {
            Point p = cat.PointFromScreen(new Point(screen.X, screen.Y));
            if (!cursorMonitor.Contains(screen.X, screen.Y))
                cursorMonitor = Forms.Screen.FromPoint(new Drawing.Point(screen.X, screen.Y)).Bounds;
            Vector onMonitor = new Vector(
                2.0 * (screen.X - cursorMonitor.Left) / Math.Max(1, cursorMonitor.Width - 1) - 1,
                2.0 * (screen.Y - cursorMonitor.Top) / Math.Max(1, cursorMonitor.Height - 1) - 1);
            bool leftDown = WindowsInput.GetAsyncKeyState(1) < 0;
            bool rightDown = WindowsInput.GetAsyncKeyState(2) < 0;
            cat.Pointer(new Point(p.X / settings.Scale, p.Y / settings.Scale), leftDown, rightDown, now, onMonitor);
        }
        cat.FastTyping = settings.FastTypingEnabled && InputRateCounter.IsFast(UsageStats.RecentMinuteKeys,settings.FastTypingThreshold);
        cat.Advance(now);
        timer.Interval=TimeSpan.FromMilliseconds(cat.IsActive(now)?25:100);

    }

    private Point CursorInDips()
    {
        var p = Forms.Cursor.Position;
        return source.CompositionTarget.TransformFromDevice.Transform(new Point(p.X, p.Y));
    }
    private void BeginDrag(object sender, MouseButtonEventArgs e)
    {
        if (settings.ClickThrough) return;
        DependencyObject target = e.OriginalSource as DependencyObject;
        while (target != null)
        {
            if (target is System.Windows.Controls.Primitives.ButtonBase) return;
            target = VisualTreeHelper.GetParent(target);
        }
        dragStart = CursorInDips();
        dragOrigin = new Point(Left, Top);
        CaptureMouse(); e.Handled = true;
    }
    private void ContinueDrag(object sender, MouseEventArgs e)
    {
        if (!dragStart.HasValue || e.LeftButton != MouseButtonState.Pressed) return;
        Vector delta = CursorInDips() - dragStart.Value;
        if (!dragging && delta.Length < 4) return;
        dragging = true;
        Left = dragOrigin.X + delta.X; Top = dragOrigin.Y + delta.Y;
    }
    private void EndDrag()
    {
        dragStart = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (dragging) { dragging = false; if (!InView()) DockToCorner(); Save(); }
    }
    private Rect LogicalArea(Drawing.Rectangle r)
    {
        var transform = source.CompositionTarget.TransformFromDevice;
        return new Rect(transform.Transform(new Point(r.Left, r.Top)), transform.Transform(new Point(r.Right, r.Bottom)));
    }
    private bool InView()
    {
        if (!Preferences.Finite(Left) || !Preferences.Finite(Top)) return false;
        var center = new Point(Left + Width * .45, Top + Height * .48);
        foreach (Forms.Screen screen in Forms.Screen.AllScreens)
            if (LogicalArea(screen.WorkingArea).Contains(center)) return true;
        return false;
    }
    private void DockToCorner()
    {
        Rect area = LogicalArea(Forms.Screen.PrimaryScreen.WorkingArea);
        Left = area.Right - Width - 16; Top = area.Bottom - Height - 12;
    }
    public void Reveal()
    {
        if (!IsVisible) Show();
        if (!InView()) DockToCorner();
        timer.Start();
    }
    private void Save()
    {
        settings.X = Left; settings.Y = Top; settings.Save();
    }
    private static Forms.ToolStripMenuItem Item(string text, bool selected, Action action)
    {
        var item = new Forms.ToolStripMenuItem(text) { Checked = selected };
        item.Click += delegate { action(); };
        return item;
    }
    private Forms.ToolStripMenuItem SizeMenu()
    {
        var anchor = new Point(Left + Width, Top + Height);
        bool resized = false;
        var size = new Forms.ToolStripMenuItem("角色大小");
        var slider = new ScaleTrackBar(settings.Scale);
        var valueLabel = new Forms.ToolStripLabel(slider.PercentageText);
        size.DropDownItems.Add(valueLabel);
        size.DropDownItems.Add(new Forms.ToolStripControlHost(slider));
        size.DropDownOpened += delegate
        {
            anchor = new Point(Left + Width, Top + Height);
            slider.Focus();
        };
        size.DropDown.Closing += delegate(object owner, Forms.ToolStripDropDownClosingEventArgs args)
        {
            if (args.CloseReason == Forms.ToolStripDropDownCloseReason.ItemClicked) args.Cancel = true;
        };
        slider.ValueChanged += delegate
        {
            valueLabel.Text = slider.PercentageText;
            settings.Scale = slider.Value / 1000.0;
            ApplySize();
            Left = anchor.X - Width; Top = anchor.Y - Height;
            resized = true;
        };
        size.DropDownClosed += delegate
        {
            if (!resized) return;
            if (!InView()) DockToCorner();
            Save(); resized = false;
        };
        return size;
    }
    private void BuildMenu(object sender, CancelEventArgs e)
    {
        menuOpen = true;
        while (menu.Items.Count > 0) menu.Items[0].Dispose();
        menu.Items.Add(styleMenu.Cats(settings.Cat, delegate(CatStyle next)
        {
            settings.Cat = cat.Cat = next;
            cat.InvalidateVisual(); Save();
        }));
        menu.Items.Add(styleMenu.Keyboards(settings.Keyboard, delegate(KeyboardStyle next)
        {
            settings.Keyboard = cat.Keyboard = next;
            cat.InvalidateVisual(); Save();
        }));
        menu.Items.Add(styleMenu.Mice(settings.Mouse, delegate(MouseStyle next)
        {
            settings.Mouse = cat.Mouse = next;
            cat.InvalidateVisual(); Save();
        }));
        menu.Items.Add(SizeMenu());
        menu.Items.Add(FastTypingMenu());
        menu.Items.Add(Item("显示浮动键帽", settings.Labels, delegate
        {
            settings.Labels = cat.LabelsEnabled = !settings.Labels;
            cat.ClearLabels(); Save();
        }));
        menu.Items.Add(Item("保持置顶", settings.OnTop, delegate { settings.OnTop = !settings.OnTop; RestorePetTopmost(); Save(); }));
        menu.Items.Add(Item("鼠标穿透", settings.ClickThrough, delegate
        {
            settings.ClickThrough = !settings.ClickThrough; ApplyStyle(); Save();
        }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Item("和暖暖聊聊", false, OpenChat));
        menu.Items.Add(Item("便利贴与待办", false, OpenNotes));
        menu.Items.Add(HeatmapPaletteMenu());
        menu.Items.Add(Item(heatmapWindow != null && heatmapWindow.IsVisible ? "关闭输入热力图" : "查看今日输入热力图", false, ToggleHeatmap));
        menu.Items.Add(Item("打开每日统计文件夹", false, delegate
        {
            UsageStats.Save();
            Directory.CreateDirectory(UsageStats.Folder);
            Process.Start("explorer.exe", UsageStats.Folder);
        }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Item("回到屏幕右下角", false, delegate { DockToCorner(); Reveal(); Save(); }));
        menu.Items.Add(Item(IsVisible ? "暂时隐藏" : "显示暖暖", false, delegate
        {
            if (IsVisible) { timer.Stop(); Hide(); cat.ClearLabels(); } else Reveal();
        }));
        menu.Items.Add(Item("退出桌面暖喵", false, Close));
        e.Cancel = false;
    }
    private Forms.ToolStripMenuItem FastTypingMenu()
    {
        var item=new Forms.ToolStripMenuItem("高速输入差分");
        item.DropDownItems.Add(Item("启用高速输入差分",settings.FastTypingEnabled,delegate{settings.FastTypingEnabled=!settings.FastTypingEnabled;Save();}));
        item.DropDownItems.Add(new Forms.ToolStripLabel("输入速度超过以下字/分钟时触发"));
        var threshold=new Forms.NumericUpDown {Minimum=1,Maximum=10000,Increment=1,Value=settings.FastTypingThreshold,Width=150,ThousandsSeparator=true};
        threshold.ValueChanged+=delegate{settings.FastTypingThreshold=(int)threshold.Value;Save();};
        item.DropDownItems.Add(new Forms.ToolStripControlHost(threshold));
        item.DropDownItems.Add(new Forms.ToolStripLabel("最近60秒输入速度，按键估算，不含鼠标"));
        item.DropDownItems.Add(new Forms.ToolStripLabel("当前："+UsageStats.RecentMinuteKeys+" 字/分钟；默认：60 字/分钟"));
        return item;
    }
    private Forms.ToolStripMenuItem HeatmapPaletteMenu()
    {
        var root = new Forms.ToolStripMenuItem("热力图配色");
        foreach (HeatmapPalette palette in Enum.GetValues(typeof(HeatmapPalette)))
        {
            var item = new Forms.ToolStripMenuItem(HeatmapColors.Name(palette)) { Checked = settings.Heatmap == palette, Image = HeatmapColors.Swatch(palette) };
            item.Click += delegate
            {
                settings.Heatmap = palette; Save();
                if (heatmapWindow != null) heatmapWindow.SetPalette(palette);
            };
            root.DropDownItems.Add(item);
        }
        return root;
    }
    private void ToggleHeatmap()
    {
        if (heatmapWindow != null && heatmapWindow.IsVisible) { heatmapWindow.Close(); heatmapWindow = null; return; }
        UsageStats.Save();
        heatmapWindow = new HeatmapWindow(UsageStats.Snapshot(), UsageStats.TotalKeys, UsageStats.MouseClicks, UsageStats.HourlySnapshot(), settings.Heatmap,settings);
        heatmapWindow.Owner = this;

        Rect screen = LogicalArea(Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea);
        heatmapWindow.MinWidth=Math.Min(850,screen.Width); heatmapWindow.MinHeight=Math.Min(320,screen.Height);
        heatmapWindow.Width=Math.Min(1420,screen.Width-24);heatmapWindow.Height=Math.Min(500,screen.Height-24);
        heatmapWindow.Left = screen.Left + Math.Max(0, (screen.Width - heatmapWindow.Width) / 2);
        heatmapWindow.Top = screen.Top + Math.Max(0, (screen.Height - heatmapWindow.Height) / 2);
        heatmapWindow.Closed += delegate { heatmapWindow = null; };
        heatmapWindow.Show();
    }
    private void OpenChat()
    {
        if (chatWindow != null) { chatWindow.BringToFront(); RestorePetTopmost(); return; }
        try
        {
            // An owned window moved to HWND_NOTOPMOST can demote its owner as well.
            // Chat has its own taskbar window and is closed explicitly in CleanUp.
            chatWindow = new CompanionChatWindow(settings);
            chatWindow.Closed += delegate { chatWindow = null; if(!cleaningUp)RestorePetTopmost(); };
            chatWindow.Show(); chatWindow.BringToFront(); RestorePetTopmost();
        }
        catch(Exception error)
        {
            chatWindow=null;
            MessageBox.Show(this,"无法打开聊天窗口："+error.Message,"桌面暖喵",MessageBoxButton.OK,MessageBoxImage.Error);
        }
    }
    private void RestorePetTopmost()
    {
        Topmost=settings.OnTop;
        if(hwnd!=IntPtr.Zero)WindowsInput.SetWindowPos(hwnd,new IntPtr(settings.OnTop?-1:-2),0,0,0,0,0x0013);
    }
    private void OpenNotes()
    {
        if (notesWindow == null)
        {
            notesWindow = new NotesWindow(notes);
            notesWindow.Closed += delegate { notesWindow = null; if (!cleaningUp) RestorePetTopmost(); };
        }
        notesWindow.BringToFront(); RestorePetTopmost();
    }
    private void NotesChanged()
    {
        if (!cleaningUp) Dispatcher.BeginInvoke(new Action(CheckReminders));
    }
    private void CheckReminders()
    {
        if (cleaningUp || !IsLoaded) return;
        if (reminderWindow != null)
        {
            var current = notes.Find(reminderWindow.TodoId);
            if (current != null && !current.Completed && !current.Acknowledged && current.Due <= DateTimeOffset.Now) return;
            reminderWindow.Stop();
        }
        PetTodo due = notes.NextDue(DateTimeOffset.Now);
        if (due == null) return;
        Reveal();
        reminderWindow = new TodoReminderWindow(notes, due, DateTimeOffset.Now);
        cat.ReminderActive = true; cat.InvalidateVisual();
        reminderWindow.Closed += delegate {
            reminderWindow = null; cat.ReminderActive = false; cat.InvalidateVisual();
            if (!cleaningUp) { RestorePetTopmost(); Dispatcher.BeginInvoke(new Action(CheckReminders)); }
        };
        PositionReminder(); reminderWindow.Show();
    }
    private void PositionReminder()
    {
        if (reminderWindow == null || hwnd == IntPtr.Zero) return;
        Rect area = LogicalArea(Forms.Screen.FromHandle(hwnd).WorkingArea);
        reminderWindow.Height = Math.Min(reminderWindow.Height, Math.Max(140, area.Height - 12));
        // Anchor beside the head; keep the whole bubble visible at screen edges.
        reminderWindow.Left = Math.Max(area.Left + 6, Math.Min(area.Right - reminderWindow.Width - 6, Left + 235 * settings.Scale));
        reminderWindow.Top = Math.Max(area.Top + 6, Math.Min(area.Bottom - reminderWindow.Height - 6, Top + 35 * settings.Scale - reminderWindow.Height));
    }
    private void CleanUp()
    {
        cleaningUp=true;
        reminderTimer.Stop(); notes.Changed -= NotesChanged;
        if (reminderWindow != null) reminderWindow.Stop();
        if (notesWindow != null) notesWindow.Close();
        timer.Stop(); statsTimer.Stop(); UsageStats.Save(); Save();
        if (heatmapWindow != null) heatmapWindow.Close();
        if (chatWindow != null) chatWindow.Close();
        if (listening) { listening = false; try { WindowsInput.Listen(hwnd, false); } catch (Win32Exception) { } }
        if (source != null) source.RemoveHook(Messages);
        if (inputBuffer != IntPtr.Zero) { Marshal.FreeHGlobal(inputBuffer); inputBuffer = IntPtr.Zero; }
        tray.Visible = false; tray.Dispose(); menu.Dispose(); styleMenu.Dispose();
        if(menuFont!=null)menuFont.Dispose(); if(menuFontFamily!=null)menuFontFamily.Dispose(); menuFonts.Dispose();
        if (icon != null) icon.Dispose();
    }
}
