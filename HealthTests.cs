using GeoScan.Core;
using System;
using System.Diagnostics;
using System.Threading;
using System.IO;
class HealthTests {
 static void Expect(bool ok,string why){if(!ok)throw new Exception(why);}
 static void TestPlaces(){
  var dir=Path.Combine(Path.GetTempPath(),"gs-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{
   string old=Path.Combine(dir,"ultima-morte.csv");
   for(int i=0;i<3;i++){
    var p=new Places(dir,"Local",i);
    p.SaveHome(new[]{0,4,0});p.SaveHome(new[]{i,5,1});
    var line="death,"+i+",50,-1,"+i;
    File.WriteAllText(old,line);p.Import(old);
    Expect(File.ReadAllText(old)==line,"preserve");
    try{p.Import(old);throw new Exception("overwrite");}catch(IOException){}
    new Recovery(p.Manual).Save(new[]{i,5,4},DateTime.UtcNow,true);
   }
   for(int i=0;i<3;i++){
    var p=new Places(dir," local ",i);
    var other=new Places(dir,"Realm",i);
    Expect(p.ReadHome()[0]==i&&new CompassPoint(p.Death).dimension==i&&new Recovery(p.Manual).target[0]==i,"restart");
    Expect(other.ReadHome()==null&&!File.Exists(other.Manual)&&!File.Exists(other.Death),"isolation");
    p.SaveHome(null);Expect(p.ReadHome()==null,"clear");
    Places.Write(p.Home,"bad");
    try{p.ReadHome();throw new Exception("corruption");}catch(InvalidDataException){}
   }
   File.WriteAllText(old,"death,?,10,10,0");
   try{new Places(dir,"Other",0).Import(old);throw new Exception("bad import");}catch(InvalidDataException){}
   File.WriteAllText(old,"C=V");
   Expect(new ShortcutMap(old).Hint('C')=="Ctrl+Shift+V","map");
   File.WriteAllText(old,"C=G");
   Expect(new ShortcutMap(old).Error!=null,"conflict");
   File.WriteAllText(old,"12|34|56|12/02 12:45|?");
   Expect(new Recovery(old).target==null,"bad manual flag");
   File.WriteAllText(old,"12|34|56|31/02 12:45|M");
   Expect(new Recovery(old).target==null,"bad date");
   File.WriteAllText(old,"12|34|56|29/02 12:45|M");
   Expect(new Recovery(old).target!=null,"leap day");
   File.WriteAllText(old,"invalid");
   int played=0;
   using(var alarm=new WardenPulse(old,()=>played++)){
    alarm.Tick(1,5,true);Expect(alarm.Failed&&played==0,"mute corrupt config");
    alarm.Toggle();alarm.Tick(1000,5,true);Expect(played==1&&!alarm.Failed,"explicit restore");
   }
   Expect(WardenAlert.Channel(-Math.PI/2)==1&&WardenAlert.Channel(Math.PI/2)==2&&WardenAlert.Channel(2*Math.PI)==0,"pan angle");
   for(int side=0;side<3;side++)using(var tone=WardenPulse.Tone(side)){
    var bytes=tone.ToArray();long l=0,r=0;
    for(int i=44;i<bytes.Length;i+=4){l+=Math.Abs(BitConverter.ToInt16(bytes,i));r+=Math.Abs(BitConverter.ToInt16(bytes,i+2));}
    Expect(side==0?l==r:side==1?l>3*r:r>3*l,"PCM channels");
   }
   Console.WriteLine("Left, right, centre and 360 degrees PCM OK");
   Console.WriteLine("Malformed audio, invalid destination, explicit restore, leap day OK");
   var world=new Places(dir,"Caverna",0);
   var walk=new Journey();
   var gate=new[]{-3,11,8};
   using(var db=new RouteDb(world)){
    var log=new FlightLog();
    var compass=new CompassPoint(null);
    var oldDeath=new[]{"death","2","11","3","0"};
    Expect(!compass.Update(oldDeath)&&!compass.Update(oldDeath),"no retroactive event");
    for(int i=0;i<65;i++)log.Observe(gate,i==40?new[]{2,11,3}:null,1000*i);
    var newDeath=new[]{"death","-3","11","8","0"};
    Expect(!compass.Update(newDeath)&&compass.Update(newDeath)&&!compass.Update(newDeath),"confirmed once at base");
    db.Capture(log.Freeze(65000,gate));
    var incident=db.Incident(65000);
    Expect(incident.Count==61&&incident[0].Time==5000&&incident[35].Danger[1]==11&&incident[60].Break,"last minute");
    log.Observe(gate,null,70000);db.Capture(log.Freeze(71000,gate));
    Expect(db.Events().Count==2&&db.Incident(71000).Count==2,"second event");
    Console.WriteLine("Black box 60 s, initial and repeated death, two events, Warden OK");
    db.Add("Mina d'água",gate);db.Add("Outra",new[]{0,50,10});
    var id=db.List().Find(p=>p.Name.StartsWith("Mina")).Id;
    db.Rename(id,"Mina de lápis");db.Star(id);
    Expect(db.List()[0].Name=="Mina de lápis"&&db.List()[0].Favorite,"favorite");
    walk.Start(db,gate);
    for(int i=1;i<=6;i++)walk.Record(db,new[]{-3+i,11,8},false);
    walk.Record(db,new[]{3,11,9},false);
    walk.Record(db,new[]{3,10,10},false);
    Expect(walk.Path.Count==4,"simplified route preserves turns");
   }
   using(var db=new RouteDb(world)){
    Expect(db.List()[0].At[0]==-3&&db.List()[0].Favorite,"restart pin");
    var path=db.Map();
    Expect(path.Count==9&&path[8].Time>0&&Visit.Layer(path,10).Count==1,"map persisted");
    Expect(Rescue.StepTowardDeath(path,gate,path[6].At)[0]==-2,"rescue follows trail");
    Expect(Rescue.StepTowardDeath(path,gate,new[]{0,50,50})==null,"off trail");
    path[3].Break=true;
    Expect(Rescue.StepTowardDeath(path,gate,path[6].At)==null,"no rescue across break");
    Console.WriteLine("Rescue steps and gaps OK");
    var recent=new System.Collections.Generic.List<Visit>{new Visit{At=gate,Time=40},new Visit{At=new[]{-2,11,8},Time=270,Break=true}};
    var recovery=Rescue.RescuePath(recent,null);
    Expect(Rescue.StepTowardDeath(recovery,gate,recent[1].At)[0]==-2,"recent observation route without map");
    recent[1].Time=1200;
    Expect(Rescue.RescuePath(recent,path).Count==0,"historical route rejected on gap");
    Console.WriteLine("Rescue without manual trail, stale path rejection OK");
    var levels=Visit.Layer(new[]{path[6],path[8],path[7]},11);
    Expect(levels.Count==2&&levels[1].Break,"no false connection across floors");
    Console.WriteLine("Layered trail, interruption and timestamp OK");
    walk.Back(db,new[]{3,10,10});
    walk.Record(db,new[]{3,11,9},false);
    walk.Record(db,new[]{3,11,8},false);
    Expect(walk.Goal[0]==-3,"backtrack");
    walk.Record(db,gate,false);Expect(walk.Goal==null&&walk.Message.Contains("entrada"),"arrived");
    walk.Start(db,gate);walk.Record(db,new[]{900,50,4},false);
    Expect(!walk.Recording&&db.Read().Count==1,"teleport");
    walk.Start(db,gate);walk.Record(db,gate,true);Expect(!walk.Recording,"death at base");
    db.Remove(db.List()[0].Id);Expect(db.List().Count==1,"remove");
   }
   using(var nether=new RouteDb(world.InDimension(1)))Expect(nether.Read().Count==0&&nether.List().Count==0,"dimension");
   Console.WriteLine("SQLite OK: favorites, restart, route, death, jump, dimension");
   var custom=new ShortcutMap("GHBMFDRLSVN".ToCharArray());
   File.WriteAllText(old,custom.Serialize());
   Expect(new ShortcutMap(old).Hint('C')=="Ctrl+Shift+V","shortcut save");
   try{new ShortcutMap("GHBMFDRLSGN".ToCharArray());throw new Exception("shortcut repeat");}catch(ArgumentException){}
   Console.WriteLine("Worlds, dimensions, recovery and shortcuts OK");
  }finally{Directory.Delete(dir,true);}
 }
 static void TestContinuity(){
  var gate=new LossGate();
  gate.Lost(100);gate.Lost(3000);
  Expect(!gate.Expired(4099)&&gate.Expired(4100),"grace");
  gate.Clear();Expect(!gate.Expired(99999),"grace reset");
  var watch=new LossWatch();
  Expect(!watch.Tick(false,0)&&!watch.Tick(false,9000),"silent before first signal");
  watch.Tick(true,10000);
  Expect(!watch.Tick(false,10100)&&watch.Tick(false,11600)&&!watch.Tick(false,30000),"one alert per loss");
  int sounds=0;
  using(var alarm=new WardenPulse(Path.Combine(Path.GetTempPath(),"gs-"+Guid.NewGuid().ToString("N")),()=>sounds++))alarm.Lost();
  Expect(sounds==1,"lost tone");
  var h=new Health();h.Compatible(Health.Package);
  const string full="player,0,-12,12|angles,30,0|sections,30,decoded,10,confirmed,5|loot_ready";
  Expect(h.Accept(full+"|coverage,20,25",true)&&h.CoverageGap&&Session.Valid(full+"|coverage,20,25",true),"partial coverage");
  Expect(h.Accept(full+"|coverage,25,25",true)&&!h.CoverageGap,"full coverage");
  var dir=Path.Combine(Path.GetTempPath(),"gs-"+Guid.NewGuid().ToString("N"));
  try{
   using(var db=new RouteDb(new Places(dir,"Cheio",0))){
    for(int i=0;i<RouteDb.MaxVisits+20;i++)db.VisitPoint(new[]{i,64,0},false);
    var map=db.Map();
    Expect(map.Count==RouteDb.MaxVisits&&map[0].At[0]==20,"map rotates");
    db.Start(new[]{0,64,0});
    for(int e=1;e<=RouteDb.MaxIncidents+3;e++)db.Capture(new System.Collections.Generic.List<Visit>{new Visit{At=new[]{e,64,0},Time=e*1000,Break=true}});
    var events=db.Events();
    Expect(events.Count==RouteDb.MaxIncidents&&events[0]==35000&&events[events.Count-1]==4000,"black box rotates");
    db.ClearMap();db.ClearIncidents();Expect(db.Events().Count==0,"clear");
   }
  }finally{try{Directory.Delete(dir,true);}catch(IOException){}}
  Console.WriteLine("Grace, lost-signal alert, coverage and rotating storage OK");
 }
 public static void Run(){
  TestContinuity();
  TestPlaces();
  foreach(decimal d in new[]{-17.5m,0m,12.75m,800m})
   Expect(Expedition.ConvertAxis(Expedition.ConvertAxis(d.ToString(),true).ToString(),false)==d,"converter");
  Expect(Math.Floor(Expedition.ConvertAxis("-1",true))==-1,"negative floor");
  bool[] values;
  Expect(Expedition.Decode(Expedition.Encode(160,new[]{true,false}),2,out values)==160&&values[0]&&!values[1],"expedition");
  try{Expedition.Decode("EXP1|0|11",2,out values);throw new Exception("corrupt expedition");}catch(InvalidDataException){}
  Console.WriteLine("Expedition filters and Nether coordinates OK");
  var safe=Radar.SafeRows(new System.Collections.Generic.List<string[]>{new[]{"minecraft:diamond_ore"},new[]{"drop","diamond"},new[]{"warden"},new[]{"player"}});
  Expect(safe.Count==2&&safe[0][0]=="warden"&&safe[1][0]=="player","spoiler filter");
  Console.WriteLine("No-spoiler ore and item redaction OK");
  Expect(Unified.Fit(-2,1366,530,1)==0&&Unified.Fit(1200,1366,530,1.5)==571&&Unified.Fit(100,1280,982,1.5)==0,"monitor bounds");
  Console.WriteLine("Screen bounds at 96/144 dpi OK");
  const string v2="GS2:radar:4200:7,0,4000,4100:loot_ready|minecraft:iron_ore,5,6,7";
  int latency;ulong epoch;
  Expect(EngineClient.Parse(v2,"radar",4250,out latency,out epoch).Contains("minecraft:")&&latency==250&&epoch==7,"GS2 epoch and age");
  foreach(string bad in new[]{"7,1,4000,4100","7,0,2800,4100","0,0,4000,4100","7,0,4000,100","7,0,4000","7,0,4300,4100"})
   Expect(EngineClient.Parse(v2.Replace("7,0,4000,4100",bad),"radar",4250)=="","reject invalid GS2");
  Console.WriteLine("GS2 epoch, dimension, source age, coverage and truncation OK");
  const string packet="GS1:radar:10:minecraft:iron_ore,5,6,7";
  Expect(EngineClient.Parse(packet,"radar",11)=="minecraft:iron_ore,5,6,7","packet");
  Expect(EngineClient.Parse(packet,"fauna",11)==""&&EngineClient.Parse(packet,"radar",1410)==""&&
   EngineClient.Parse(packet.Replace("GS1","GS2"),"radar",11)=="","reject stale module/version");
  WardenAlert last=null;
  int i=0;
  foreach(double d in new[]{36,32,33,34.99,35,16,17,18.99,19,33,35}){
   var w=new WardenAlert{range=d};w.Follow(last);
   Expect(w.Level==new[]{1,2,2,2,1,3,3,3,2,2,1}[i++],"Warden "+d);last=w;
  }
  const string sample="player,0,-12,12|angles,30,0|sections,30,decoded,10,confirmed,5|loot_ready";
  var h=new Health();
  Expect(h.State==Health.Waiting&&!h.Monitored,"initial");
  Expect(!h.Compatible("unknown")&&!h.Accept(sample,true)&&h.State==Health.Blocked,"unknown");
  h=new Health();
  Expect(h.Compatible(Health.Package)&&h.Accept(sample,true)&&h.Monitored,"live");
  Expect(h.Accept("player,0,0,0",true)&&h.State==Health.Partial&&!h.Monitored,"no index");
  foreach(string row in new[]{"player,0,-65,0","player,NaN,0,0","player,1,2,3|angles,0,92","player,0,0,0|warden,0,1","broken",""})
   Expect(!h.Accept(row,true)&&!h.Monitored&&h.State==Health.Lost,row);
  Expect(!h.Accept("0,1,0,0|cow,0,999,2,1",false),"animal");
  Expect(h.Accept(sample,true),"restore");
  long due=100;
  foreach(var line in new[]{"90\t"+sample,"101\t"+sample+"|death,none|death,none","102\t"+sample+"|sections,0,decoded,10,confirmed,0","103\t"+sample+"|site,chest,1,2,3,-1","104\t"+sample+"|loot_ready","105\t"+sample+"|minecraft:gold_ore,2,3,4,-3,dy,1"}){
   try{Session.ReadFrame(line,true,ref due);throw new Exception("Replay accepted bad record");}catch(InvalidDataException){}
   Expect(due==100,"timestamp advanced on rejected replay");
  }
  Expect(Session.ReadFrame("200\t"+sample,true,ref due)==sample,"valid replay");
  Console.WriteLine("Replay: 6 invalid records rejected, valid frame accepted");
  var watch=Stopwatch.StartNew();
  while(!h.Expire()&&watch.ElapsedMilliseconds<2100)Thread.Sleep(20);
  Expect(watch.ElapsedMilliseconds<2000&&!h.Monitored&&h.State==Health.Lost,"timeout");
  watch.Stop();int age;
  EngineClient.Parse(packet,"radar",1340,out age);
  Expect(age==1330&&h.Accept(sample,true,age),"age from GS1");
  Thread.Sleep(100);
  Expect(h.Expire()&&!h.Monitored,"queue time must not restart the timeout");
  Console.WriteLine("GS1 age 1330 ms + 100 ms elapsed: expired");
  Expect(!h.Check(null)&&!h.Monitored,"closed");
  Console.WriteLine("Health OK. Timeout "+watch.ElapsedMilliseconds+"ms");
 }
}
