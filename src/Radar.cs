using GeoScan.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

class WardenPulse : IDisposable {
 readonly string path;
 readonly MemoryStream[] waves=new MemoryStream[3];
 readonly System.Media.SoundPlayer[] tones=new System.Media.SoundPlayer[3];
 int channel;
 public bool Stereo=false;
 internal static MemoryStream Tone(int pan){
  var wave=new MemoryStream();
  const int rate=22050,count=1984;
  var w=new BinaryWriter(wave);
  w.Write(0x46464952);w.Write(36+count*4);w.Write(0x45564157);
  w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)2);
  w.Write(rate);w.Write(rate*4);w.Write((short)4);w.Write((short)16);
  w.Write(0x61746164);w.Write(count*4);
  for(int i=0;i<count;i++){
   double t=i/(double)rate,env=Math.Min(1,Math.Min(i/140.0,(count-1-i)/500.0));
   short sample=(short)(6500*env*Math.Sin(2*Math.PI*880*t));
   w.Write((short)(pan==2?sample/4:sample));w.Write((short)(pan==1?sample/4:sample));
  }
  w.Flush();wave.Position=0;return wave;
 }
 readonly Action play,lost;
 MemoryStream lostWave;
 System.Media.SoundPlayer lostTone;
 public bool Enabled=true,Failed;
 long previous=-1;
 public WardenPulse(string file,Action preview=null){
  path=file;
  try{
   if(File.Exists(path)){
    var value=File.ReadAllText(path).Trim();
    Enabled=value=="1";Failed=!Enabled&&value!="0";
   }
  }catch(IOException){Failed=true;Enabled=false;}catch(UnauthorizedAccessException){Failed=true;Enabled=false;}
  if(preview!=null){play=preview;lost=preview;return;}
  for(int i=0;i<3;i++){waves[i]=Tone(i);tones[i]=new System.Media.SoundPlayer(waves[i]);}
  play=()=>tones[channel].Play();
  lostWave=LostWave();lostTone=new System.Media.SoundPlayer(lostWave);
  lost=()=>lostTone.Play();
 }
 internal static MemoryStream LostWave(){
  var wave=new MemoryStream();
  const int rate=22050,count=13230;
  var w=new BinaryWriter(wave);
  w.Write(0x46464952);w.Write(36+count*2);w.Write(0x45564157);
  w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);
  w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
  w.Write(0x61746164);w.Write(count*2);
  for(int i=0;i<count;i++){
   int half=count/2,at=i%half;
   double env=Math.Min(1,Math.Min(at/200.0,(half-1-at)/900.0));
   w.Write((short)(8000*env*Math.Sin(2*Math.PI*(i<half?440:294)*i/rate)));
  }
  w.Flush();wave.Position=0;return wave;
 }
 public void Lost(){
  if(!Enabled)return;
  try{lost();}catch(InvalidOperationException){Failed=true;Enabled=false;}
 }
 public void Toggle(){
  Enabled=!Enabled;previous=-1;Failed=false;
  if(!Enabled&&tones[channel]!=null)tones[channel].Stop();
  try{Places.Write(path,Enabled?"1":"0");}
  catch(IOException){Failed=true;}catch(UnauthorizedAccessException){Failed=true;}
 }
 public void Tick(long now,double distance,bool fresh,double angle=0){
  if(!Enabled||!fresh||!(distance<=32))return;
  if(previous>=0&&now-previous<WardenAlert.Interval(distance))return;
  previous=now;channel=Stereo?WardenAlert.Channel(angle):0;
  try{play();}catch(InvalidOperationException){Failed=true;Enabled=false;}
 }
 public void Dispose(){for(int i=0;i<3;i++){if(tones[i]!=null)tones[i].Dispose();if(waves[i]!=null)waves[i].Dispose();}if(lostTone!=null)lostTone.Dispose();if(lostWave!=null)lostWave.Dispose();}
}

partial class Radar : IDisposable {
 readonly Health health=new Health();
 internal Action AlertChanged=null;
 internal event EventHandler Closed;
 LossGate gate {get{return session.gate;}}
 readonly LossWatch watch=new LossWatch();
 long threatSeen=-60000;
 // Drops live readings only. The world profile survives short gaps.
 void ClearReading(){
  if(data.Count>0||places!=null)gate.Lost(soundClock.ElapsedMilliseconds);
  data.Clear();threat=null;warningLevel=0;IndexSites();chosen=null;recovery.last=null;compass.Update(null);drops=new Drops();
  if(AlertChanged!=null)AlertChanged();
 }

 bool showSites;
 List<Landmark> sites=new List<Landmark>(),targets=new List<Landmark>();
 Landmark chosen,core,shrieker,sensor;
 int chestCount;
 void ToggleSites(){showSites=!showSites;}
 void NextSite(){
  showSites=true;
  if(targets.Count>0)chosen=targets[(targets.IndexOf(chosen)+1)%targets.Count];
 }
 void IndexSites(){
  sites=Landmark.Read(data);
  core=sites.Find(q=>q.type=="reinforced_deepslate");
  shrieker=sites.Find(q=>q.type=="sculk_shrieker");
  sensor=sites.Find(q=>q.type=="sculk_sensor");
  targets=sites.FindAll(q=>q.chest);chestCount=targets.Count;
  if(core!=null)targets.Insert(0,core);
  var old=chosen;
  chosen=old==null?null:targets.Find(q=>q.type==old.type&&q.Near(old,0));
  if(chosen==null&&targets.Count>0)chosen=targets[0];
 }

 readonly WardenPulse pulse=new WardenPulse(Path.Combine(prefsDir,"warden-som.txt"));
 readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
 readonly DispatcherTimer soundTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
 readonly Stopwatch soundClock=Stopwatch.StartNew();
 void ToggleSound(){pulse.Toggle();if(AlertChanged!=null)AlertChanged();}

 WardenAlert threat;
 int warningLevel;
 readonly Stopwatch lastWarning=new Stopwatch();
 readonly AlertQueue alerts=new AlertQueue();
 long nextNotice;
 void Notify(string key,int priority,string title,string message,Forms.ToolTipIcon icon){
  alerts.Add(key,priority,soundClock.ElapsedMilliseconds+12000,
   ()=>{if(tray!=null)tray.ShowBalloonTip(4000,title,message,icon);});
  if(priority>=2){alerts.Dispatch(soundClock.ElapsedMilliseconds);nextNotice=soundClock.ElapsedMilliseconds+4500;}
 }
 void SignalLost(){
  pulse.Lost();
  if(tray!=null)Notify("sinal",3,"Warden sem monitoramento",
   soundClock.ElapsedMilliseconds-threatSeen<30000?"O sinal caiu com um Warden detectado há pouco. Ele pode continuar por perto.":"O silêncio agora não indica segurança.",Forms.ToolTipIcon.Warning);
  if(AlertChanged!=null)AlertChanged();
 }
 void UpdateWarden(){
  var prior=threat;
  threat=health.Monitored?WardenAlert.Find(data):null;
  if(threat!=null)threatSeen=soundClock.ElapsedMilliseconds;
  if(threat!=null)threat.Follow(prior);
  if(threat==null){
   if(data.Exists(v=>v[0]=="loot_ready")&&lastWarning.ElapsedMilliseconds>10000)warningLevel=0;
   return;
  }
  if(!pulse.Enabled||threat.Level<2||threat.Level<=warningLevel||tray==null)return;
  if(lastWarning.IsRunning&&lastWarning.ElapsedMilliseconds<10000&&threat.Level<3)return;
  warningLevel=threat.Level;lastWarning.Restart();
  Notify("warden",threat.Level,"Warden a "+threat.range.ToString("0.0")+" m",threat.Direction+"   •   Y "+threat.y,Forms.ToolTipIcon.Warning);
 }

 CompassPoint compass {get{return session.compass;}}
 bool manualView {get{return session.manualView;}set{session.manualView=value;}}
 bool UsingCompass {get{return !manualView&&compass.point!=null;}}
 Recovery recovery {get{return session.recovery;}}
 bool showDrops;
 Drops drops=new Drops();
 void ToggleDrops(){if(Discreet)return;showSites=false;showDrops=!showDrops;}
 void ToggleRecovery(){ClearDestination();showSites=false;showDrops=false;recovery.active=(manualView&&compass.point!=null)||!recovery.active;manualView=recovery.active&&compass.point==null&&recovery.target!=null;}
 void MarkRecovery(){ClearDestination();showSites=false;showDrops=false;manualView=true;recovery.Save(recovery.last,DateTime.UtcNow,true);}

 Trail trail {get{return session.trail;}}
 bool showTrail;
 bool returnHome {get{return session.returnHome;}set{session.returnHome=value;}}
 internal bool Returning {get{return returnHome&&trail.home!=null&&!showSites&&!showDrops&&!recovery.active;}}
 readonly MiningState mining=new MiningState();
 internal int selected {get{return mining.Selected;}}
 int filter {get{return mining.Filter;}}
 static string prefsDir {get{
#if PREVIEW
  return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings");
#else
  return Path.Combine(Session.DataRoot,Session.Replay?"GeoScanReplay":"GeoScan");
#endif
 }}
 static string prefs {get{return Path.Combine(prefsDir,"minerios.txt");}}
 void LoadSelection(){
  try{
   var path=File.Exists(prefs+".v1")?prefs+".v1":prefs;
   if(!File.Exists(path))return;
   mining.ReadSelection(File.ReadAllLines(path));
  }catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 internal void SelectOres(int mask){
  mining.Select(mask);showTrail=returnHome=false;
 }
 void SaveSelection(System.Windows.Window owner=null){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(prefs));
   Places.Write(prefs+".v1",mining.WriteSelection());
  }catch(Exception ex){
   ShowNotice("Filtro aplicado só nesta sessão. "+ex.Message,"GeoScan",owner);
  }
 }
 internal Action UiFilters=null,UiCommands=null,UiExit=null;
 internal Action<string,string,System.Windows.Window> UiNotice=null;
 void ShowNotice(string message,string title="GeoScan",System.Windows.Window owner=null){
  if(UiNotice!=null){UiNotice(message,title,owner);return;}
  WpfDialogs.Notice(message,title,wpfOwner:owner);
 }
 internal bool Discreet;
 internal static List<string[]> SafeRows(List<string[]> rows){
  return rows.FindAll(r=>r.Length>0&&!r[0].StartsWith("minecraft:",StringComparison.Ordinal)&&r[0]!="drop"&&r[0]!="vein"&&r[0]!="focus");
 }
 internal void Privacy(bool enabled){
  Discreet=enabled;
  if(enabled){
   data=SafeRows(data);drops=new Drops();showDrops=false;mining.ClearFilter();
  }
  UpdateMicro();
 }
 void OpenSelector(){
  if(Discreet)return;
  if(UiFilters!=null)UiFilters();
 }
 internal static List<string[]> Nearest(List<string[]> sample,int mask=1023){
  return MiningState.Nearest(sample,mask);
 }
 internal void NextFilter(){
  if(Discreet)return;
  mining.NextFilter();
  showTrail=returnHome=false;
 }
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box b);
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 struct Box {public int l,t,r,b;}
 readonly Process game;
 EngineClient engine;
 IDisposable replay;
 readonly Stopwatch arrival=new Stopwatch();
 bool away;
 void StopReader(){
  if(replay!=null){replay.Dispose();replay=null;}
  if(engine!=null){engine.Dispose();engine=null;}
  data.Clear();
 }
 bool exitKey;
 Forms.NotifyIcon tray;
 Icon trayIcon;
 static Icon LoadTrayIcon(){
  using(var stream=typeof(Radar).Assembly.GetManifestResourceStream("GeoScan.ico")){
   if(stream!=null)return new Icon(stream);
  }
  return SystemIcons.Information;
 }
 void ShowTray(){
  trayIcon=LoadTrayIcon();
  tray=new Forms.NotifyIcon{Icon=trayIcon,Text="GeoScan | Radar ativo",Visible=true};
  tray.MouseClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Right&&UiCommands!=null)UiCommands();};
  tray.DoubleClick+=(o,e)=>OpenSelector();
  if(shortcuts.Error!=null)Notify("config",1,"GeoScan",shortcuts.Error,Forms.ToolTipIcon.Warning);
  if(!exitKey)Notify("shortcut",1,"GeoScan ativo","Atalho de saída ocupado. Use este ícone para encerrar.",Forms.ToolTipIcon.Info);
 }
 readonly Stopwatch age=Stopwatch.StartNew();
 List<string[]> data=new List<string[]>();
 volatile bool closing;
 bool disposed;
 internal bool IsDisposed {get{return disposed;}}
 HwndSource hotkeySource;
 IntPtr hotkeyHwnd;
 void AttachHost(System.Windows.Window host){
  if(host==null)return;
  var hwnd=new WindowInteropHelper(host).Handle;
  if(hwnd==IntPtr.Zero)return;
  var source=HwndSource.FromHwnd(hwnd);
  if(source==null)return;
  hotkeyHwnd=hwnd;
  hotkeySource=source;
  hotkeySource.AddHook(HotkeyHook);
  RegisterHotKeys();
 }
 void RegisterHotKeys(){
  if(Session.Replay||hotkeyHwnd==IntPtr.Zero)return;
  for(int id=1;id<=11;id++){
   bool ok=RegisterHotKey(hotkeyHwnd,id,0x4006,shortcuts[id]);
   shortcuts.Registered(id,ok);
   if(id==1)exitKey=ok;
  }
 }
 void UnregisterHotKeys(){
  if(Session.Replay||hotkeyHwnd==IntPtr.Zero)return;
  for(int id=1;id<=11;id++)UnregisterHotKey(hotkeyHwnd,id);
 }
 IntPtr HotkeyHook(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
  if(msg!=0x312)return IntPtr.Zero;
  int id=wParam.ToInt32();
  if(id<1||id>11)return IntPtr.Zero;
  handled=true;
  if(id==10)ToggleSites();
  else if(id==11)NextSite();
  else if(id==9)ToggleSound();
  else if(id==8)ToggleDrops();
  else if(id==6)ToggleRecovery();
  else if(id==7)MarkRecovery();
  else if(id==1)AskExit();
  else if(id==2){
   showSites=false;showDrops=false;recovery.active=false;ClearDestination();returnHome=false;showTrail=!showTrail;
  }else if(id==3){
   ToggleHomeNow();
  }else if(id==4){
   NextFilter();
  }else if(id==5){
   OpenSelector();
  }
  return IntPtr.Zero;
 }
 void ToggleHomeNow(){
  away=false;arrival.Reset();
  if(data.Count==0||!health.Fresh||health.State!=Health.Live)return;
  var old=trail.home;
  trail.ToggleHome(age.ElapsedMilliseconds>1400?null:data.Find(v=>v[0]=="player"));
  try{if(places!=null)places.SaveHome(trail.home);}
  catch(Exception ex){trail.home=old;ShowNotice(ex.Message,"Falha ao salvar base");}
  if(trail.home==null)returnHome=false;
 }
 internal void Sample(List<string[]> ready){
  var frame=String.Join("|",ready.ConvertAll(r=>String.Join(",",r)));
  if(!health.Accept(frame,true,engine==null?0:engine.QueueMs)){ClearReading();if(Session.Recording)Session.Record("");return;}
  if(gate.Expired(soundClock.ElapsedMilliseconds))Suspend();
  Recognize(ready);
  if(Discreet){
   ready=SafeRows(ready);
   frame=String.Join("|",ready.ConvertAll(r=>String.Join(",",r)));
  }
  if(Session.Recording)Session.Record(frame);
  gate.Clear();
  bool hadThreat=threat!=null;
  data=ready;age.Restart();UpdateWarden();
  if(threat!=null||hadThreat){
   if(AlertChanged!=null)AlertChanged();
   if(threat!=null&&soundTimer.IsEnabled)pulse.Tick(soundClock.ElapsedMilliseconds,threat.range,engine!=null&&health.Fresh,threat.angle);
   UpdateMicro();
  }
  IndexSites();
  var player=data.Find(v=>v[0]=="player");
  trail.Record(player);
  bool died=ReadDeath(data.Find(v=>v[0]=="death"));
  if(died){returnHome=false;manualView=false;showSites=false;showDrops=false;recovery.active=true;}
  if(player!=null){var loc=Trail.Block(player);MoveRoute(loc,died);drops.Update(ready,loc,recovery.last);
   recovery.last=loc;}
  if(player!=null){
   if(trail.home!=null){
    var b=Trail.Block(player);
    bool here=b[0]==trail.home[0]&&b[1]==trail.home[1]&&b[2]==trail.home[2];
    if(here&&away){
     arrival.Restart();
     if(Environment.GetEnvironmentVariable("GEOSCAN_VERIFY_RETURN")=="1"){
      try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"GeoScan-last-return.txt"),DateTime.UtcNow.ToString("O"));}
      catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
    away=!here;
   }
  }
 }
 void StartReader(){
  age.Restart();
  if(!health.Check(game)){ClearReading();return;}
  engine=new EngineClient(game,dispatcher,"radar",line=>{
   var rows=new List<string[]>();
   if(line!="")foreach(string row in line.Split('|'))rows.Add(row.Split(','));
   Sample(rows);
  },Discontinuity);
 }
 Radar(Process g){
  game=g;
  soundTimer.Tick+=(o,e)=>{if(!closing&&threat!=null)pulse.Tick(soundClock.ElapsedMilliseconds,threat.range,engine!=null&&health.Fresh&&data.Count>0&&age.ElapsedMilliseconds<1200,threat.angle);};
  timer.Tick+=(o,e)=>{
   if(game.HasExited){health.Set(Health.Lost,"Minecraft fechado");ClearReading();Close();return;}
   if(health.Expire())ClearReading();
   if(gate.Expired(soundClock.ElapsedMilliseconds))Suspend();
   if(!Session.Replay&&watch.Tick(health.Monitored,soundClock.ElapsedMilliseconds))SignalLost();
   UpdateMicro();
   if(threat==null&&nextNotice<=soundClock.ElapsedMilliseconds&&alerts.Dispatch(soundClock.ElapsedMilliseconds))
    nextNotice=soundClock.ElapsedMilliseconds+4500;
   if(health.State==Health.Blocked)return;
   if(age.ElapsedMilliseconds>1400&&data.Count!=0){health.Set(Health.Lost,"Amostra expirada");ClearReading();}
  };
 }
 internal void Close(){Dispose();}
 public void Dispose(){
  if(disposed)return;
  disposed=true;
  closing=true;
  ChangeRoute();
  timer.Stop();
  soundTimer.Stop();
  UnregisterHotKeys();
  if(hotkeySource!=null){hotkeySource.RemoveHook(HotkeyHook);hotkeySource=null;}
  hotkeyHwnd=IntPtr.Zero;
  if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
  if(trayIcon!=null){trayIcon.Dispose();trayIcon=null;}
  if(micro!=null){micro.Close();micro=null;}
  pulse.Dispose();
  StopReader();
  var handler=Closed;
  if(handler!=null)handler(this,EventArgs.Empty);
 }
 static double N(string n){return double.Parse(n,CultureInfo.InvariantCulture);}
 static string[] labels={"Diamante","Esmeralda","Ferro","Carvão","Cobre","Ouro","Lápis-lazúli","Redstone","Detritos","Quartzo"};
 static string[] colors={"61EAFF","00D883","BFC4CA","000000","B47747","FFE300","729EFF","FF6474","D19E93","F6F2FF"};
}
