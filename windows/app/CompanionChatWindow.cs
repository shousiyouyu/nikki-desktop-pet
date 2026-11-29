using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

internal sealed class CompanionChatWindow : Window
{
 readonly Preferences settings;
 readonly List<ChatTurn> history=new List<ChatTurn>();
 readonly ChatHistoryStore historyStore=new ChatHistoryStore();
 readonly SavedChatHistory archive;
 string saveError;
 readonly StackPanel messages=new StackPanel {Margin=new Thickness(16,12,16,12)};
 readonly ScrollViewer scroll;
 readonly TextBox input;
 readonly Button send,cancel,configure;
 readonly TextBlock status,modelLabel;
 CancellationTokenSource pendingRequest;
 bool closed;
 public CompanionChatWindow(Preferences preferences)
 {
  ChatFiles.EnsureDefaults();FontFamily=AppFonts.Body;settings=preferences;
  Title="桌面暖喵 · 和暖暖聊聊";Width=530;Height=650;MinWidth=430;MinHeight=460;
  WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=new SolidColorBrush(Color.FromRgb(255,246,249));
  var root=new Grid();root.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition());root.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
  var header=new Grid {Margin=new Thickness(16,14,16,10)};header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
  var titles=new StackPanel();titles.Children.Add(new TextBlock {Text="和暖暖聊聊",FontSize=22,FontFamily=AppFonts.Logo,Foreground=new SolidColorBrush(Color.FromRgb(220,110,154))});
  modelLabel=new TextBlock {Text=ChatConnection.From(settings).Label,FontSize=11,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.DimGray,Margin=new Thickness(0,5,10,0)};titles.Children.Add(modelLabel);header.Children.Add(titles);
  configure=new Button {Content="聊天设置",Padding=new Thickness(12,6,12,6),VerticalAlignment=VerticalAlignment.Center};configure.Click+=delegate{Configure();};Grid.SetColumn(configure,1);header.Children.Add(configure);root.Children.Add(header);
  scroll=new ScrollViewer {Content=messages,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetRow(scroll,1);root.Children.Add(scroll);
  var composer=new Grid {Margin=new Thickness(14,10,14,14)};composer.ColumnDefinitions.Add(new ColumnDefinition());composer.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});composer.RowDefinitions.Add(new RowDefinition());composer.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
  input=new TextBox {AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=54,MaxHeight=130,Padding=new Thickness(9),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=4000};input.KeyDown+=async delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){e.Handled=true;await SendAsync();}};composer.Children.Add(input);
  var buttons=new StackPanel {Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Bottom};
  send=new Button {Content="发送",Padding=new Thickness(15,7,15,7)};send.Click+=async delegate{await SendAsync();};buttons.Children.Add(send);
  cancel=new Button {Content="停止",Padding=new Thickness(15,4,15,4),Margin=new Thickness(0,4,0,0),IsEnabled=false};cancel.Click+=delegate{if(pendingRequest!=null)pendingRequest.Cancel();};buttons.Children.Add(cancel);Grid.SetColumn(buttons,1);composer.Children.Add(buttons);
  status=new TextBlock {Text="Ctrl+Enter 发送 · 聊天记录自动保存到本机。",TextWrapping=TextWrapping.Wrap,FontSize=11,Foreground=Brushes.DimGray,Margin=new Thickness(1,8,0,0)};Grid.SetRow(status,1);Grid.SetColumnSpan(status,2);composer.Children.Add(status);Grid.SetRow(composer,2);root.Children.Add(composer);Content=root;
  archive=historyStore.Load();
  bool changed=ChatHistoryStore.SelectContext(archive,ChatConnection.From(settings));
  if(archive.Messages.Count==0)
  {
   ChatHistoryStore.Append(archive,"assistant","【暖暖】你来啦",false);
   ChatHistoryStore.Append(archive,"assistant","【暖暖】今天想和我聊些什么？",false);changed=true;
  }
  foreach(var message in archive.Messages)
  {
   if(message.Role=="user")AddMessage("user",message.Text,false);
   else foreach(var bubble in ChatReplyFormatter.SplitBySpeaker(message.Text))AddCharacterMessage(bubble);
  }
  history.AddRange(ChatHistoryStore.Context(archive));
  if(changed)SaveChat();
  if(historyStore.Notice!=null)status.Text=historyStore.Notice;
  if(saveError!=null)status.Text=saveError;
  Closed+=delegate{closed=true;if(pendingRequest!=null)pendingRequest.Cancel();};
 }
 internal void BringToFront()
 {
  if(closed)return;
  if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
  if(!IsVisible)Show();
  Topmost=false;Topmost=true;Activate();
  var dialog=OwnedWindows.Cast<Window>().LastOrDefault(window=>window.IsVisible);
  if(dialog!=null){if(dialog.WindowState==WindowState.Minimized)dialog.WindowState=WindowState.Normal;dialog.Topmost=true;dialog.Activate();}
  else input.Focus();
 }
 void Configure()
 {
  try
  {
   var dialog=new ChatSettingsWindow(settings) {Owner=this};dialog.ShowDialog();
   if(dialog.DialogResult==true){modelLabel.Text=ChatConnection.From(settings).Label;status.Text="模型、角色卡与资料库设置已保存。";
    if(ChatHistoryStore.SelectContext(archive,ChatConnection.From(settings))){history.Clear();status.Text+=" 已清空模型上下文，旧消息不会发到新模型。";SaveChat();}}
  }
  catch(Exception error){MessageBox.Show(this,"无法打开聊天设置："+error.Message,"聊天设置",MessageBoxButton.OK,MessageBoxImage.Error);}
 }
 async System.Threading.Tasks.Task SendAsync()
 {
  string text=input.Text.Trim();if(text.Length==0||pendingRequest!=null)return;
  ChatConnection connection;string key;
  try
  {
   connection=ChatConnection.From(settings);connection.Validate();key=OpenAIKeyStore.Get(connection);
   if(String.IsNullOrWhiteSpace(key)&&!connection.Validate().IsLoopback){Configure();connection=ChatConnection.From(settings);connection.Validate();key=OpenAIKeyStore.Get(connection);if(String.IsNullOrWhiteSpace(key)){status.Text="请在聊天设置中填写此接口的 API 密钥。";return;}}
  }
  catch(Exception error){status.Text=error.Message;Configure();return;}
  var savedUser=ChatHistoryStore.Append(archive,"user",text,false);
  if(!SaveChat()){archive.Messages.Remove(savedUser);return;}
  input.Clear();var turn=new ChatTurn("user",text);history.Add(turn);AddMessage("user",text,false);
  send.IsEnabled=false;configure.IsEnabled=false;cancel.IsEnabled=true;
  var displayed=new List<string>();SavedChatMessage savedReply=null;
  var pending=AddMessage("assistant","暖暖正在准备回复…",false);var request=new CancellationTokenSource();pendingRequest=request;
  try
  {
   string role=ChatFiles.ReadRole();KnowledgeSearch evidence=null;
   if(settings.ChatKnowledgeEnabled){status.Text="正在检索限定资料库（首次可能需要读取指定网页）…";string manifest=ChatFiles.ReadLibrary();evidence=await KnowledgeLibrary.SearchAsync(text,manifest,request.Token);}
   if(closed)return;
   status.Text="正在等待 "+connection.Provider+" 的回复…";
   string answer=await ModelChatClient.ReplyAsync(connection,key,role,history,evidence,request.Token);
   if(closed)return;
   var bubbles=ChatReplyFormatter.SplitBySpeaker(answer);
   if(bubbles.Count==0)throw new InvalidOperationException("模型没有返回可显示的聊天内容。");
   for(int i=0;i<bubbles.Count;i++)
   {
    if(i>0){status.Text=bubbles[i].Name+"正在输入…";await System.Threading.Tasks.Task.Delay(ChatReplyFormatter.DelayFor(bubbles[i].Text),request.Token);}
    if(closed)return;
    if(i==0)SetCharacterMessage(pending,bubbles[i]);else AddCharacterMessage(bubbles[i]);
    displayed.Add(bubbles[i].HistoryText);
    savedUser.InContext=true;
    if(savedReply==null)savedReply=ChatHistoryStore.Append(archive,"assistant","",true);
    savedReply.Text=String.Join("\n\n",displayed.ToArray());SaveChat();ScrollToBottom();
   }
   status.Text="已回复。";
  }
  catch(OperationCanceledException)
  {
   if(displayed.Count>0)
   {
     if(!closed)status.Text="已停止后续消息。";
   }
   else
   {
    history.Remove(turn);
    if(!closed){pending.Child=MessageText(request.IsCancellationRequested?"已停止本次请求。":"请求超时，请检查接口或稍后重试。",true);if(String.IsNullOrWhiteSpace(input.Text))input.Text=text;status.Text="本次回复未完成，可重新发送。";}
   }
  }
  catch(Exception error)
  {
   if(displayed.Count==0)history.Remove(turn);
   if(!closed){if(displayed.Count==0)pending.Child=MessageText("请求未完成："+error.Message,true);if(displayed.Count==0&&String.IsNullOrWhiteSpace(input.Text))input.Text=text;status.Text="请检查模型配置、网络及账户状态后重试。";}
  }
  finally
  {
   // Also commit the visible partial reply when the window closes during a delay.
   if(displayed.Count>0)history.Add(new ChatTurn("assistant",String.Join("\n\n",displayed.ToArray())));
   else history.Remove(turn);
   pendingRequest=null;request.Dispose();
   if(!closed&&saveError!=null)status.Text=saveError;
   if(!closed){send.IsEnabled=true;configure.IsEnabled=true;cancel.IsEnabled=false;input.Focus();ScrollToBottom();}
  }
 }
 bool SaveChat()
 {
  try{historyStore.Save(archive);saveError=null;return true;}
  catch(Exception){saveError="聊天记录保存失败，请检查磁盘空间和文件权限；原记录已保留。";if(!closed)status.Text=saveError;return false;}
 }
 internal static void SetCharacterMessage(Border bubble,CharacterBubble message)
 {
  bool daming=message.Speaker==ChatSpeaker.Daming;
  bubble.Background=new SolidColorBrush(daming?Color.FromRgb(255,241,204):Color.FromRgb(255,244,249));
  bubble.BorderBrush=new SolidColorBrush(daming?Color.FromRgb(219,194,141):Color.FromRgb(236,203,218));
  bubble.BorderThickness=new Thickness(.8);
  var content=new StackPanel();
  content.Children.Add(new TextBlock {Text=message.Name,FontSize=11,FontWeight=FontWeights.SemiBold,
      Foreground=new SolidColorBrush(daming?Color.FromRgb(139,107,48):Color.FromRgb(193,104,144)),Margin=new Thickness(0,0,0,4)});
  content.Children.Add(MessageText(message.Text,false));bubble.Child=content;
  bubble.Tag=message.Speaker;
 }
 internal Border AddCharacterMessage(CharacterBubble message)
 {
  var bubble=new Border {CornerRadius=new CornerRadius(12),Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,0,0,10),MaxWidth=410,HorizontalAlignment=HorizontalAlignment.Left};
  SetCharacterMessage(bubble,message);messages.Children.Add(bubble);ScrollToBottom();return bubble;
 }
 Border AddMessage(string role,string text,bool error)
 {
  if(role=="assistant"&&!error)return AddCharacterMessage(new CharacterBubble {Speaker=ChatSpeaker.Nuannuan,Text=text});
  bool user=role=="user";var bubble=new Border {Child=MessageText(text,error),Background=new SolidColorBrush(user?Color.FromRgb(247,219,232):Color.FromRgb(255,255,255)),CornerRadius=new CornerRadius(12),Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,0,0,10),MaxWidth=410,HorizontalAlignment=user?HorizontalAlignment.Right:HorizontalAlignment.Left};messages.Children.Add(bubble);ScrollToBottom();return bubble;
 }
 static TextBox MessageText(string text,bool error){return new TextBox {Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=new SolidColorBrush(error?Color.FromRgb(153,70,64):Color.FromRgb(65,52,60)),FontSize=13,Padding=new Thickness(0)};}
 void ScrollToBottom(){if(!closed)Dispatcher.BeginInvoke(new Action(delegate{if(!closed)scroll.ScrollToEnd();}));}
}
