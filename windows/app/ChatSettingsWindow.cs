using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

internal sealed class ChatSettingsWindow : Window
{
    readonly Preferences settings;
    readonly ComboBox provider=new ComboBox(),protocol=new ComboBox();
    readonly TextBox endpoint=new TextBox(),model=new TextBox(),role=Editor(),library=Editor();
    readonly PasswordBox key=new PasswordBox();
    readonly CheckBox useKnowledge=new CheckBox {Content="聊天时自动检索限定资料库",Margin=new Thickness(0,0,0,10)};
    readonly TextBlock keyStatus=new TextBlock(),status=new TextBlock {TextWrapping=TextWrapping.Wrap};
    readonly TextBox syncReport=Editor();
    CancellationTokenSource syncing;
    bool closed;
    public ChatSettingsWindow(Preferences preferences)
    {
        ChatFiles.EnsureDefaults();settings=preferences;FontFamily=AppFonts.Body;
        Title="聊天设置 · 模型 / 角色卡 / 资料库";Width=680;Height=740;MinWidth=580;MinHeight=590;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=new SolidColorBrush(Color.FromRgb(255,246,249));
        var root=new DockPanel {Margin=new Thickness(20)};
        var bottom=new StackPanel {Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(bottom,Dock.Bottom);
        bottom.Children.Add(status);var actions=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var save=Button("保存设置",delegate{SaveSettings();});save.IsDefault=false;actions.Children.Add(save);bottom.Children.Add(actions);root.Children.Add(bottom);
        var tabs=new TabControl();root.Children.Add(tabs);
        var connection=new StackPanel {Margin=new Thickness(18)};
        connection.Children.Add(Note("填写你自己的 API 密钥和模型。消息、角色卡及命中的资料片段会发送到下方接口；键盘统计不会发送。用量由你的模型服务账户承担。"));
        AddField(connection,"模型服务",provider);
        foreach(string name in new[]{"OpenAI","DeepSeek","Gemini","自定义兼容接口"})provider.Items.Add(name);
        AddField(connection,"完整 API 地址（包含 /responses 或 /chat/completions）",endpoint);
        AddField(connection,"接口协议",protocol);protocol.Items.Add("Chat Completions（兼容接口）");protocol.Items.Add("Responses");
        AddField(connection,"模型名称（按服务商提供的名称填写）",model);
        AddField(connection,"API 密钥（留空保留当前地址已保存的密钥）",key);connection.Children.Add(keyStatus);
        connection.Children.Add(Button("删除此地址的本机密钥",delegate{
            try{OpenAIKeyStore.Delete(CurrentConnection());key.Clear();UpdateKeyStatus();}catch(Exception error){status.Text=error.Message;}
        }));
        connection.Children.Add(Note("密钥在本机使用 Windows 加密保存，并按完整 API 地址隔离。更换服务后需填写该服务的密钥。本机模型可填写 localhost HTTP 地址。"));
        tabs.Items.Add(new TabItem {Header="模型连接",Content=new ScrollViewer {Content=connection,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});
        var persona=new DockPanel {Margin=new Thickness(18)};
        var roleHeader=new StackPanel();DockPanel.SetDock(roleHeader,Dock.Top);persona.Children.Add(roleHeader);
        roleHeader.Children.Add(Note("角色卡决定暖暖的身份和说话方式，与模型配置、参考资料分别保存。修改后点击“保存设置”。"));
        var roleButtons=new StackPanel {Orientation=Orientation.Horizontal};roleButtons.Children.Add(Button("导入角色卡 TXT",delegate{Import(role,24000);}));
        roleButtons.Children.Add(Button("恢复内置角色卡",delegate{role.Text=ChatFiles.DefaultText("nuannuan-role.txt");}));roleHeader.Children.Add(roleButtons);
        role.Text=ChatFiles.ReadRole();persona.Children.Add(role);tabs.Items.Add(new TabItem {Header="暖暖角色卡",Content=persona});
        var knowledge=new DockPanel {Margin=new Thickness(18)};
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);knowledge.Children.Add(head);
        useKnowledge.IsChecked=settings.ChatKnowledgeEnabled;head.Children.Add(useKnowledge);
        head.Children.Add(Note("TXT 可写本地资料和 HTTPS 链接（最多 32 个）。仅读取列出的网页，不扩展链接；需要指南的具体章节时，请把章节链接也加进来。首次聊天会补读缺失的网页缓存，之后在此手动更新。"));
        var tools=new StackPanel {Orientation=Orientation.Horizontal};tools.Children.Add(Button("导入资料库 TXT",delegate{Import(library,150000);}));
        tools.Children.Add(Button("保存并更新网页资料",async delegate{await UpdateLibrary();}));tools.Children.Add(Button("停止更新",delegate{if(syncing!=null)syncing.Cancel();}));head.Children.Add(tools);
        var reportBox=new Expander {Header="网页更新结果",IsExpanded=false,Height=140,Margin=new Thickness(0,8,0,0),Content=syncReport};syncReport.IsReadOnly=true;syncReport.Text="尚未在此窗口更新。无法读取的网页会明确列出；旧缓存会保留。";DockPanel.SetDock(reportBox,Dock.Bottom);knowledge.Children.Add(reportBox);
        library.Text=ChatFiles.ReadLibrary();knowledge.Children.Add(library);tabs.Items.Add(new TabItem {Header="限定资料库",Content=knowledge});
        Content=root;
        provider.SelectedItem=provider.Items.Contains(settings.ChatProvider)?settings.ChatProvider:"自定义兼容接口";
        endpoint.Text=settings.ChatEndpoint;model.Text=settings.ChatModel;protocol.SelectedIndex=settings.ChatProtocol=="Responses"?1:0;
        provider.SelectionChanged+=delegate{
            string name=Convert.ToString(provider.SelectedItem);key.Clear();
            if(name=="OpenAI"){endpoint.Text="https://api.openai.com/v1/responses";model.Text="gpt-6.2-astra";protocol.SelectedIndex=1;}
            else if(name=="DeepSeek"){endpoint.Text="https://api.deepseek.com/chat/completions";model.Text="deepseek-v4-pro";protocol.SelectedIndex=0;}
            else if(name=="Gemini"){endpoint.Text="https://generativelanguage.googleapis.com/v1beta/openai/chat/completions";model.Text="gemini-4-hydrogen";protocol.SelectedIndex=0;}
            UpdateKeyStatus();
        };
        endpoint.TextChanged+=delegate{key.Clear();UpdateKeyStatus();};model.TextChanged+=delegate{UpdateKeyStatus();};protocol.SelectionChanged+=delegate{UpdateKeyStatus();};UpdateKeyStatus();
        Closed+=delegate{closed=true;if(syncing!=null)syncing.Cancel();};
    }
    static TextBox Editor(){return new TextBox {AcceptsReturn=true,AcceptsTab=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(9),MinHeight=100};}
    static TextBlock Note(string text){return new TextBlock {Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12),Foreground=new SolidColorBrush(Color.FromRgb(105,75,88)),LineHeight=21};}
    static Button Button(string text,RoutedEventHandler action){var b=new Button {Content=text,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,5,8,5)};b.Click+=action;return b;}
    static void AddField(Panel panel,string title,Control control){panel.Children.Add(new TextBlock {Text=title,Margin=new Thickness(0,10,0,5)});control.MinHeight=30;panel.Children.Add(control);}
    void Import(TextBox editor,int limit)
    {
        var picker=new OpenFileDialog {Filter="UTF-8 文本文件 (*.txt)|*.txt",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        try{editor.Text=ChatFiles.ReadLimited(picker.FileName,limit);}catch(Exception error){status.Text=error.Message;}
    }
    ChatConnection CurrentConnection(){return new ChatConnection {Provider=Convert.ToString(provider.SelectedItem),Endpoint=endpoint.Text.Trim(),Model=model.Text.Trim(),Protocol=protocol.SelectedIndex==1?"Responses":"ChatCompletions"};}
    void UpdateKeyStatus()
    {
        try{var c=CurrentConnection();keyStatus.Text=OpenAIKeyStore.IsConfigured(c)?"此地址已保存密钥（或由 OpenAI 环境变量提供）。":"此地址尚未配置密钥。";}
        catch{keyStatus.Text="请先填写完整接口地址和模型名称。";}
    }
    async System.Threading.Tasks.Task UpdateLibrary()
    {
        if(syncing!=null){status.Text="资料正在更新，请等待或停止更新。";return;}
        try
        {
            KnowledgeLibrary.Links(library.Text);ChatFiles.Write(ChatFiles.LibraryPath,library.Text);
            syncing=new CancellationTokenSource();status.Text="正在读取指定网页…";
            string report=await KnowledgeLibrary.SyncAsync(library.Text,syncing.Token,new Progress<string>(text=>{if(!closed)status.Text=text;}));
            if(!closed){syncReport.Text=report;status.Text="更新完成，详细结果见“网页更新结果”。";}
        }
        catch(OperationCanceledException){if(!closed)status.Text="已停止更新，已完成的缓存会保留。";}
        catch(Exception error){if(!closed)status.Text="更新未完成："+error.Message;}
        finally{if(syncing!=null){syncing.Dispose();syncing=null;}}
    }
    void SaveSettings()
    {
        if(syncing!=null){status.Text="请先等待网页更新完成，或点击停止更新。";return;}
        try
        {
            var c=CurrentConnection();c.Validate();KnowledgeLibrary.Links(library.Text);
            if(String.IsNullOrWhiteSpace(role.Text)||role.Text.Length>24000)throw new InvalidOperationException("角色卡不能为空且不能超过 24000 字。");
            if(library.Text.Length>150000)throw new InvalidOperationException("资料库文本不能超过 150000 字。");
            ChatFiles.Write(ChatFiles.RolePath,role.Text);ChatFiles.Write(ChatFiles.LibraryPath,library.Text);
            if(!String.IsNullOrWhiteSpace(key.Password))OpenAIKeyStore.Save(c,key.Password);
            settings.ChatProvider=c.Provider;settings.ChatEndpoint=c.Endpoint;settings.ChatProtocol=c.Protocol;settings.ChatModel=c.Model;settings.ChatKnowledgeEnabled=useKnowledge.IsChecked==true;
            settings.Save();DialogResult=true;
        }
        catch(Exception error){status.Text="保存失败："+error.Message;}
    }
}
