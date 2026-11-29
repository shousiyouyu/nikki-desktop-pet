using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed class ReminderBubble : FrameworkElement
{
    static readonly SvgArtwork Art = SvgArtwork.Load("nuannuan-reminder-bubble.svg", null, null, null, null, null, null, null, null, null);
    protected override void OnRender(DrawingContext dc)
    {
        // Crop the original SVG's large transparent margins, retaining its illustrated tail.
        Rect source = Art.Base.Bounds; source.Inflate(1, 1);
        dc.PushOpacity(.22); dc.PushTransform(new TranslateTransform(2.8, 2.8));
        DrawSlices(dc, source);
        dc.Pop(); dc.Pop();
        DrawSlices(dc, source);
    }
    void DrawSlices(DrawingContext dc, Rect source)
    {
        // Stretch only the straight-sided middle. SVG corners and tail keep their
        // original proportions even when a long task needs a taller bubble.
        double width = Math.Max(1, ActualWidth - 3), height = Math.Max(1, ActualHeight - 3), scale = width / source.Width;
        double top = Math.Min(height * .25, 12 * scale), bottom = Math.Min(height * .45, 25 * scale);
        double[] sy = { source.Top, source.Top + 12, source.Bottom - 25, source.Bottom };
        double[] dy = { 0, top, height - bottom, height };
        for (int i = 0; i < 3; i++)
        {
            Rect target = new Rect(0, dy[i], width, dy[i + 1] - dy[i]);
            dc.PushClip(new RectangleGeometry(target));
            SvgArtwork.Draw(dc, Art.Base, target, new Rect(source.Left, sy[i], source.Width, sy[i + 1] - sy[i]));
            dc.Pop();
        }
    }
}

internal sealed class TodoReminderWindow : Window
{
    readonly NotesBook book;
    readonly TextBlock status = NoteLook.Text("", 11);
    bool acknowledged, stopping;
    public readonly string TodoId;
    public readonly string Message;
    public TodoReminderWindow(NotesBook notes, PetTodo todo, DateTimeOffset now)
    {
        book = notes; TodoId = todo.Id; Message = NotesBook.ReminderText(todo, now);
        Title = "暖暖的待办提醒"; Width = 350; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
        FontFamily = AppFonts.Body; FontSize = 14; Foreground = NoteLook.Ink;
        var measure = new FormattedText(Message, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(AppFonts.Body, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 16, NoteLook.Ink) { MaxTextWidth = 306 };
        Height = Math.Min(420, Math.Max(165, measure.Height + 110));
        var grid = new Grid(); grid.Children.Add(new ReminderBubble());
        // The lower fifth of the supplied art is the tail, not the text area.
        var content = new Grid { Margin = new Thickness(20, 18, 22, 47) };
        content.RowDefinitions.Add(new RowDefinition()); content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.Children.Add(new ScrollViewer { Content = NoteLook.Text(Message, 16), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 7, 0, 0) };
        actions.Children.Add(NoteLook.Button("知道了", delegate { Finish(false); })); actions.Children.Add(NoteLook.Button("完成啦", delegate { Finish(true); }));
        Grid.SetRow(actions, 1); content.Children.Add(actions); Grid.SetRow(status, 2); content.Children.Add(status); grid.Children.Add(content); Content = grid;
        Closing += ClosingReminder;
    }
    void Finish(bool complete)
    {
        try { book.Acknowledge(TodoId, complete); acknowledged = true; Close(); }
        catch (Exception ex) { status.Text = "未能保存，请重试：" + ex.Message; }
    }
    void ClosingReminder(object sender, CancelEventArgs e)
    {
        if (stopping || acknowledged) return;
        try { book.Acknowledge(TodoId, false); acknowledged = true; }
        catch (Exception ex) { status.Text = "未能保存，请重试：" + ex.Message; e.Cancel = true; }
    }
    public void Stop() { stopping = true; Close(); }
}
