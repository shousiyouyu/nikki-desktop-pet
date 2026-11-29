using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;

internal static class NoteLook
{
    public static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(126, 76, 96));
    public static readonly Brush Pink = new SolidColorBrush(Color.FromRgb(239, 112, 171));
    public static readonly Brush Paper = new SolidColorBrush(Color.FromRgb(255, 247, 248));
    public static readonly Brush Line = new SolidColorBrush(Color.FromRgb(241, 204, 215));
    public static readonly Brush ButtonFill = new SolidColorBrush(Color.FromRgb(253, 231, 236));
    public static Button Button(string text, Action action)
    {
        var button = new Button { Content = text, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(3), Background = ButtonFill, Foreground = Ink, BorderBrush = Line, BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
        button.Click += delegate { action(); }; return button;
    }
    public static TextBlock Text(string text, double size) { return new TextBlock { Text = text, FontSize = size, Foreground = Ink, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }; }
    public static TextBox Edit(double height)
    {
        return new TextBox { Height = height, Padding = new Thickness(10), Background = Brushes.White, BorderBrush = Line, Foreground = Ink, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
    public static void StyleDatePicker(DatePicker date)
    {
        date.Background = ButtonFill; date.Foreground = Ink; date.BorderBrush = Line; date.BorderThickness = new Thickness(1);
        // Keep the DatePicker's native editing, calendar and keyboard handling through
        // its named parts while replacing the system-colored chrome.
        date.Template = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
 xmlns:p='clr-namespace:System.Windows.Controls.Primitives;assembly=PresentationFramework'
 TargetType='{x:Type DatePicker}'>
 <Grid x:Name='PART_Root'>
  <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='26'/></Grid.ColumnDefinitions>
  <Border Grid.ColumnSpan='2' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'/>
  <p:DatePickerTextBox x:Name='PART_TextBox' Background='Transparent' Foreground='{TemplateBinding Foreground}' BorderThickness='0' Padding='7,6' VerticalContentAlignment='Center'/>
  <Button x:Name='PART_Button' Grid.Column='1' Content='▾' Background='{TemplateBinding Background}' Foreground='{TemplateBinding Foreground}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='0' Focusable='False' Cursor='Hand' Margin='1'/>
  <Popup x:Name='PART_Popup' Placement='Bottom' PlacementTarget='{Binding ElementName=PART_Root}' StaysOpen='False' AllowsTransparency='True' Focusable='False'/>
 </Grid>
</ControlTemplate>");
    }
}

internal sealed class NotesWindow : Window
{
    readonly NotesBook book;
    readonly TextBox memo = NoteLook.Edit(Double.NaN), task = NoteLook.Edit(66), time = new TextBox { Width = 76, Padding = new Thickness(7), VerticalContentAlignment = VerticalAlignment.Center };
    readonly DatePicker date = new DatePicker { Width = 142, VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBlock memoStatus = NoteLook.Text("", 12), status = NoteLook.Text("", 12), count = NoteLook.Text("", 13);
    readonly StackPanel rows = new StackPanel();
    readonly Button saveTask, cancelEdit;
    readonly DispatcherTimer autosave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
    bool dirty;
    string editing;
    public NotesWindow(NotesBook notes)
    {
        book = notes; Title = "便利贴 · 桌面暖喵"; Width = 650; Height = 570; MinWidth = 530; MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = NoteLook.Paper; FontFamily = AppFonts.Body; FontSize = 14; Foreground = NoteLook.Ink;
        var root = new Grid { Margin = new Thickness(24, 18, 24, 18), Background = NoteLook.Paper };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition());
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        heading.Children.Add(new TextBlock { Text = "便利贴", FontFamily = AppFonts.Logo, FontSize = 30, Foreground = NoteLook.Pink });
        root.Children.Add(heading);
        var tabs = new TabControl { Background = Brushes.Transparent, BorderBrush = NoteLook.Line, Padding = new Thickness(16) }; Grid.SetRow(tabs, 1); root.Children.Add(tabs); Content = root;
        var memoPage = new Grid(); memoPage.RowDefinitions.Add(new RowDefinition()); memoPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        memo.Text = book.Data.Memo; memo.AcceptsTab = true; memo.MaxLength = 1000000; memo.MinHeight = 180; memoPage.Children.Add(memo);
        memoStatus.Margin = new Thickness(0, 10, 0, 0); Grid.SetRow(memoStatus, 1); memoPage.Children.Add(memoStatus);
        memoStatus.Text = book.Notice ?? "内容自动保存到本机";
        tabs.Items.Add(new TabItem { Header = "  记事本  ", Content = memoPage });
        var todoPage = new Grid(); todoPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); todoPage.RowDefinitions.Add(new RowDefinition());
        var editor = new StackPanel { Margin = new Thickness(0, 0, 0, 8) }; editor.Children.Add(NoteLook.Text("要做什么？", 14)); task.Margin = new Thickness(0, 7, 0, 8); task.MaxLength = 500; editor.Children.Add(task);
        NoteLook.StyleDatePicker(date);
        var schedule = new WrapPanel { VerticalAlignment = VerticalAlignment.Center }; schedule.Children.Add(date); time.Margin = new Thickness(8, 0, 8, 0); time.Background = Brushes.White; time.BorderBrush = NoteLook.Line; time.Foreground = NoteLook.Ink; time.ToolTip = "24小时制，例如 18:30"; time.MaxLength = 5; schedule.Children.Add(time);
        saveTask = NoteLook.Button("添加待办", SaveTodo); cancelEdit = NoteLook.Button("取消修改", ResetEditor); cancelEdit.Visibility = Visibility.Collapsed;
        schedule.Children.Add(saveTask); schedule.Children.Add(cancelEdit); editor.Children.Add(schedule); status.Margin = new Thickness(0, 6, 0, 6); editor.Children.Add(status); editor.Children.Add(count); todoPage.Children.Add(editor);
        var scroll = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetRow(scroll, 1); todoPage.Children.Add(scroll);
        tabs.Items.Add(new TabItem { Header = "  待办事项  ", Content = todoPage });
        memo.TextChanged += delegate { dirty = true; memoStatus.Text = "正在记录…"; autosave.Stop(); autosave.Start(); };
        autosave.Tick += delegate { autosave.Stop(); FlushMemo(); };
        book.Changed += RefreshTodos; Closed += delegate { autosave.Stop(); book.Changed -= RefreshTodos; };
        Closing += delegate(object sender, CancelEventArgs e) { if (!FlushMemo()) e.Cancel = true; };
        ResetEditor(); RefreshTodos();
    }
    public void BringToFront() { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Show(); Activate(); }
    public bool FlushMemo()
    {
        if (!dirty) return true;
        try { string text = memo.Text; book.Change(d => d.Memo = text); dirty = false; memoStatus.Text = "已保存到本机"; return true; }
        catch (Exception error) { memoStatus.Text = "保存失败，文字仍保留在窗口中：" + error.Message; return false; }
    }
    void ResetEditor()
    {
        editing = null; task.Clear(); DateTime next = DateTime.Now.AddHours(1); date.SelectedDate = next.Date; time.Text = next.ToString("HH:mm"); saveTask.Content = "添加待办"; cancelEdit.Visibility = Visibility.Collapsed; status.Text = "";
    }
    void SaveTodo()
    {
        string text = task.Text.Trim(), error; DateTimeOffset due;
        if (text.Length == 0) { status.Text = "先写下待办内容吧"; task.Focus(); return; }
        if (!NotesBook.TryDue(date.SelectedDate, time.Text, DateTimeOffset.Now, out due, out error)) { status.Text = error; return; }
        try
        {
            string id = editing;
            book.Change(d => {
                PetTodo item = id == null ? null : d.Todos.FirstOrDefault(t => t.Id == id);
                if (id != null && item == null) throw new InvalidOperationException("这条待办已删除，请重新添加");
                if (item == null) { item = new PetTodo { Id = Guid.NewGuid().ToString("N") }; d.Todos.Add(item); }
                item.Text = text; item.DueUtc = due.ToUniversalTime().ToString("o"); item.Completed = false; item.Acknowledged = false;
            });
            ResetEditor(); status.Text = "已保存，将在 " + due.LocalDateTime.ToString("M月d日 HH:mm") + " 提醒你";
        }
        catch (Exception ex) { status.Text = "保存失败：" + ex.Message; }
    }
    void RefreshTodos()
    {
        rows.Children.Clear(); int pending = book.Data.Todos.Count(t => !t.Completed); count.Text = "待办 " + pending + " 项 · 已完成 " + (book.Data.Todos.Count - pending) + " 项";
        foreach (PetTodo item in book.Data.Todos.OrderBy(t => t.Completed).ThenBy(t => t.Due))
        {
            PetTodo todo = item;
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) }; grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var done = new CheckBox { IsChecked = todo.Completed, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), ToolTip = "标记完成" };
            done.Click += delegate {
                try { book.Change(d => { var t = d.Todos.First(x => x.Id == todo.Id); t.Completed = done.IsChecked == true; if (t.Completed) t.Acknowledged = true; }); }
                catch (Exception ex) { done.IsChecked = todo.Completed; status.Text = "保存失败：" + ex.Message; }
            }; grid.Children.Add(done);
            var copy = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var label = NoteLook.Text(todo.Text, 14); if (todo.Completed) label.TextDecorations = TextDecorations.Strikethrough; copy.Children.Add(label);
            var when = NoteLook.Text(todo.Due.LocalDateTime.ToString("yyyy年M月d日 HH:mm") + (todo.Completed ? " · 已完成" : todo.Acknowledged ? " · 已提醒" : ""), 11); when.Margin = new Thickness(0, 4, 0, 0); copy.Children.Add(when); Grid.SetColumn(copy, 1); grid.Children.Add(copy);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            actions.Children.Add(NoteLook.Button("修改", delegate { editing = todo.Id; task.Text = todo.Text; date.SelectedDate = todo.Due.LocalDateTime.Date; time.Text = todo.Due.LocalDateTime.ToString("HH:mm"); saveTask.Content = "保存修改"; cancelEdit.Visibility = Visibility.Visible; status.Text = "修改后将按新的时间重新提醒"; task.Focus(); }));
            actions.Children.Add(NoteLook.Button("删除", delegate { try { book.Change(d => d.Todos.RemoveAll(t => t.Id == todo.Id)); if (editing == todo.Id) ResetEditor(); } catch (Exception ex) { status.Text = "删除失败：" + ex.Message; } }));
            Grid.SetColumn(actions, 2); grid.Children.Add(actions);
            rows.Children.Add(new Border { Child = grid, BorderBrush = NoteLook.Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 12, 0, 0) });
        }
        if (rows.Children.Count == 0) rows.Children.Add(NoteLook.Text("还没有待办", 14));
    }
}
