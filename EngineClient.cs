using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class EngineClient:IDisposable {
 [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
 readonly Process game;
 readonly Control owner;
 readonly string module,pipeName;
 readonly Action<string> receive;
 readonly Action discontinuity;
 volatile NamedPipeClientStream current;
 volatile bool stopped;
 public static bool Enabled{get{return Environment.GetEnvironmentVariable("GEOSCAN_LEGACY")!="1";}}
 public EngineClient(Process game,Control owner,string module,Action<string> receive,Action discontinuity=null){
  this.discontinuity=discontinuity;
  this.game=game;this.owner=owner;this.module=module;this.receive=receive;
#if PREVIEW
  pipeName="GeoScanPreview1-"
#else
  pipeName="GeoScan1-"
#endif
  +game.SessionId+"-"+game.Id+"-"+module;
  new Thread(Run){IsBackground=true}.Start();
 }
 internal int QueueMs {get;private set;}
 internal static string Parse(string line,string module,ulong now){
  int age;return Parse(line,module,now,out age);
 }
 internal static string Parse(string line,string module,ulong now,out int age){
  ulong token;return Parse(line,module,now,out age,out token);
 }
 ulong lastToken;
 internal static string Parse(string line,string module,ulong now,out int age,out ulong token){
  age=0;token=0;
  if(line.StartsWith("GS2:",StringComparison.Ordinal)){
   var fields=line.Split(new[]{':'},5);
   ulong sample,terrain,index;
   if(fields.Length!=5||fields[1]!=module||fields[4].Length>500000||!ulong.TryParse(fields[2],out sample)||sample>now)return "";
   var meta=fields[3].Split(',');
   if(meta.Length!=4||meta[1]!="0"||!ulong.TryParse(meta[0],out token)||token==0||
      !ulong.TryParse(meta[2],out terrain)||terrain>sample||now-terrain>=Health.TimeoutMs||
      !ulong.TryParse(meta[3],out index)||index>sample)return "";
   if(module=="fauna"||Array.IndexOf(fields[4].Split('|'),"loot_ready")>=0){
    if(index==0||now-index>=(module=="radar"?4000UL:8500UL))return "";
   }
   age=(int)(now-terrain);return fields[4];
  }
  var parts=line.Split(new[]{':'},4);
  ulong sent;
  if(parts.Length!=4||parts[0]!="GS1"||parts[1]!=module||!ulong.TryParse(parts[2],out sent)
    ||sent>now||now-sent>=Health.TimeoutMs||parts[3].Length>500000)return "";
  age=(int)(now-sent);return parts[3];
 }
 void Deliver(string line){
  if(stopped)return;
  try{owner.BeginInvoke((Action)(()=>{
   if(stopped)return;
   int age;ulong token;var payload=Parse(line,module,GetTickCount64(),out age,out token);
   // Token 0 means an unreadable frame, not a new epoch.
   if(token!=0){
    if(lastToken!=0&&lastToken!=token){if(discontinuity!=null)discontinuity();receive("");}
    lastToken=token;
   }
   QueueMs=age;receive(game.HasExited?"":payload);
  }));}
  catch(InvalidOperationException){stopped=true;}
 }
 void Run(){
  int delay=250;
  while(!stopped&&!game.HasExited){
   try{
    using(var pipe=new NamedPipeClientStream(".",pipeName,PipeDirection.In,PipeOptions.Asynchronous,System.Security.Principal.TokenImpersonationLevel.Anonymous)){
     current=pipe;
     try{pipe.Connect(200);}
     catch(TimeoutException){
      if(stopped)return;
      using(Process.Start(new ProcessStartInfo(Path.Combine(Application.StartupPath,
#if PREVIEW
"PreviewEngine.exe"
#else
"GeoScanEngine.exe"
#endif
),game.Id.ToString()){CreateNoWindow=true,UseShellExecute=false})){}
      pipe.Connect(5000);
     }
     using(var input=new StreamReader(pipe)){
      while(!stopped){
       var line=input.ReadLine();if(line==null)break;
       delay=250;Deliver(line);
      }
     }
    }
   }catch(IOException){}catch(TimeoutException){}catch(InvalidOperationException){}
    catch(System.ComponentModel.Win32Exception){}catch(UnauthorizedAccessException){}
   current=null;
   if(stopped)return;
   Deliver("");if(game.HasExited)return;Thread.Sleep(delay);delay=Math.Min(5000,delay*2);
  }
 }
 public void Dispose(){
  stopped=true;var pipe=current;if(pipe!=null)pipe.Dispose();
 }
}
