using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Diagnostics;

namespace LinkDrop {
 public class Item {
  public string id {get;set;} public string name {get;set;} public string kind {get;set;} public string from {get;set;}
  public string text {get;set;} public string time {get;set;} public long size {get;set;} public string path {get;set;}
  public string session {get;set;} public string mime {get;set;}
 }
 public sealed class HttpError : Exception { public int Code; public HttpError(int c,string m):base(m){Code=c;} }
 public sealed class Server : IDisposable {
  readonly object sync=new object(); readonly TcpListener listener; readonly Semaphore slots=new Semaphore(12,12);
  readonly JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=16*1024*1024};
  readonly string root,historyPath,configPath; readonly List<Item> items=new List<Item>();
  public readonly string Desktop=Token(); string pair=Token(),pending="",mobile="",session="",device=""; DateTime expires;
  string nextSession="", nextDevice="";
  internal DateTime lastSeen=DateTime.MinValue;
  bool Online { get { return mobile!="" && (DateTime.UtcNow-lastSeen).TotalSeconds < 15; } }
  // 持久标识只用来选择历史记录，不能用于授权。
  static string HistoryId(string secret){
   if(!System.Text.RegularExpressions.Regex.IsMatch(secret,@"^[a-f0-9]{64}$"))return Token();
   using(var hash=SHA256.Create())return "browser-"+Convert.ToBase64String(hash.ComputeHash(Encoding.ASCII.GetBytes(secret)));
  }
  volatile bool stopped; public readonly int Port; public string Folder {get;private set;} readonly bool localOnly;
  public Server(string dataRoot, bool test, bool offline=false) {
   localOnly=test; root=dataRoot; Directory.CreateDirectory(root); historyPath=Path.Combine(root,"history.json"); configPath=Path.Combine(root,"folder.txt");
   Folder=test?Path.Combine(root,"files"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads","LinkDrop");
   try {if(File.Exists(configPath)) Folder=File.ReadAllText(configPath).Trim();}catch{}
   Directory.CreateDirectory(Folder);
   try {if(File.Exists(historyPath)) items.AddRange(json.Deserialize<List<Item>>(File.ReadAllText(historyPath)));}catch{}
   if(offline){Port=18765;return;} // 同一 IP 和端口下，手机浏览器才能找回持久化的数据。
   string portFile=Path.Combine(root,"port.txt");
   int preferred=0;
   try{if(!test && File.Exists(portFile))int.TryParse(File.ReadAllText(portFile),out preferred);}catch(IOException){}
   if(preferred<1024||preferred>65535)preferred=0;
   listener=new TcpListener(test?IPAddress.Loopback:IPAddress.Any,preferred);
   try{listener.Start(32);}catch(SocketException){listener.Stop();listener=new TcpListener(test?IPAddress.Loopback:IPAddress.Any,0);listener.Start(32);}
   Port=((IPEndPoint)listener.LocalEndpoint).Port;
   if(!test)try{File.WriteAllText(portFile,Port.ToString());}catch(IOException){}
   new Thread(Listen){IsBackground=true}.Start();
  }
  public static string Token(){byte[] b=new byte[18];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);return Convert.ToBase64String(b).Replace("+","-").Replace("/","_").TrimEnd('=');}
  public string PCUrl {get{return "http://127.0.0.1:"+Port+"/#desktop="+Desktop;}}
  public List<string> Addresses() {
   if(localOnly)return new List<string>{"127.0.0.1"}; var list=new List<string>();
   foreach(var n in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).OrderByDescending(n=>n.GetIPProperties().GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork))) {
    foreach(var a in n.GetIPProperties().UnicastAddresses.Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork && Private(a.Address))) {string s=a.Address.ToString();if(!list.Contains(s))list.Add(s);}
   }
   if(list.Count==0)list.Add("127.0.0.1");return list;
  }
  static bool Private(IPAddress ip){if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;byte[] b=ip.GetAddressBytes();return b[0]==127||b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==169&&b[1]==254||b[0]==100&&b[1]>=64&&b[1]<=127;}
  public string PairUrl(string ip){lock(sync)return "http://"+ip+":"+Port+"/#pair="+pair;}
  public void SetFolder(string dir){Directory.CreateDirectory(dir);lock(sync){File.WriteAllText(configPath,dir);Folder=dir;}}
  void Listen(){while(!stopped){try{var c=listener.AcceptTcpClient();if(!slots.WaitOne(0)){c.Close();continue;}ThreadPool.QueueUserWorkItem(_=>{try{Handle(c);}finally{c.Close();slots.Release();}});}catch{if(stopped)return;}}}
  public void Dispose(){stopped=true;if(listener!=null)listener.Stop();}
  static string ReadLine(Stream s,int max){var b=new List<byte>();while(b.Count<max){int v=s.ReadByte();if(v<0)throw new IOException("Connection closed");if(v==10)return Encoding.ASCII.GetString(b.ToArray()).TrimEnd('\r');b.Add((byte)v);}throw new HttpError(431,"请求头太长");}
  static byte[] ReadBody(Stream s,long len,int max){if(len<0||len>max)throw new HttpError(413,"内容过大");byte[] b=new byte[(int)len];int p=0;while(p<b.Length){int n=s.Read(b,p,b.Length-p);if(n==0)throw new IOException("Incomplete body");p+=n;}return b;}
  string Serialize(object o){lock(sync)return json.Serialize(o);}
  Dictionary<string,object> Body(Stream s,long len){try{string raw=Encoding.UTF8.GetString(ReadBody(s,len,512*1024));lock(sync)return json.Deserialize<Dictionary<string,object>>(raw);}catch(HttpError){throw;}catch{throw new HttpError(400,"无效请求");}}
  static string Val(Dictionary<string,object> d,string k){object o;return d!=null&&d.TryGetValue(k,out o)&&o!=null?Convert.ToString(o):"";}
  static string Header(Dictionary<string,string> d,string k){string v;return d.TryGetValue(k,out v)?v:"";}
  static string Query(Uri uri,string key){foreach(var p in uri.Query.TrimStart('?').Split('&')){var z=p.Split(new[]{'='},2);if(z.Length==2&&z[0]==key)return Uri.UnescapeDataString(z[1]);}return "";}
  static void Head(Stream s,int code,string mime,long len,string extra=""){string h="HTTP/1.1 "+code+" "+(code==200?"OK":code==201?"Created":"Error")+"\r\nContent-Type: "+mime+"\r\nContent-Length: "+len+"\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\nContent-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\n"+extra+"\r\n";var b=Encoding.ASCII.GetBytes(h);s.Write(b,0,b.Length);}
  static void Send(Stream s,int code,string mime,byte[] b){Head(s,code,mime,b.Length);s.Write(b,0,b.Length);}
  void Reply(Stream s,object o,int code=200){Send(s,code,"application/json; charset=utf-8",Encoding.UTF8.GetBytes(Serialize(o)));}
  void Asset(Stream s,string name,string mime){using(var r=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){if(r==null)throw new HttpError(404,"未找到");using(var m=new MemoryStream()){r.CopyTo(m);Send(s,200,mime,m.ToArray());}}}
  void Expire(){if(pending!=""&&DateTime.UtcNow>expires){pending="";nextDevice="";nextSession="";}}
  string Role(string token,IPAddress remote){lock(sync){Expire();if(token==Desktop&&IPAddress.IsLoopback(remote))return "pc";if(token!=""&&token==mobile)return "phone";if(token!=""&&token==pending)return "pending";return "";}}
  void Require(bool cond,int code,string msg){if(!cond)throw new HttpError(code,msg);}
  void Handle(TcpClient client){
   client.ReceiveTimeout=30000;client.SendTimeout=30000;var remote=((IPEndPoint)client.Client.RemoteEndPoint).Address;
   using(var s=client.GetStream())Process(s,remote); } public void Process(Stream s,IPAddress remote){try{
    Require(Private(remote),403,"仅允许局域网连接");
    string[] first=ReadLine(s,8192).Split(' ');Require(first.Length==3,400,"请求格式错误");string method=first[0];
    var h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);int total=0;
    while(true){string line=ReadLine(s,8192);if(line=="")break;total+=line.Length;Require(total<32768,431,"请求头太长");int i=line.IndexOf(':');Require(i>0,400,"请求头错误");string k=line.Substring(0,i).Trim();Require(!h.ContainsKey(k),400,"重复请求头");h[k]=line.Substring(i+1).Trim();}
    string host=Header(h,"Host");var hosts=Addresses().Concat(new[]{"127.0.0.1","localhost"}).Select(a=>a+":"+Port);
    Require(hosts.Any(a=>String.Equals(a,host,StringComparison.OrdinalIgnoreCase)),403,"不允许的访问地址");
    string origin=Header(h,"Origin");Require(origin==""||String.Equals(origin,"http://"+host,StringComparison.OrdinalIgnoreCase),403,"不允许跨站请求");
    Require(Header(h,"Transfer-Encoding")=="",400,"不支持分块请求");long len=0;string length=Header(h,"Content-Length");if(length!="")Require(long.TryParse(length,out len)&&len>=0,400,"文件长度无效");
    Uri u;Require(first[1].StartsWith("/")&&!first[1].StartsWith("//")&&Uri.TryCreate("http://"+host+first[1],UriKind.Absolute,out u),400,"无效路径");
    u=new Uri("http://"+host+first[1]);string p=u.AbsolutePath;
    if(method=="GET"&&p=="/"){Asset(s,"index.html","text/html; charset=utf-8");return;}
    if(method=="GET"&&p=="/app.js"){Asset(s,"app.js","application/javascript; charset=utf-8");return;}
    if(method=="GET"&&p=="/style.css"){Asset(s,"style.css","text/css; charset=utf-8");return;}
    if(method=="GET"&&p=="/favicon.ico"){Send(s,200,"image/x-icon",new byte[0]);return;}
    if(method=="POST"&&p=="/api/pair"){var b=Body(s,len);lock(sync){Expire();Require(Val(b,"pair")==pair,403,"二维码已失效，请重新扫码");Require(!Online&&pending=="",409,"已有设备在线或等待确认，请稍后重试");
     pending=Token();nextSession=HistoryId(Val(b,"historyKey"));
     nextDevice=Val(b,"device");if(nextDevice.Length>60)nextDevice=nextDevice.Substring(0,60);if(nextDevice=="")nextDevice="手机";expires=DateTime.UtcNow.AddMinutes(2);Reply(s,new{token=pending});}return;}
    string token=Header(h,"X-LinkDrop-Key");if(method=="GET"&&(p=="/api/qr"||p=="/api/file"))token=Query(u,"key");
    string role=Role(token,remote);Require(role!="",401,"连接已失效，请重新配对");
    if(method=="GET"&&p=="/api/status"){lock(sync){
     role=Role(token,remote);Require(role!="",401,"连接已失效");
     if(role=="phone")lastSeen=DateTime.UtcNow;
     Reply(s,new{role=role,connected=Online,paired=mobile!="",pending=role=="pc"&&pending!="",requestDevice=role=="pc"?nextDevice:"",device=device,folder=role=="pc"?Folder:"",urls=role=="pc"?Addresses().Select(a=>PairUrl(a)).ToArray():new string[0]});}return;}
    Require(role!="pending",403,"等待电脑确认");
    if(method=="POST"&&p=="/api/approve"){Require(role=="pc",403,"仅电脑可确认");var b=Body(s,len);lock(sync){Expire();Require(pending!="",409,"没有待确认设备");if(Val(b,"accept")=="yes"){mobile=pending;session=nextSession;device=nextDevice;lastSeen=DateTime.MinValue;
     }pending="";nextDevice="";nextSession="";pair=Token();Reply(s,new{ok=true});}return;}
    if(method=="POST"&&p=="/api/disconnect"){lock(sync){Require(role=="pc"||token==mobile,401,"连接已失效");pending="";mobile="";session="";device="";nextDevice="";nextSession="";lastSeen=DateTime.MinValue;pair=Token();Reply(s,new{ok=true});}return;}
    if(method=="GET"&&p=="/api/qr"){Require(role=="pc",403,"仅电脑可查看");string ip=Query(u,"ip");Require(Addresses().Contains(ip),400,"地址无效");Send(s,200,"image/png",Qr.Render(PairUrl(ip)));return;}
    if(method=="GET"&&p=="/api/items"){lock(sync){Require(role=="pc"||token==mobile,401,"连接已失效");Reply(s,items.Where(x=>role=="pc"||x.session==session).OrderByDescending(x=>x.time).Take(300).Select(x=>new{x.id,x.name,x.kind,x.from,x.text,x.time,x.size,x.mime}).ToArray());}return;}
    if(method=="POST"&&(p=="/api/text"||p=="/api/upload")){
     string sid,active;lock(sync){Require(role=="pc"||token==mobile,401,"连接已失效");Require(mobile!="",409,"请先连接手机");sid=session;active=mobile;}
     var item=new Item{id=Token(),from=role,time=DateTime.UtcNow.ToString("o"),session=sid};
     if(p=="/api/text"){var b=Body(s,len);item.kind="text";item.text=Val(b,"text");Require(item.text.Length>0&&item.text.Length<=50000,400,"文字长度无效");item.name="文字";item.size=Encoding.UTF8.GetByteCount(item.text);}
     else {Require(length!=""&&len<=2147483648L,413,"单文件上限 2 GB");item.kind="file";item.name=SafeName(Uri.UnescapeDataString(Header(h,"X-File-Name")));item.mime=Mime(item.name);item.size=len;
      string dir;lock(sync)dir=Folder;Directory.CreateDirectory(dir);string tmp=Path.Combine(dir,".linkdrop-"+item.id+".part");try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){var b=new byte[65536];long left=len;while(left>0){int n=s.Read(b,0,(int)Math.Min(left,b.Length));if(n==0)throw new IOException("传输中断");f.Write(b,0,n);left-=n;}}
       lock(sync){Require(session==sid&&mobile==active,409,"设备连接已断开");string path=Unique(dir,item.name);File.Move(tmp,path);item.path=path;}
      }finally{if(File.Exists(tmp))File.Delete(tmp);}
     }
     lock(sync){Require(session==sid&&mobile==active,409,"设备连接已断开");items.Add(item);try{Save();}catch{items.Remove(item);throw;}}Reply(s,new{ok=true,id=item.id},201);return;
    }
    if(method=="GET"&&p=="/api/file"){Item item;lock(sync)item=items.FirstOrDefault(x=>x.id==Query(u,"id")&&x.kind=="file"&&(role=="pc"||(token==mobile&&x.session==session)));Require(item!=null&&File.Exists(item.path),404,"文件不存在");bool preview=Query(u,"preview")=="1"&&item.mime.StartsWith("image/");using(var f=new FileStream(item.path,FileMode.Open,FileAccess.Read,FileShare.Read)){Head(s,200,preview?item.mime:"application/octet-stream",f.Length,preview?"":"Content-Disposition: attachment; filename=\"download\"; filename*=UTF-8''"+Uri.EscapeDataString(item.name)+"\r\n");f.CopyTo(s);}return;}
    throw new HttpError(404,"未找到");
   }catch(HttpError e){try{Reply(s,new{error=e.Message},e.Code);}catch{}}catch(IOException){try{Reply(s,new{error="传输中断或无法保存文件"},500);}catch{}}catch(Exception){try{Reply(s,new{error="服务处理失败"},500);}catch{}}
  }
  void Save(){string temp=historyPath+".tmp";File.WriteAllText(temp,Serialize(items));if(File.Exists(historyPath))File.Replace(temp,historyPath,null);else File.Move(temp,historyPath);}
  static string SafeName(string n){n=n.Replace('\\','/').Split('/').Last();n=String.Concat(n.Select(c=>Path.GetInvalidFileNameChars().Contains(c)||char.IsControl(c)?'_':c)).Trim(' ','.');if(n.Length>150)n=n.Substring(0,150);if(n==""||System.Text.RegularExpressions.Regex.IsMatch(n,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))n="file-"+Token().Substring(0,8);return n;}
  static string Unique(string dir,string name){string p=Path.Combine(dir,name);int i=1;while(File.Exists(p)||Directory.Exists(p))p=Path.Combine(dir,Path.GetFileNameWithoutExtension(name)+" ("+(i++)+")"+Path.GetExtension(name));return p;}
  static string Mime(string n){switch(Path.GetExtension(n).ToLowerInvariant()){case ".png":return "image/png";case ".jpg":case ".jpeg":return "image/jpeg";case ".gif":return "image/gif";case ".webp":return "image/webp";case ".bmp":return "image/bmp";default:return "application/octet-stream";}}
 }
 public static class Program {
  [STAThread] public static void Main(string[] args){
   if(args.Length==2&&args[0]=="--self-test"){SelfTest.Run(args[1]);return;} if(args.Length==2&&args[0]=="--test"){using(var s=new Server(args[1],true)){File.WriteAllText(Path.Combine(args[1],"ready.txt"),s.PCUrl+"\n"+s.PairUrl("127.0.0.1")+"\n"+s.Port);while(!File.Exists(Path.Combine(args[1],"stop")))Thread.Sleep(100);}return;}
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   bool first; using(var mutex=new Mutex(true,"Local\\LinkDropDesktop",out first)){
    if(!first){MessageBox.Show("LinkDrop 已在运行，请查看系统托盘。","LinkDrop");return;}
    try{using(var s=new Server(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LinkDrop"),false))using(var tray=new Tray(s)){Application.Run(tray);}}
    catch(Exception e){MessageBox.Show("启动失败："+e.Message,"LinkDrop");}
   }
  }
 }
 public class Tray:ApplicationContext {
  readonly NotifyIcon icon;readonly Server server;
  public Tray(Server s){server=s;var menu=new ContextMenuStrip();menu.Items.Add("打开 LinkDrop",null,(a,b)=>Open());menu.Items.Add("打开传输文件夹",null,(a,b)=>Launch(server.Folder));menu.Items.Add("更改保存位置",null,(a,b)=>{using(var d=new FolderBrowserDialog()){d.Description="选择文件保存位置";d.SelectedPath=server.Folder;if(d.ShowDialog()==DialogResult.OK){try{server.SetFolder(d.SelectedPath);}catch(Exception e){MessageBox.Show(e.Message);}}}});menu.Items.Add(new ToolStripSeparator());menu.Items.Add("退出 LinkDrop",null,(a,b)=>ExitThread());
   icon=new NotifyIcon{Icon=SystemIcons.Application,Text="LinkDrop · 局域网传输",ContextMenuStrip=menu,Visible=true};icon.DoubleClick+=(a,b)=>Open();Open();}
  void Open(){Launch(server.PCUrl);}
  void Launch(string x){try{Process.Start(new ProcessStartInfo(x){UseShellExecute=true});}catch(Exception e){MessageBox.Show(e.Message);}}
  protected override void ExitThreadCore(){icon.Visible=false;icon.Dispose();base.ExitThreadCore();}
 }
}



