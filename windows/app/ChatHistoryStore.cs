using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

// Display history is independent of the context shared with the selected model.
internal sealed class SavedChatMessage
{
 public string Role,Text,CreatedUtc;
 public bool InContext;
}
internal sealed class SavedChatHistory
{
 public int Version=1;
 public string Scope="";
 public List<SavedChatMessage> Messages=new List<SavedChatMessage>();
}
internal sealed class ChatHistoryStore
{
 readonly string path;
 bool writable=true,recovered;
 const int MaxBytes=64*1024*1024;
 static readonly byte[] Entropy=Encoding.UTF8.GetBytes("DesktopNuanMiao.ChatHistory.v1");
 public string Notice {get;private set;}
 public ChatHistoryStore(string file){path=file;}
 public ChatHistoryStore():this(Path.Combine(ChatFiles.DirectoryPath,"聊天记录.dat")){}
 static JavaScriptSerializer Serializer(){return new JavaScriptSerializer {MaxJsonLength=MaxBytes,RecursionLimit=32};}
 SavedChatHistory Read(string file)
 {
  if(new FileInfo(file).Length>MaxBytes)throw new IOException("聊天记录文件过大");
  byte[] data=ProtectedData.Unprotect(File.ReadAllBytes(file),Entropy,DataProtectionScope.CurrentUser);
  var result=Serializer().Deserialize<SavedChatHistory>(new UTF8Encoding(false,true).GetString(data));
  if(result==null||result.Version!=1||result.Messages==null||result.Scope==null||result.Messages.Any(m=>m==null||(m.Role!="user"&&m.Role!="assistant")||m.Text==null||m.CreatedUtc==null))throw new IOException("聊天记录格式无效");
  return result;
 }
 public SavedChatHistory Load()
 {
  Notice=null;
  if(!File.Exists(path)&&!File.Exists(path+".bak"))return new SavedChatHistory();
  try{return Read(path);}catch(Exception){}
  try{var result=Read(path+".bak");recovered=true;Notice="聊天记录已从备份恢复。";return result;}catch(Exception){}
  writable=false;Notice="无法读取本机聊天记录，原文件已保留；暂时无法保存新消息。";
  return new SavedChatHistory();
 }
 public void Save(SavedChatHistory history)
 {
  if(!writable)throw new IOException("原聊天记录无法读取，请先备份并检查记录文件。");
  string json=Serializer().Serialize(history);byte[] plain=Encoding.UTF8.GetBytes(json);
  if(plain.Length>MaxBytes-1024)throw new IOException("聊天记录空间已达上限，原记录已保留。");
  byte[] data=ProtectedData.Protect(plain,Entropy,DataProtectionScope.CurrentUser);
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try
  {
   using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(data,0,data.Length);stream.Flush(true);}
   if(File.Exists(path))
   {
    // Preserve the good backup when replacing a damaged primary after recovery.
    string backup=recovered?path+".unreadable-"+Guid.NewGuid().ToString("N"):path+".bak";
    File.Replace(temporary,path,backup);
   }
   else File.Move(temporary,path);
   recovered=false;
  }
  finally{if(File.Exists(temporary))File.Delete(temporary);}
 }
 public static string ScopeFor(ChatConnection connection)
 {
  return ChatFiles.Hash((connection.Endpoint??"").Trim().TrimEnd('/')+"\n"+(connection.Protocol??"")+"\n"+(connection.Model??""));
 }
 public static bool SelectContext(SavedChatHistory archive,ChatConnection connection)
 {
  string scope=ScopeFor(connection);if(archive.Scope==scope)return false;
  foreach(var message in archive.Messages)message.InContext=false;
  archive.Scope=scope;return true;
 }
 public static SavedChatMessage Append(SavedChatHistory archive,string role,string text,bool context)
 {
  var message=new SavedChatMessage {Role=role,Text=text,InContext=context,CreatedUtc=DateTime.UtcNow.ToString("o")};archive.Messages.Add(message);return message;
 }
 public static List<ChatTurn> Context(SavedChatHistory archive)
 {
  return archive.Messages.Where(m=>m.InContext).Select(m=>new ChatTurn(m.Role,m.Text)).ToList();
 }
}
