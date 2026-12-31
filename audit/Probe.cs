using GeoScan.Core;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using System.Windows.Threading;

partial class Radar {
 internal void SetTestTemporary(){SetWorld(null);}
 internal void BindTest(Places world){world.Create();SetWorld(world);}
}
partial class Unified {
 [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
 internal static int Pipeline(){
  var me=Process.GetCurrentProcess();var u=new Unified(me);
  var watch=Stopwatch.StartNew();
  var samples=new[]{new List<int>(),new List<int>()};
  using(var source=Process.Start(new ProcessStartInfo("build/Urgent.exe",me.Id.ToString()){UseShellExecute=false,CreateNoWindow=true})){
   var disp=Dispatcher.CurrentDispatcher;
   using(var client=new EngineClient(me,disp,"radar",payload=>{
    if(payload.Length==0)return;
    var rows=Probe.Rows(payload);u.radar.Sample(rows);
    var stamp=rows.Find(r=>r[0]=="validation");
    if(stamp!=null&&u.warning.Text.StartsWith("WARDEN"))
     samples[int.Parse(stamp[3])].Add((int)(GetTickCount64()-ulong.Parse(stamp[1])));
   })){
    while(watch.Elapsed.TotalSeconds<25&&!source.HasExited){
     var frame=new DispatcherFrame();
     disp.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
     Dispatcher.PushFrame(frame);
     Thread.Sleep(2);
    }
   }
  }
  int rc=0;
  for(int i=0;i<2;i++){
   var v=samples[i];v.Sort();
   if(v.Count!=32){Console.WriteLine("Missing samples {0}/32",v.Count);return 1;}
   Console.WriteLine("Synthetic local actor -> GS2 -> WPF text {0} n=32 p50={1} p95={2} max={3} ms",i==0?"new on known page":"indexed",v[15],v[30],v[31]);
   if(v[31]>=300)rc=2;
  }
  return rc;
 }
 internal static int Render(){
  var u=new Unified(Process.GetCurrentProcess());u.SetPrivacy(false);
  if(!Match("Voltar à base","base voltar")||!Match("Caixa-preta · mortes e ameaças","ameacas"))return 11;
  u.radar.Sample(Probe.Rows(Probe.Base+"|minecraft:diamond_ore,2,20,0,2,dy,0|warden,0,20,10"));
  u.Tick();
  if(!u.mines.Description.Contains("Diamante")||!u.mines.Description.Contains("Y 20")||!u.mines.Description.Contains("esquerda"))throw new Exception("incomplete accessible name");
  if(EffectiveScale(150,640)*530>640.01)throw new Exception("small monitor");
  Console.WriteLine("PASS accessible name includes target, height, direction and coordinates");
  foreach(int dpi in new[]{96,144}){
   foreach(int panel in new[]{0,1,2,3,4,5}){
    u.zoom=panel==3?125:panel==4?150:100;
    if(panel==5){
     u.ArrangeMode(0,760);
     if(u.panels.Orientation!=System.Windows.Controls.Orientation.Vertical||u.tools.Rows!=2||u.Width!=530||!u.left.IsEnabled||u.right.Visibility!=System.Windows.Visibility.Visible)return 16;
    }else u.ArrangeMode(panel>2?1:panel,1600);
    if((u.privacyFilter.Visibility==System.Windows.Visibility.Visible)!=(panel!=2))return 13;
    if((u.speciesButton.Visibility==System.Windows.Visibility.Visible)!=(panel<1||panel==2||panel==5))return 14;
    if(u.source.Visibility==System.Windows.Visibility.Visible&&panel!=0&&panel!=5)return 15;
    var root=(System.Windows.FrameworkElement)u.Content;
    root.Measure(new System.Windows.Size(u.Width-16,1000));
    var size=new System.Windows.Size(u.Width-16,Math.Ceiling(root.DesiredSize.Height));
    root.Arrange(new System.Windows.Rect(size));root.UpdateLayout();
    if(root.DesiredSize.Width>u.Width-15||root.ActualHeight<500)throw new Exception("layout");
    var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)(size.Width*dpi/96),(int)(size.Height*dpi/96),dpi,dpi,System.Windows.Media.PixelFormats.Pbgra32);
    bmp.Render(root);
    var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
    using(var file=File.Create("build/ui-"+dpi+"-"+panel+".png"))enc.Save(file);
    Console.WriteLine("Rendered panel {0}, {1} dpi, {2} x {3}",panel,dpi,bmp.PixelWidth,bmp.PixelHeight);
   }
  }
  var h=new MicroHud();u.radar.ShowTarget(h);h.Snapshot("build/ui-hud.png");
  u.ArrangeMode(1,1300);
  Action<string> sample=p=>u.radar.Sample(Probe.Rows("player,"+p+"|angles,0,0|sections,30,decoded,10,confirmed,5|loot_ready"));
  sample("85,119,12");u.radar.Command("base");
  foreach(int y in new[]{-24,-22,-20,-19})sample("29,"+y+",10");
  u.HomeAction();var home=u.radar.View();
  if(home.Rows.Count!=1||home.Dots.Count!=1||home.Aim.Name!="Base"||home.Aim.Y!=119||home.Aim.Y-home.Y!=138||!u.mines.Description.Contains("138"))throw new Exception("base target");
  RenderTest(home,"base231");u.radar.DrawRoute(h);h.Snapshot("build/base231-hud.png");
  u.HomeAction();if(!u.radar.HasBase||u.radar.Returning)throw new Exception("stop return");
  u.radar.Command("history");var history=u.radar.View();
  if(!history.History||history.Rows.Count<3||history.Aim!=null||history.Rows.Any(x=>x.Name=="Base"))throw new Exception("history");
  u.HomeAction();sample("85,119,12");u.Tick();
  if(!u.radar.View().Arrived||!u.mines.Description.Contains("chegou"))throw new Exception("arrival");
  u.radar.Sample(Probe.Rows(Probe.Base+"|warden,0,20,10"));u.Tick();
  if(!u.warning.Text.StartsWith("WARDEN")||u.radar.View().Rows.Count!=1)throw new Exception("warden priority");
  Console.WriteLine("PASS Y -19 to 119, one base, separate history, stop preserves base, accessible arrival, Warden");
  var tmp=Path.GetFullPath("build/history-"+Guid.NewGuid().ToString("N"));
  var lab=new Places(tmp,"Lab",0);var r=u.radar;r.recognitionRoot=tmp;r.BindTest(lab);
  Action<int> death=x=>{for(int j=0;j<2;j++)r.Sample(Probe.Rows(Probe.Base+"|death,"+x+",20,0,0"));};
  death(10);death(20);death(20);
  var log=r.Journal(false);var old=log.Load();
  if(old.Count!=2||old.Last().At[0]!=10)throw new Exception("history count "+old.Count);
  int token=r.Generation;r.ChooseDeath(old.Last(),token,false);death(30);
  if(!r.NewDeath||r.View().Aim.X!=10.5||log.Load().Count!=3)throw new Exception("selection changed");
  RenderTest(r.View(),"death24");
  r.Sample(new List<string[]>());
  if(r.View().HasPlayer||r.Profile!="LAB"||r.View().Aim!=null)throw new Exception("stale while suspended");
  death(30);
  if(r.Profile!="LAB"||r.View().Aim==null||r.View().Aim.X!=10.5)throw new Exception("lost rescue on short gap");
  r.Sample(new List<string[]>());r.Discontinuity();
  if(r.Profile!="Temporário"||r.SuspendedWorld!="LAB"||r.selectedDeath!=null||r.View().Aim!=null)throw new Exception("resumed across changed world");
  death(30);r.Resume();
  if(r.View().Aim==null||r.View().Aim.X!=10.5)throw new Exception("reconfirmed profile");
  Console.WriteLine("PASS interrupted rescue, no stale marker, matching signal resumes, changed world requires confirmation");
  r.BindTest(lab);death(30);
  if(r.Journal(false).Load().Count!=3)throw new Exception("reopen");
  log.Add(new[]{-2,-8,10},1700000000000L,"recovered");
  r.ChooseDeath(log.Load().Last(),r.Generation,false);
  if(r.View().Aim.Y!=-8)throw new Exception("recovered");
  token=r.Generation;
  r.RemoveDeath(log.Load().First(),token,false);
  if(r.View().Aim.Y!=-8)throw new Exception("unrelated death");
  r.RemoveDeath(log.Load().Last(),token,false);
  if(r.selectedDeath!=null)throw new Exception("removed target");
  r.BindTest(lab);death(30);
  if(log.Load().Count!=2)throw new Exception("removed record reappeared");
  token=r.Generation;r.Command("mark");
  if(!r.HasManual)throw new Exception("mark");
  r.RemoveMark(token,"manual",r.ManualLabel);
  if(r.HasManual||new Recovery(lab.Manual).target!=null)throw new Exception("manual remains");
  var db=r.Storage(token);db.Add("First",new[]{8,20,4});db.Add("Second",new[]{8,20,4});
  var a=db.List().First();r.Travel("pin",token,a);
  r.RemovePin(token,db.List().Last());
  if(r.View().Aim==null)throw new Exception("other pin");
  r.RemovePin(token,a);
  if(r.View().Aim!=null||db.List().Count!=0)throw new Exception("pin remains");
  r.Travel("start",token);r.RemoveMark(token,"trail","");
  if(db.Read().Count!=0||db.Map().Count==0)throw new Exception("trail");
  Console.WriteLine("PASS remove manual, active pin, same-location pin, trail without map loss, death removal and reopen");
  r.BindTest(new Places(tmp,"Other",0));
  if(r.selectedDeath!=null||r.Journal(false).Load().Count!=0)throw new Exception("profile");
  try{r.ChooseDeath(old.Last(),token,false);throw new Exception("stale");}catch(InvalidOperationException){}
  string source=Environment.GetEnvironmentVariable("GEOSCAN_HISTORY_COPY");
  if(!String.IsNullOrEmpty(source)){
   var mirror=new Places(tmp,"Mirror",0);mirror.Create();
   File.Copy(Path.Combine(source,"mortes-v1.txt"),Path.Combine(Path.GetDirectoryName(mirror.Home),"mortes-v1.txt"));
   r.BindTest(mirror);
   var initial=r.Journal(false).Load();
   foreach(var frame in Environment.GetEnvironmentVariable("GEOSCAN_HISTORY_FRAMES").Split(';')){
    var lines=Probe.Rows(frame);r.Sample(lines);
    if(!lines.First(x=>x[0]=="death").Skip(1).Take(3).Select(int.Parse).SequenceEqual(initial.First().At))throw new Exception("compass mismatch");
   }
   var recovered=initial.First(x=>x.Kind=="recovered");
   r.ChooseDeath(recovered,r.Generation,false);
   var aim=r.View().Aim;
   if(aim.X!=recovered.At[0]+.5||aim.Y!=recovered.At[1]||aim.Z!=recovered.At[2]+.5||r.Journal(false).Load().Count!=initial.Count)throw new Exception("mirror");
   Console.WriteLine("PASS live compass matches newest, stable history, recovered target XYZ on isolated copy");
  }
  Console.WriteLine("PASS deaths, stable selection, reopen, recovered point, profile isolation");
  var autoFolder=Path.Combine(tmp,"profiles");r.recognitionRoot=autoFolder;
  var first=new Places(autoFolder,"ONE",0);var second=new Places(autoFolder,"TWO",0);
  first.Create();second.Create();
  var journal=new DeathLog(Path.GetDirectoryName(first.Home));
  journal.Add(new[]{47,20,0},1750000000000L,"observed");
  r.SetTestTemporary();death(47);
  if(r.Profile!="ONE"||r.AutoReason==""||journal.Load().Count!=1)throw new Exception("auto compass");
  death(48);
  if(journal.Load().Count!=2||journal.Latest.At[0]!=48)throw new Exception("auto death");
  r.SetTestTemporary();
  new DeathLog(Path.GetDirectoryName(second.Home)).Add(new[]{48,20,0},1750000000000L,"observed");
  death(48);if(r.Profile!="Temporário")throw new Exception("ambiguous");
  r.BindTest(first);
  var autoFrame=Probe.Base+String.Concat(Enumerable.Range(0,6).Select(i=>"|vein,1,"+(i*8)+",20,0,0,20,0,1"));
  r.Sample(Probe.Rows(autoFrame));r.SetTestTemporary();
  r.Sample(Probe.Rows(autoFrame));Thread.Sleep(530);r.Sample(Probe.Rows(autoFrame));
  if(r.Profile!="ONE"||r.AutoReason!="terreno")throw new Exception("terrain");
  r.Command("temp");r.Sample(Probe.Rows(autoFrame));Thread.Sleep(530);r.Sample(Probe.Rows(autoFrame));
  if(r.Profile!="Temporário")throw new Exception("manual temporary");
  Console.WriteLine("PASS auto profile, death after reconnect, ambiguous signal, terrain match, temporary override");
  string records=Environment.GetEnvironmentVariable("GEOSCAN_AUTO_FIXTURE");
  if(!String.IsNullOrEmpty(records)){
   var mirror=new Places(autoFolder,"MIRROR",0);mirror.Create();
   var file=Path.GetDirectoryName(mirror.Home);
   File.Copy(records,Path.Combine(file,"mortes-v1.txt"));
   var copy=new DeathLog(file);var snapshot=copy.Load();
   r.Sample(new List<string[]>());r.manualSession=false;
   for(int k=0;k<2;k++)r.Sample(Probe.Rows(Probe.Base+"|death,"+String.Join(",",snapshot.First().At)+",0"));
   if(r.Profile!="MIRROR"||copy.Load().Count!=snapshot.Count)throw new Exception("fixture bind");
   death(52);
   if(copy.Load().Count!=snapshot.Count+1||!snapshot.All(item=>copy.Load().Any(row=>row.Encode()==item.Encode())))throw new Exception("fixture preservation");
   Console.WriteLine("PASS isolated profile fixture, automatic lookup, no duplicate, new death, previous records preserved");
  }
  return 0;
 }
 static void TestFocus(Unified u){
  var r=u.radar;
  foreach(int mask in new[]{1,5}){
   r.oreLock.Reset();r.SelectOres(mask);
   r.Sample(Probe.Rows(Probe.Base+"|minecraft:diamond_ore,7,23,0,8.1,dy,3|minecraft:iron_ore,12,20,0,12.5,dy,0"));
   var first=r.View().Aim;
   if(first==null||first.X!=7.5)throw new Exception("first target");
   var next=Probe.Base.Replace("player,0","player,6")+"|minecraft:diamond_ore,5,20,0,0.7,dy,0|minecraft:iron_ore,6,20,0,0.7,dy,0";
   r.Sample(Probe.Rows(next+"|focus,0,7,23,0"));
   var live=r.View().Aim;
   if(live==null||live.Key!=first.Key||live.Distance>=first.Distance||live.Y!=23)throw new Exception("ore jump");
   r.Sample(Probe.Rows(next));if(r.View().Aim!=null)throw new Exception("stale target");
   r.Sample(Probe.Rows(next+"|minecraft:deepslate_diamond_ore,7,23,0,3.4,dy,3"));
   if(r.View().Aim.Key!=first.Key)throw new Exception("variant");
  }
  var animal=u.fauna;animal.TemporarySpecies(Enumerable.Repeat(true,animal.Species.Length).ToArray());
  var receive=typeof(Fauna).GetMethod("Receive",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
  foreach(int mode in new[]{-1,Array.IndexOf(animal.Species,"Vaca")}){
   animal.FocusIndex=mode;
   receive.Invoke(animal,new object[]{"0,20,0,0|cow,3,20,0,5|cow,8,20,0,7"});
   if(animal.View().Aim.Key!="cow/5")throw new Exception("nearest cow");
   receive.Invoke(animal,new object[]{"1,20,0,170|cow,2,20,0,7|pig,1,20,0,9|cow,9,20,0,5"});
   var hit=animal.View().Aim;
   if(hit.Key!="cow/5"||hit.X!=9||hit.Distance!=8)throw new Exception("animal jump");
   receive.Invoke(animal,new object[]{"1,20,0,170|cow,2,20,0,7"});
   if(animal.View().Aim!=null)throw new Exception("ghost");
  }
  receive.Invoke(animal,new object[]{"1,20,0,170|cow,1,20,0,7|cow,3,20,0,5"});
  if(animal.View().Aim.Key!="cow/5")throw new Exception("temporary loss switched cow");
  receive.Invoke(animal,new object[]{"1,20,0,170|cow,1,20,0,7"});
  if(animal.View().Aim!=null)throw new Exception("stale cow guidance");
  Thread.Sleep(1850);
  receive.Invoke(animal,new object[]{"1,20,0,170|cow,2,20,0,7"});
  if(animal.View().Aim.Key!="cow/7")throw new Exception("did not acquire remaining cow");
  receive.Invoke(animal,new object[]{"1,20,0,170"});
  if(animal.View().Aim!=null)throw new Exception("last cow loss");
  Thread.Sleep(2100);
  receive.Invoke(animal,new object[]{"1,20,0,170"});
  if(animal.View().Aim!=null)throw new Exception("ghost after close loss");
  Console.WriteLine("PASS two cows, transient disappearance, confirmed absence, remaining cow and no ghost");
  var focus=new FocusLock();var options=new List<Signal>{new Signal("A",0,0,0,""){Key="a"}};
  focus.Pick("a",options,0);options[0].Key="b";
  if(focus.Pick("a",options,100)!=null||focus.Pick("a",options,1899)!=null||focus.Pick("a",options,1900).Key!="b")throw new Exception("reacquire");
  r.SelectOres(1023);r.oreLock.Reset();
  Console.WriteLine("PASS stable ore and cow in single and multi filters, movement, loss, grace, reacquisition");
 }
 internal static int Benchmark(){
  var u=new Unified(Process.GetCurrentProcess());
  u.SetPrivacy(false);TestFocus(u);
  u.radar.Sample(Probe.Rows(Probe.Base+"|minecraft:diamond_ore,2,20,0,2,dy,0|warden,0,20,10"));
  u.Tick();
  var report=u.DiagnosticReport();
  if(report.Contains("Diamante")||report.Contains("XYZ")||report.Contains(u.radar.Profile)||!report.Contains("monitorado"))return 12;
  Console.WriteLine("PASS diagnostic omits profile, targets and coordinates");
  if((string)u.homeAction.Content!="Marcar base"||u.radar.View().Aim==null)return 3;
  u.radar.Command("base");u.Tick();
  if(System.Windows.Automation.AutomationProperties.GetName(u.homeAction)!="Voltar à base")return 4;
  u.HomeAction();if(u.radar.View().Aim.Name!="Base")return 5;
  u.radar.Command("base");u.radar.Command("normal");u.SetPrivacy(true);
  if(u.radar.View().Aim!=null||!u.warning.Text.StartsWith("WARDEN")||u.privacyFilter.IsVisible)return 6;
  Console.WriteLine("PASS base control, accessible name, return and discreet Warden");
  u.SetPrivacy(false);u.radar.Sample(Probe.Rows(Probe.Base));u.Tick();
  u.radar.VeinMode(true);
  u.radar.Sample(Probe.Rows(Probe.Base+"|vein,0,15,20,0,15,20,0,2|vein,2,1,20,0,1,20,0,3"));
  var best=u.radar.View().Aim;
  if(best==null||best.Name!="Diamante ≥2")return 7;
  u.radar.MarkVein(best.Key);if(u.radar.View().Aim.Name!="Ferro ≥3")return 8;
  u.radar.ResetVeins();if(u.radar.View().Aim.Name!=best.Name)return 9;
  u.radar.VeinMode(false);u.radar.Sample(Probe.Rows(Probe.Base));
  Console.WriteLine("PASS priority, mined mark and undo");
  var times=new List<double>();var stopwatch=new Stopwatch();
  var loop=new DispatcherFrame();
  int count=0;var proc=Process.GetCurrentProcess();var cpu=proc.TotalProcessorTime;long peak=0;long armed=-1;
  var input=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(5)};
  var deadline=Stopwatch.StartNew();
  input.Tick+=(s,e)=>{
   if(deadline.Elapsed.TotalSeconds>22){loop.Continue=false;return;}
   if(stopwatch.IsRunning){
    if(!u.warning.Text.StartsWith("WARDEN"))return;
    times.Add(stopwatch.Elapsed.TotalMilliseconds);
    proc.Refresh();peak=Math.Max(peak,proc.WorkingSet64);stopwatch.Reset();u.radar.Sample(Probe.Rows(Probe.Base));
    if(times.Count==32)loop.Continue=false;
    return;
   }
   if(u.warning.Text.StartsWith("WARDEN"))return;
   if(armed<0)armed=deadline.ElapsedMilliseconds+(count*53)%141;
   if(deadline.ElapsedMilliseconds<armed)return;
   armed=-1;count++;
   stopwatch.Start();
   u.radar.Sample(Probe.Rows(Probe.Base+"|warden,0,20,10"));
  };
  input.Start();u.timer.Start();Dispatcher.PushFrame(loop);input.Stop();u.timer.Stop();
  proc.Refresh();
  Console.WriteLine("Synthetic WPF process CPU={0:F2}% peak samples={1:F1} MiB duration={2:F2}s logical processors={3}",100*(proc.TotalProcessorTime-cpu).TotalSeconds/deadline.Elapsed.TotalSeconds/Environment.ProcessorCount,peak/1048576.0,deadline.Elapsed.TotalSeconds,Environment.ProcessorCount);
  times.Sort();
  if(times.Count!=32)return 1;
  Console.WriteLine("Synthetic WPF Sample -> warning.Text + polling (not display/audio) n=32 p50={0:F1} p95={1:F1} max={2:F1} ms",times[15],times[30],times[31]);
  return 0;
 }
}
class Probe {
 internal const string Base="player,0,20,0|angles,0,0|sections,30,decoded,10,confirmed,5|loot_ready";
 internal static List<string[]> Rows(string s){return s.Split('|').Select(r=>r.Split(',')).ToList();}
 [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
 [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr mode);
 [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(System.Drawing.Point p,uint flags);
 [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
 static int failures;
 static void Test(bool pass,string label){Console.WriteLine((pass?"PASS ":"FAIL ")+label);if(!pass)failures++;}
 static void Screens(){
  var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
  try{foreach(var s in Forms.Screen.AllScreens){
   uint x,y;var r=s.Bounds;
   if(GetDpiForMonitor(MonitorFromPoint(new System.Drawing.Point(r.X+10,r.Y+10),2),0,out x,out y)==0)
    Console.WriteLine("Display {0}x{1} {2}x{3} DPI",r.Width,r.Height,x,y);
  }}finally{SetThreadDpiAwarenessContext(old);}
 }
 static void Adversarial(){
  Screens();
  var h=new Health();
  Test(h.Accept(Base,true)&&h.Monitored,"valid control");
  Test(!h.Compatible("INVALID")&&!h.Accept(Base,true)&&!h.Monitored&&h.State==Health.Blocked,"unknown version blocks");
  foreach(var s in new[]{"|death,1,7777,2,0","|death,none|death,1,20,2,0","|sections,0,decoded,12,confirmed,0","|loot_ready","|minecraft:iron_ore,2,20,1,-3,dy,0","|site,chest,1,20,3,-2"}){
   h=new Health();Test(!h.Accept(Base+s,true)&&!h.Monitored,"reject "+s);
  }
  var path=Path.GetFullPath("build/audit-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(path);
  var audio=Path.Combine(path,"sound");File.WriteAllText(audio,"corrupt");
  int alerts=0;using(var pulse=new WardenPulse(audio,()=>alerts++)){pulse.Tick(100,10,true);Test(alerts==0,"bad audio preference cannot enable sound");}
  var manual=Path.Combine(path,"manual");File.WriteAllText(manual,"12|34|56|invalid|?");
  Test(new Recovery(manual).target==null,"malformed manual destination");
  var a=new Places(path,"LOCAL",0);a.Create();
  File.WriteAllText(a.Home,"1,x,2");
  try{a.ReadHome();Test(false,"bad home");}catch(InvalidDataException){Test(true,"bad home");}
  var c=new CompassPoint(a.Death);c.Update("death,1,10,3,0".Split(','));c.Update("death,1,10,3,0".Split(','));
  c.Update(null);Test(!c.fresh,"stale death cannot navigate");
  c.Update(new[]{"death","none"});c.Update(new[]{"death","none"});
  var past=new CompassPoint(a.Death);Test(past.point==null||!past.fresh,"old death not confirmed after restart");
  var keys=Path.Combine(path,"keys");File.WriteAllText(keys,"G=C");
  Test(new ShortcutMap(keys).Error!=null,"conflicting shortcuts");
  Test(!Session.Valid("player,broken",true),"broken frame syntax");
 }
 static bool Pump(Func<bool> check,int ms=9000){
  var sw=Stopwatch.StartNew();
  var disp=Dispatcher.CurrentDispatcher;
  while(!check()&&sw.ElapsedMilliseconds<ms){
   var frame=new DispatcherFrame();
   disp.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
   Dispatcher.PushFrame(frame);
   Thread.Sleep(8);
  }
  return check();
 }
 static int Feed(int pid){
  using(var game=Process.GetProcessById(pid)){
   var name="GeoScan1-"+game.SessionId+"-"+pid+"-radar";
   using(var pipe=new NamedPipeServerStream(name,PipeDirection.Out,1))
   using(var output=new StreamWriter(pipe)){
    pipe.WaitForConnection();output.AutoFlush=true;
    while(!game.HasExited){
     output.WriteLine("GS1:radar:"+GetTickCount64()+":"+Base+"|warden,0,20,10");Thread.Sleep(45);
    }
   }
  }return 0;
 }
 static void Faults(){
  var name="Local\\GeoScan-Probe-"+Guid.NewGuid().ToString("N");
  using(var finish=new EventWaitHandle(false,EventResetMode.ManualReset,name))
  using(var game=Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"stub "+name){UseShellExecute=false,CreateNoWindow=true})){
   var disp=Dispatcher.CurrentDispatcher;
   int n=0,lost=0;
   var h=new Health();
   string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GeoScanEngine.exe");
   using(var test=Process.Start(new ProcessStartInfo(exe,game.Id.ToString()){UseShellExecute=false,CreateNoWindow=true}))
   using(var client=new EngineClient(game,disp,"radar",s=>{if(h.Accept(s,true)&&h.Monitored)n++;else if(!h.Monitored)lost++;})){
    try{
     Test(Pump(()=>n>=5),"test source active");
     if(test.HasExited||test.MainModule.FileName!=exe)throw new Exception("Not the test fixture");
     var t=Stopwatch.StartNew();test.Kill();test.WaitForExit();
     Test(Pump(()=>lost>0)&&!h.Monitored,"mock engine killed; invalidated");
     var at=n;Test(Pump(()=>n>=at+3)&&h.Monitored,"client restarts mock engine");
     Console.WriteLine("Restart to 3 samples {0} ms",t.ElapsedMilliseconds);
     int prev=lost;finish.Set();game.WaitForExit(2000);
     Test(Pump(()=>lost>prev,2100)&&!h.Check(game)&&!h.Monitored,"source exits mid-stream; invalidated");
    }finally{finish.Set();}
   }
  }
 }
 [STAThread]static int Main(string[] args){
  if(args[0]=="stub"){using(var ev=EventWaitHandle.OpenExisting(args[1]))ev.WaitOne(30000);return 0;}
  if(args[0]=="pipeline")return Unified.Pipeline();
  if(args[0]=="render")return Unified.Render();
  if(args[0]=="bench")return Unified.Benchmark();
  if(args[0]=="check"){Adversarial();Faults();return failures;}
  try{return Feed(int.Parse(args[0]));}catch(IOException){return 0;}
 }
}
