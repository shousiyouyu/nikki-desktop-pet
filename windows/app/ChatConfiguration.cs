using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Security.Cryptography;

internal static class ChatFiles
{
    public static readonly string DirectoryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeycatDesktop","Chat");
    public static string RolePath {get{return Path.Combine(DirectoryPath,"暖暖角色卡.txt");}}
    public static string LibraryPath {get{return Path.Combine(DirectoryPath,"限定资料库.txt");}}
    public static string DefaultText(string resource)
    {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("KeycatDesktop.Assets."+resource))
        {
            if(stream==null)throw new IOException("缺少聊天初始资料："+resource);
            using(var reader=new StreamReader(stream,Encoding.UTF8,true))return reader.ReadToEnd();
        }
    }
    public static void EnsureDefaults()
    {
        Directory.CreateDirectory(DirectoryPath);
        if(!File.Exists(RolePath))Write(RolePath,DefaultText("nuannuan-role.txt"));
        if(!File.Exists(LibraryPath))Write(LibraryPath,DefaultText("nuannuan-library.txt"));
    }
    public static string ReadRole(){EnsureDefaults();return ReadLimited(RolePath,24000);}
    public static string ReadLibrary(){EnsureDefaults();return ReadLimited(LibraryPath,150000);}
    public static string ReadLimited(string path,int limit)
    {
        if(new FileInfo(path).Length>limit*4L)throw new IOException("文件过大，请精简后导入。");
        string text=File.ReadAllText(path,Encoding.UTF8);
        if(text.Length>limit)throw new IOException("文件内容过长，请精简后导入。");
        return text;
    }
    public static void Write(string path,string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,text,new UTF8Encoding(true));
            if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static string Hash(string text)
    {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();
    }
}

internal sealed class ChatConnection
{
    public string Provider,Endpoint,Protocol,Model;
    public static ChatConnection From(Preferences preferences)
    {
        return new ChatConnection {Provider=preferences.ChatProvider,Endpoint=preferences.ChatEndpoint,Protocol=preferences.ChatProtocol,Model=preferences.ChatModel};
    }
    public Uri Validate()
    {
        Uri uri;
        if(!Uri.TryCreate((Endpoint??"").Trim(),UriKind.Absolute,out uri)||!String.IsNullOrEmpty(uri.UserInfo)||!String.IsNullOrEmpty(uri.Query)||!String.IsNullOrEmpty(uri.Fragment))
            throw new InvalidOperationException("请填写完整的 API 请求地址，不要在地址中填写密钥或查询参数。");
        if(uri.Scheme!="https" && !(uri.Scheme=="http" && uri.IsLoopback))throw new InvalidOperationException("API 地址需使用 HTTPS；本机模型可使用 localhost 的 HTTP 地址。");
        if(Protocol!="Responses" && Protocol!="ChatCompletions")throw new InvalidOperationException("请选择支持的接口协议。");
        if(String.IsNullOrWhiteSpace(Model)||Model.Length>160)throw new InvalidOperationException("请填写模型名称。");
        return uri;
    }
    public string Scope {get{return Validate().AbsoluteUri.TrimEnd('/');}}
    public string Label {get{return Provider+" · "+Model;}}
}
