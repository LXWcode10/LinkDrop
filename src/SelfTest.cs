using System;
using System.IO;
using System.Net;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace LinkDrop{
 public static class SelfTest{
  class Duplex:Stream{
   MemoryStream input,output=new MemoryStream(); public Duplex(byte[] bytes){input=new MemoryStream(bytes);} public byte[] Output(){return output.ToArray();}
   public override bool CanRead{get{return true;}}public override bool CanWrite{get{return true;}}public override bool CanSeek{get{return false;}}public override long Length{get{throw new NotSupportedException();}}public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
   public override void Flush(){}public override int Read(byte[] b,int o,int n){return input.Read(b,o,n);}public override void Write(byte[] b,int o,int n){output.Write(b,o,n);}public override long Seek(long o,SeekOrigin x){throw new NotSupportedException();}public override void SetLength(long n){throw new NotSupportedException();}
  }
  class Response{public int code;public byte[] body;public string header;}
  static JavaScriptSerializer json=new JavaScriptSerializer();
  static Response Req(Server s,string method,string path,string key="",byte[] body=null,string headers="",string remote="127.0.0.1"){
   var h=Encoding.ASCII.GetBytes(method+" "+path+" HTTP/1.1\r\nHost: 127.0.0.1:"+s.Port+"\r\n"+(key==""?"":"X-LinkDrop-Key: "+key+"\r\n")+(body==null?"":"Content-Length: "+body.Length+"\r\n")+headers+"\r\n");var stream=new Duplex(h.Concat(body??new byte[0]).ToArray());s.Process(stream,IPAddress.Parse(remote));byte[] result=stream.Output();int p=0;while(p+3<result.Length&&!(result[p]==13&&result[p+1]==10&&result[p+2]==13&&result[p+3]==10))p++;var header=Encoding.ASCII.GetString(result,0,p);return new Response{code=int.Parse(header.Split(' ')[1]),body=result.Skip(p+4).ToArray(),header=header};
  }
  static byte[] J(object v){return Encoding.UTF8.GetBytes(json.Serialize(v));}
  static Dictionary<string,object> D(Response r){return json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(r.body));}
  static void Check(bool b,string label){if(!b)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);}
  public static void Run(string path){Directory.CreateDirectory(path);using(var s=new Server(path,true,true)){
   string pc=s.Desktop, pair=new Uri(s.PairUrl("127.0.0.1")).Fragment.Substring(6);
   Check(Req(s,"GET","/").code==200&&Req(s,"GET","/app.js").code==200&&Req(s,"GET","/style.css").code==200,"embedded assets");
   Check(Req(s,"GET","/api/items").code==401,"unauthenticated denied");
   Check(Req(s,"GET","/api/status",pc,null,"","192.168.1.2").code==401,"desktop token limited to loopback");
   Check(Req(s,"GET","/api/status",pc,null,"Origin: http://evil.example\r\n").code==403,"cross-origin denied");
   var qr=Req(s,"GET","/api/qr?ip=127.0.0.1&key="+pc);Check(qr.code==200&&qr.body[0]==137&&qr.body[1]==80,"QR PNG generated");File.WriteAllBytes(Path.Combine(path,"qr.png"),qr.body);
   Check(Req(s,"POST","/api/pair","",J(new{pair="bad",device="test"})).code==403,"wrong pairing token denied");
   var r=Req(s,"POST","/api/pair","",J(new{pair=pair,device="安卓测试",historyKey=new string('a',64)}));Check(r.code==200,"pair request");string phone=(string)D(r)["token"];
   Check((string)D(Req(s,"GET","/api/status",phone))["role"]=="pending"&&Req(s,"GET","/api/items",phone).code==403,"pending cannot access data");
   Check(Req(s,"POST","/api/approve",pc,J(new{accept="yes"})).code==200,"desktop approval");
   Check((string)D(Req(s,"GET","/api/status",phone))["role"]=="phone","phone authorized");
   Check(Req(s,"POST","/api/text",pc,J(new{text="你好，手机"})).code==201&&Req(s,"POST","/api/text",phone,J(new{text="你好，电脑"})).code==201,"bidirectional Unicode text");
   var upload=Req(s,"POST","/api/upload",phone,qr.body,"X-File-Name: "+Uri.EscapeDataString("测试图片.png")+"\r\n");Check(upload.code==201,"phone image upload");string img=(string)D(upload)["id"];
   upload=Req(s,"POST","/api/upload",pc,Encoding.UTF8.GetBytes("hello"),"X-File-Name: "+Uri.EscapeDataString("电脑资料.txt")+"\r\n");Check(upload.code==201,"desktop file upload");string id=(string)D(upload)["id"];
   r=Req(s,"GET","/api/file?key="+phone+"&id="+id);Check(r.code==200&&Encoding.UTF8.GetString(r.body)=="hello","phone download bytes");
   r=Req(s,"GET","/api/file?key="+pc+"&id="+img+"&preview=1");Check(r.code==200&&r.header.Contains("image/png")&&r.body.SequenceEqual(qr.body),"desktop preview bytes");
   Check(Req(s,"POST","/api/upload",pc,new byte[0],"X-File-Name: "+Uri.EscapeDataString("电脑资料.txt")+"\r\n").code==201&&File.Exists(Path.Combine(s.Folder,"电脑资料 (1).txt")),"duplicate renamed and empty file");
   Check(Req(s,"POST","/api/upload",phone,new byte[]{1},"X-File-Name: "+Uri.EscapeDataString("../outside.txt")+"\r\n").code==201&&File.Exists(Path.Combine(s.Folder,"outside.txt")),"safe filename");
   Check((bool)D(Req(s,"GET","/api/status",pc))["connected"],"heartbeat shows phone online");
   s.lastSeen=DateTime.UtcNow.AddSeconds(-16);
   var away=D(Req(s,"GET","/api/status",pc));
   Check(!(bool)away["connected"]&&(bool)away["paired"],"heartbeat expiry keeps pairing");
   Check(Req(s,"GET","/api/status",phone).code==200&&(bool)D(Req(s,"GET","/api/status",pc))["connected"],"resume without pairing");
   s.lastSeen=DateTime.UtcNow.AddSeconds(-16);
   var fresh=new Uri(s.PairUrl("127.0.0.1")).Fragment.Substring(6);
   var request=Req(s,"POST","/api/pair","",J(new{pair=fresh,device="replacement",historyKey=new string('b',64)}));
   Check(request.code==200&&Req(s,"GET","/api/items",(string)D(request)["token"]).code==403,"away permits request but still needs approval");
   Req(s,"POST","/api/approve",pc,J(new{accept="no"}));
   Check(Req(s,"GET","/api/status",phone).code==200,"declining replacement preserves original pairing");
   Check(Req(s,"POST","/api/disconnect",pc,J(new{})).code==200&&Req(s,"GET","/api/status",phone).code==401&&Req(s,"POST","/api/pair","",J(new{pair=pair,device="old"})).code==403,"disconnect revokes tokens");
   fresh=new Uri(s.PairUrl("127.0.0.1")).Fragment.Substring(6);
   string same=(string)D(Req(s,"POST","/api/pair","",J(new{pair=fresh,historyKey=new string('a',64)})))["token"];
   Req(s,"POST","/api/approve",pc,J(new{accept="yes"}));
   Check(Encoding.UTF8.GetString(Req(s,"GET","/api/items",same).body).Contains("你好，手机")&&Req(s,"GET","/api/file?key="+same+"&id="+id).code==200,"same browser restores text and files after re-pairing");
   Check(Req(s,"GET","/api/items",phone).code==401,"old token cannot read restored history");
   s.lastSeen=DateTime.UtcNow.AddSeconds(-16);
   fresh=new Uri(s.PairUrl("127.0.0.1")).Fragment.Substring(6);
   string other=(string)D(Req(s,"POST","/api/pair","",J(new{pair=fresh,historyKey=new string('b',64)})))["token"];
   Req(s,"POST","/api/approve",pc,J(new{accept="yes"}));
   Check(Encoding.UTF8.GetString(Req(s,"GET","/api/items",other).body)=="[]"&&Req(s,"GET","/api/file?key="+other+"&id="+id).code==404,"different browser isolated");
   Check(Req(s,"GET","/api/status",same).code==401,"replacement invalidates prior phone");
   Check(Req(s,"GET","/api/items",pc).code==200&&File.Exists(Path.Combine(path,"history.json")),"persistent history");
  }}
 }
}
