using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using System.Threading;

class EngineTests {
 static bool Busy(){
  return Process.GetProcessesByName("GeoScan").Length+Process.GetProcessesByName("GeoScanFauna").Length!=0;
 }
 static string Targets(string line,bool radar){
  return String.Join("|",line.Split('|').Where(s=>!radar||s.StartsWith("minecraft:")||s.StartsWith("site,")||s.StartsWith("player,")||s.StartsWith("angles,")||s.StartsWith("death,")||s.StartsWith("warden,")||s.StartsWith("drop,")).OrderBy(s=>s));
 }
 static string Reference(string path,bool radar){
  var lines=File.ReadAllLines(path);
  if(!radar)return Targets(lines.Last(s=>s!=""),false);
  return Targets(String.Join("|",lines.Reverse().Skip(1).TakeWhile(s=>!s.StartsWith("elapsed_us")).Reverse()),true);
 }
 public static int Run(int seconds,bool restart){
  var games=Process.GetProcessesByName("Minecraft.Windows");
  if(games.Length!=1||Busy()||Process.GetProcessesByName("GeoScanEngine").Length!=0)return 20;
  var game=games[0];
  var rh=new Health();var fh=new Health();
  if(!rh.Check(game)||!fh.Check(game))return 21;
  var references=Environment.GetEnvironmentVariable("GEOSCAN_TEST_REFERENCES")??"build";
  string expectedR=restart?Reference(Path.Combine(references,"live-r.txt"),true):"";
  string expectedF=restart?Reference(Path.Combine(references,"live-f.txt"),false):"";
  int r=0,f=0,groups=0,threats=0;bool matchR=false,matchF=false;
  var clock=Stopwatch.StartNew();
  var sample=Stopwatch.StartNew();
  long lastR=0,lastF=0,gap=0,peak=0;double cpu=0;
  bool killed=false,soak=!restart&&seconds>=1800;
  long start=-1;
  Console.WriteLine("UTC {0:o} requested {1}s continuous={2}",DateTime.UtcNow,seconds,soak);
  using(var test=Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GeoScanEngine.exe"),game.Id.ToString()){CreateNoWindow=true,UseShellExecute=false})){
   var disp=Dispatcher.CurrentDispatcher;
   using(var radar=new EngineClient(game,disp,"radar",s=>{
    if(rh.Accept(s,true)&&rh.Monitored){
     if(lastR!=0)gap=Math.Max(gap,clock.ElapsedMilliseconds-lastR);
     lastR=clock.ElapsedMilliseconds;r++;
     if(s.Contains("|vein,"))groups++;
     if(s.Contains("|warden,"))threats++;
     if(restart&&Targets(s,true)==expectedR)matchR=true;
    }
   }))
   using(var fauna=new EngineClient(game,disp,"fauna",s=>{
    if(fh.Accept(s,false)){
     if(lastF!=0)gap=Math.Max(gap,clock.ElapsedMilliseconds-lastF);
     lastF=clock.ElapsedMilliseconds;f++;
     if(restart&&Targets(s,false)==expectedF)matchF=true;
    }
   })){
    while(soak?start<0||clock.ElapsedMilliseconds-start<seconds*1000L:clock.Elapsed.TotalSeconds<seconds){
     var frame=new DispatcherFrame();
     disp.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
     Dispatcher.PushFrame(frame);
     Thread.Sleep(15);
     if(soak){
      long now=clock.ElapsedMilliseconds;
      if(start<0&&Math.Min(lastR,lastF)>0&&now-Math.Min(lastR,lastF)<300){
       start=now;gap=0;Console.WriteLine("Both streams active UTC {0:o}",DateTime.UtcNow);
      }
      if((start<0&&now>60000)||(start>=0&&(gap>=1400||now-Math.Min(lastR,lastF)>=1400||test.HasExited))){
       Console.WriteLine("FAIL signal or engine loss at {0}ms, gap {1}ms",now,gap);return 27;
      }
     }
     if(sample.ElapsedMilliseconds<1000)continue;
     sample.Restart();
     if(game.HasExited||Busy()){Console.WriteLine("Stopped: game exited or panel opened");return 22;}
     var engines=Process.GetProcessesByName("GeoScanEngine");
     if(engines.Length>1)return 23;
     if(engines.Length==1){
      using(var worker=engines[0]){
       peak=Math.Max(peak,worker.WorkingSet64);
       cpu=worker.TotalProcessorTime.TotalSeconds;
      }
     }
     if(restart&&!killed&&clock.Elapsed.TotalSeconds>8){
      Console.WriteLine("Before restart: "+r+" / "+f+" parity "+matchR+" / "+matchF);
      if(test.HasExited||r<1||f<1)return 24;
      test.Kill();test.WaitForExit();killed=true;matchR=matchF=false;r=f=0;lastR=lastF=0;
     }
     if(!restart&&((int)clock.Elapsed.TotalSeconds%60==0||clock.Elapsed.TotalSeconds<12))
      Console.WriteLine("{0:F0}s frames {1}/{2} peak {3} MB CPU {4:F2}% max gap {5}ms",clock.Elapsed.TotalSeconds,r,f,peak/1048576,100*cpu/clock.Elapsed.TotalSeconds/Environment.ProcessorCount,gap);
    }
    Console.WriteLine("Frames with groups {0}, Warden {1}. Last worker CPU seconds {2:F3} logical processors {3}.",groups,threats,cpu,Environment.ProcessorCount);
    if(!restart)Console.WriteLine("Mean engine CPU {0:F3}% over {1:F1}s",100*cpu/clock.Elapsed.TotalSeconds/Environment.ProcessorCount,clock.Elapsed.TotalSeconds);
    if(soak)Console.WriteLine("Continuous {0}ms CPU {1:F3}% UTC {2:o}",clock.ElapsedMilliseconds-start,100*cpu/clock.Elapsed.TotalSeconds/Environment.ProcessorCount,DateTime.UtcNow);
    Console.WriteLine("End frames {0}/{1} peak {2} MB gap {3}ms parity {4}/{5}",r,f,peak/1048576,gap,matchR,matchF);
    if(restart&&(!killed||!matchR||!matchF))return 25;
    bool passed=(!soak||100*cpu/clock.Elapsed.TotalSeconds/Environment.ProcessorCount<3&&peak<150*1048576)&&r>0&&f>0&&clock.ElapsedMilliseconds-Math.Min(lastR,lastF)<1400;
    Console.WriteLine(passed?"PASS":"FAIL");return passed?0:26;
   }
  }
 }
}
