using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Win32;
internal sealed class InstallRollback : IDisposable {
 private readonly string backup=Path.Combine(Path.GetTempPath(),"DeskWarmRollback-"+Guid.NewGuid().ToString("N"));
 private readonly Dictionary<string,string> files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 private readonly Dictionary<string,object> registry=new Dictionary<string,object>();
 private readonly Dictionary<string,RegistryValueKind> kinds=new Dictionary<string,RegistryValueKind>();
 private readonly List<string> newFolders=new List<string>();
 private readonly string keyName; private bool committed,existed;
 public InstallRollback(string folder,string oldFolder,string key) {
 keyName=key;Directory.CreateDirectory(backup);
 using(var reg=Registry.CurrentUser.OpenSubKey(key)){existed=reg!=null;if(reg!=null)foreach(string name in reg.GetValueNames()){registry[name]=reg.GetValue(name);kinds[name]=reg.GetValueKind(name);}}
 foreach(string dir in new[]{folder,oldFolder}) {if(String.IsNullOrWhiteSpace(dir))continue;
 if(!Directory.Exists(dir))newFolders.Add(dir);if(!Directory.Exists(Path.Combine(dir,"Fonts")))newFolders.Add(Path.Combine(dir,"Fonts"));
 foreach(string relative in new[]{"键盘小黑猫.exe","键盘小黑猫.exe.new","卸载桌面暖喵.exe","卸载键盘小黑猫.exe","Fonts/GongFanLeTao.ttf","Fonts/CutePanda.ttf","Fonts/SourceHanSansCN-Medium.otf"})Remember(Path.Combine(dir,relative)); }
 foreach(string dir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Programs),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)})foreach(string name in new[]{"桌面暖喵.lnk","键盘小黑猫.lnk"})Remember(Path.Combine(dir,name));
 }
 private void Remember(string path){if(files.ContainsKey(path))return;string copy=null;if(File.Exists(path)){copy=Path.Combine(backup,files.Count.ToString());File.Copy(path,copy);}files[path]=copy;}
 public void Commit(){committed=true;}
 public void Dispose(){
 if(!committed){
 var errors=new List<string>();
 foreach(var pair in files)try{if(pair.Value==null){if(File.Exists(pair.Key))File.Delete(pair.Key);}else{Directory.CreateDirectory(Path.GetDirectoryName(pair.Key));File.Copy(pair.Value,pair.Key,true);}}catch(Exception e){errors.Add(e.Message);}
 try{Registry.CurrentUser.DeleteSubKeyTree(keyName,false);if(existed)using(var key=Registry.CurrentUser.CreateSubKey(keyName))foreach(var pair in registry)key.SetValue(pair.Key,pair.Value,kinds[pair.Key]);}catch(Exception e){errors.Add(e.Message);}
 for(int i=newFolders.Count-1;i>=0;i--)try{if(Directory.Exists(newFolders[i])&&Directory.GetFileSystemEntries(newFolders[i]).Length==0)Directory.Delete(newFolders[i]);}catch{}
 if(errors.Count>0)throw new IOException("恢复旧版本未能完成，备份保留在 "+backup+"："+String.Join("；",errors.ToArray()));
 }
 // Keep rollback backup if restoration failed; otherwise remove only this transaction's files.
 try { foreach(string file in Directory.GetFiles(backup))File.Delete(file);Directory.Delete(backup); } catch(IOException) { } catch(UnauthorizedAccessException) { }
 }
}
