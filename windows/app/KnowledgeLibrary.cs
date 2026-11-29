using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
internal sealed class KnowledgePage {public string Url,Title,Text,FetchedUtc;}
internal sealed class KnowledgeHit {public string Title,Url,Text,FetchedUtc;public double Score;}
internal sealed class KnowledgeSearch
{
 public readonly List<KnowledgeHit> Hits=new List<KnowledgeHit>();public string Note;
 public string Evidence(){var b=new StringBuilder();for(int i=0;i<Hits.Count;i++){var h=Hits[i];b.AppendLine("["+(i+1)+"] "+h.Title+"\n来源："+h.Url+"；缓存时间："+h.FetchedUtc+"\n"+h.Text+"\n");}return b.ToString();}
}
internal static class KnowledgeLibrary
{
 const int MaxPages=32,MaxBytes=2*1024*1024;
 static KnowledgeLibrary(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
 static readonly HttpClient web=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false}) {Timeout=TimeSpan.FromSeconds(12)};
 static readonly SemaphoreSlim syncGate=new SemaphoreSlim(1,1);
 static readonly HashSet<string> prepared=new HashSet<string>();
 static string CachePath(string url){return Path.Combine(ChatFiles.DirectoryPath,"WebCache",ChatFiles.Hash(url)+".json");}
 internal static string Normalize(string text)
 {
  Uri uri;if(!Uri.TryCreate(text,UriKind.Absolute,out uri)||uri.Scheme!="https"||!String.IsNullOrEmpty(uri.UserInfo)||!uri.IsDefaultPort)return null;
  IPAddress ip;if(uri.HostNameType!=UriHostNameType.Dns||IPAddress.TryParse(uri.Host,out ip)||uri.IsLoopback||uri.Host.EndsWith(".local",StringComparison.OrdinalIgnoreCase)||uri.Host.IndexOf('.')<0)return null;
  return new UriBuilder(uri){Fragment=""}.Uri.AbsoluteUri.TrimEnd('/');
 }
 internal static List<string> Links(string manifest)
 {
  var links=new List<string>();foreach(Match m in Regex.Matches(manifest??"",@"https?://[^\s<>""'，。；（）]+")){string url=Normalize(m.Value.TrimEnd('.',',',')',']',';'));if(url!=null&&!links.Contains(url))links.Add(url);}
  if(links.Count>MaxPages)throw new InvalidOperationException("资料库最多支持 32 个指定网页，请精简链接。");return links;
 }
 static bool PublicAddress(IPAddress ip)
 {
  if(IPAddress.IsLoopback(ip))return false;if(ip.IsIPv4MappedToIPv6)return PublicAddress(ip.MapToIPv4());byte[] b=ip.GetAddressBytes();
  if(ip.AddressFamily==AddressFamily.InterNetwork)return !(b[0]==0||b[0]==10||b[0]==127||b[0]>=224||b[0]==169&&b[1]==254||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==192&&b[1]==168||b[0]==100&&b[1]>=64&&b[1]<=127);
  return !ip.IsIPv6LinkLocal&&!ip.IsIPv6Multicast&&!ip.IsIPv6SiteLocal&&b[0]>=0x20&&b[0]<=0x3f;
 }
 internal static bool AllowedRedirect(string next,HashSet<string> allowed){string url=Normalize(next);return url!=null&&allowed.Contains(url);}
 static async Task<KnowledgePage> Fetch(string source,HashSet<string> allowed,CancellationToken cancel)
 {
  string current=source;using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
   timeout.CancelAfter(TimeSpan.FromSeconds(15));
   for(int hop=0;hop<4;hop++){
    var uri=new Uri(current);var addresses=await Dns.GetHostAddressesAsync(uri.DnsSafeHost).ConfigureAwait(false);
    if(addresses.Length==0||addresses.Any(ip=>!PublicAddress(ip)))throw new IOException("不是可读取的公网资料地址。");
    using(var request=new HttpRequestMessage(HttpMethod.Get,current)){
     request.Headers.UserAgent.ParseAdd("DeskWarm/1.8 KnowledgeReader");
     using(var response=await web.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)){
      int status=(int)response.StatusCode;
      if(status>=300&&status<400){Uri next=response.Headers.Location;if(next==null)throw new IOException("缺少重定向地址。");if(!next.IsAbsoluteUri)next=new Uri(uri,next);if(!AllowedRedirect(next.AbsoluteUri,allowed))throw new IOException("重定向目标不在指定资料库，未继续读取。");current=next.AbsoluteUri;continue;}
      if(!response.IsSuccessStatusCode)throw new IOException("网页返回 HTTP "+status);
      string media=response.Content.Headers.ContentType==null?"":response.Content.Headers.ContentType.MediaType;
      if(media!=""&&!media.StartsWith("text/")&&media!="application/xhtml+xml"&&media!="application/json")throw new IOException("仅支持文字网页。");
      if(response.Content.Headers.ContentLength>MaxBytes)throw new IOException("网页超过 2 MB。");
      using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))using(var memory=new MemoryStream()){
       byte[] buffer=new byte[8192];int count;while((count=await input.ReadAsync(buffer,0,buffer.Length,timeout.Token).ConfigureAwait(false))>0){if(memory.Length+count>MaxBytes)throw new IOException("网页超过 2 MB。");memory.Write(buffer,0,count);}
       string raw=Encoding.UTF8.GetString(memory.ToArray());string title=WebUtility.HtmlDecode(Regex.Match(raw,@"<title[^>]*>([\s\S]*?)</title>",RegexOptions.IgnoreCase).Groups[1].Value).Trim();
       string text=media.Contains("html")||raw.IndexOf("<html",StringComparison.OrdinalIgnoreCase)>=0?PlainHtml(raw):raw;
       if(text.Length<80)throw new IOException("未读到足够正文，可能需要登录或脚本加载。");
       return new KnowledgePage {Url=source,Title=String.IsNullOrWhiteSpace(title)?uri.Host:title,Text=text.Substring(0,Math.Min(text.Length,120000)),FetchedUtc=DateTime.UtcNow.ToString("o")};
      }
     }
    }
   }
  }
  throw new IOException("重定向次数过多。");
 }
 internal static string PlainHtml(string html)
 {
  string text=Regex.Replace(html,@"<(script|style|noscript|svg|nav|footer|header)\b[^>]*>[\s\S]*?</\1\s*>"," ",RegexOptions.IgnoreCase);
  text=Regex.Replace(text,@"</?(p|div|section|article|li|h[1-6]|br|tr)\b[^>]*>","\n",RegexOptions.IgnoreCase);
  text=WebUtility.HtmlDecode(Regex.Replace(text,@"<[^>]+>"," "));text=Regex.Replace(text,@"[ \t\r\f]+"," ");return Regex.Replace(text,@"\n\s*\n+","\n\n").Trim();
 }
 public static async Task<string> SyncAsync(string manifest,CancellationToken cancel,IProgress<string> progress=null,bool missingOnly=false)
 {
  var links=Links(manifest);var allowed=new HashSet<string>(links,StringComparer.Ordinal);var results=new string[links.Count];
  await syncGate.WaitAsync(cancel).ConfigureAwait(false);
  try{
   using(var slots=new SemaphoreSlim(4)){
    var tasks=links.Select(async (url,index)=>{
     await slots.WaitAsync(cancel).ConfigureAwait(false);
     try{if(missingOnly&&ReadPage(url)!=null){results[index]="保留已有缓存："+url;return;}if(progress!=null)progress.Report("正在读取指定资料 "+(index+1)+" / "+links.Count);var page=await Fetch(url,allowed,cancel).ConfigureAwait(false);ChatFiles.Write(CachePath(url),new JavaScriptSerializer {MaxJsonLength=4*MaxBytes}.Serialize(page));results[index]="已更新："+url;}
     catch(OperationCanceledException){if(cancel.IsCancellationRequested)throw;results[index]="读取超时（保留原缓存）："+url;}
     catch(Exception e){results[index]="未更新："+url+" — "+e.GetBaseException().Message;}
     finally{slots.Release();}
    }).ToArray();await Task.WhenAll(tasks).ConfigureAwait(false);
   }
   prepared.Add(ChatFiles.Hash(manifest));return links.Count==0?"没有网页链接，将检索 TXT 内的本地文字。":String.Join(Environment.NewLine,results);
  }finally{syncGate.Release();}
 }
 static KnowledgePage ReadPage(string url)
 {
  try{string path=CachePath(url);if(!File.Exists(path)||new FileInfo(path).Length>2*MaxBytes)return null;var page=new JavaScriptSerializer {MaxJsonLength=4*MaxBytes}.Deserialize<KnowledgePage>(File.ReadAllText(path,Encoding.UTF8));return page!=null&&page.Url==url?page:null;}
  catch(IOException){return null;}catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
 }
 public static async Task<KnowledgeSearch> SearchAsync(string query,string manifest,CancellationToken cancel)
 {
  var links=Links(manifest);string hash=ChatFiles.Hash(manifest);bool needsSync;
  await syncGate.WaitAsync(cancel).ConfigureAwait(false);try{needsSync=!prepared.Contains(hash)&&links.Any(url=>ReadPage(url)==null);}finally{syncGate.Release();}
  if(needsSync)await SyncAsync(manifest,cancel,null,true).ConfigureAwait(false);cancel.ThrowIfCancellationRequested();
  var pages=links.Select(ReadPage).Where(page=>page!=null).ToList();pages.Insert(0,new KnowledgePage {Title="本地设定资料",Url="限定资料库.txt",Text=Regex.Replace(manifest,@"https?://\S+",""),FetchedUtc="本地文件"});
  var result=Search(query,pages);int cached=pages.Count-1;result.Note="已检索本地文字及 "+cached+" / "+links.Count+" 个指定网页缓存，命中 "+result.Hits.Count+" 段。";
  if(cached<links.Count)result.Note+=" 部分网页未读取成功，可在资料库设置查看更新结果。";return result;
 }
 static IEnumerable<string> Chunks(string text)
 {
  text=(text??"").Replace("\r","");for(int start=0;start<text.Length;start+=550){int n=Math.Min(700,text.Length-start);string part=text.Substring(start,n).Trim();if(part.Length>=12)yield return part;if(start+n>=text.Length)break;}
 }
 static HashSet<string> Terms(string text)
 {
  var terms=new HashSet<string>();foreach(Match word in Regex.Matches((text??"").ToLowerInvariant(),@"[a-z0-9]{2,}|[\u3400-\u9fff]+")){
   string value=word.Value;if(value[0]<0x3400)terms.Add(value);else if(value.Length==1)terms.Add(value);else for(int i=0;i<value.Length-1;i++)terms.Add(value.Substring(i,2));
  }return terms;
 }
 internal static KnowledgeSearch Search(string query,IEnumerable<KnowledgePage> pages)
 {
  var terms=Terms(query);var candidates=new List<KnowledgeHit>();
  foreach(var page in pages)foreach(string chunk in Chunks(page.Text)){var words=Terms(page.Title+" "+chunk);double score=terms.Count(term=>words.Contains(term));if(score>=1)candidates.Add(new KnowledgeHit {Title=page.Title,Url=page.Url,Text=chunk,FetchedUtc=page.FetchedUtc,Score=score/Math.Sqrt(Math.Max(1,words.Count))});}
  var result=new KnowledgeSearch();foreach(var hit in candidates.OrderByDescending(hit=>hit.Score)){if(result.Hits.Count>=6)break;if(result.Hits.Count(h=>h.Url==hit.Url)>=3)continue;result.Hits.Add(hit);}return result;
 }
}
