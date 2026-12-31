using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace GeoScan.Core {
// A short gap keeps the world profile; a long one suspends it.
sealed class LossGate {
 public const int GraceMs=4000;
 long since=-1;
 public void Lost(long now){if(since<0)since=now;}
 public bool Expired(long now){return since>=0&&now-since>=GraceMs;}
 public void Clear(){since=-1;}
}

// What a suspended world needs to continue where it stopped.
sealed class Stash {
 internal Places World;
 internal CompassPoint[] Deaths;
 internal bool Recovering,Manual,Returning;
 internal System.Collections.Generic.List<int[]> Points;
 internal FlightLog Flight;
 internal long LastReading;
 internal System.Collections.Generic.List<Visit> Rescue;
 internal Journey Route;
 internal DeathEntry Selected;
 internal bool Unassigned;
}

internal sealed class RadarSession {
 internal readonly LossGate gate=new LossGate();
 internal readonly Trail trail=new Trail();
 internal CompassPoint compass=new CompassPoint(null);
 internal Recovery recovery=new Recovery(null);
 internal bool manualView,returnHome,manualSession;
 internal DeathEntry selectedDeath;
 internal string AutoReason="";
 internal readonly Journey route=new Journey();
 internal FlightLog flight=new FlightLog();
 internal long lastReading;
 internal List<Visit> rescuePath;

 internal void ResetRoute(){
  ResetHistory();rescuePath=null;flight=new FlightLog();lastReading=0;route.Stop();
 }
 Stash stash;
 internal string SuspendedWorld {get{return stash==null||places!=null?null:stash.World.Name;}}
 // Continuity is unknown: stop writing to the profile until the player confirms it.
 internal void Suspend(Action<Places> bind){
  gate.Clear();
  var keep=stash;
  if(places!=null){
   keep=new Stash{World=places,Deaths=deaths,Recovering=recovery.active,Manual=manualView,Returning=returnHome,
    Points=new System.Collections.Generic.List<int[]>(trail.points)};
   CaptureRoute(keep);
  }
  bind(null);stash=keep;
 }
 internal void Resume(bool live,Action<Places> bind){
  var s=stash;if(s==null)return;
  if(!live)throw new InvalidOperationException("Aguarde a leitura ao vivo para retomar o mundo.");
  bind(s.World);
  deaths=s.Deaths;compass=deaths[0];recovery.active=s.Recovering;manualView=s.Manual;returnHome=s.Returning;
  trail.points.AddRange(s.Points);
  RestoreRoute(s);
 }
 void CaptureRoute(Stash s){
  s.Flight=flight;s.LastReading=lastReading;s.Rescue=rescuePath;s.Route=route.Snapshot();
  s.Selected=selectedDeath;s.Unassigned=unassignedSelection;
 }
 void RestoreRoute(Stash s){
  flight=s.Flight;lastReading=s.LastReading;rescuePath=s.Rescue;route.Restore(s.Route);
  selectedDeath=s.Selected;unassignedSelection=s.Unassigned;
 }
 internal Places places;
 CompassPoint[] deaths;
 internal int generation;
 internal void SetWorld(Places world,Action changing,Action startHistory){
  var home=world==null?null:world.ReadHome();
  var points=new CompassPoint[3];
  for(int i=0;i<3;i++)points[i]=new CompassPoint(world==null?null:world.InDimension(i).Death);
  var next=new Recovery(world==null?null:world.Manual);
  changing();ResetRecognition();
  stash=null;gate.Clear();
  places=world;deaths=points;compass=points[0];recovery=next;startHistory();
  trail.home=home;trail.points.Clear();manualView=returnHome=false;
  generation++;
 }
 internal bool ReadDeath(string[] row){
  int dim=0;
  if(row!=null&&row.Length==5&&!int.TryParse(row[4],out dim))return false;
  if(dim<0||dim>2)return false;
  if(deaths==null)return compass.Update(dim==0?row:null);
  bool changed=false;
  for(int i=0;i<3;i++){
   if(i==dim)changed=deaths[i].Update(row);
   else deaths[i].Update(null);
  }
  if(dim!=0&&deaths[dim].fresh)compass.point=null;
  return dim==0&&changed;
 }
 string previousDeath;
 int consistent;
 long nextLearn,nextCheck;
 string candidate;
 void ResetRecognition(){
  if(places!=null)manualSession=false;
  AutoReason="";previousDeath=candidate=null;consistent=0;nextLearn=nextCheck=0;
 }
 static string Landmarks(Places w){return Path.Combine(Path.GetDirectoryName(w.Home),"referencias-v1.txt");}
 static string[] KeysFor(List<string[]> rows){
  return rows.Where(r=>r.Length==9&&r[0]=="vein").Select(r=>String.Join(",",r.Skip(1).Take(4))).Distinct().Take(64).ToArray();
 }
 static bool TerrainMatch(string file,string[] keys){
  if(keys.Length<6||!File.Exists(file))return false;
  var matches=keys.Intersect(File.ReadLines(file).Take(4096)).ToArray();
  if(matches.Length<6)return false;
  return matches.Select(k=>k.Split(',')).Select(k=>(int.Parse(k[1])>>4)+","+(int.Parse(k[3])>>4)).Distinct().Count()>=3;
 }
 internal void Recognize(List<string[]> rows,string root,bool live,bool discreet,Action resume,Action<Places> bind){
  if(manualSession)return;
  var death=rows.Find(r=>r.Length==5&&r[0]=="death"&&r[4]=="0");
  string current=death==null?null:String.Join("|",death.Skip(1).Take(3));
  bool stable=current!=null&&current==previousDeath;previousDeath=current;
  long now=DateTime.UtcNow.Ticks;
  try{
   if(places!=null){
    if(now<nextLearn||discreet||!live)return;
    nextLearn=now+TimeSpan.TicksPerSecond*5;
    var marks=KeysFor(rows);if(marks.Length<6)return;
    var path=Landmarks(places);
    var old=File.Exists(path)?File.ReadLines(path).Take(4096).ToArray():new string[0];
    if(marks.Except(old).Any())Places.Write(path,String.Join(Environment.NewLine,marks.Concat(old).Distinct().Take(4096)));
    return;
   }
   if(!live){candidate=null;consistent=0;return;}
   if(now<nextCheck)return;
   if(current!=null&&!stable)return;
   nextCheck=now+TimeSpan.TicksPerMillisecond*500;
   var keys=discreet?new string[0]:KeysFor(rows);
   var hits=new List<Places>();string reason="";
   foreach(string name in Places.List(root)){
    var w=new Places(root,name,0);
    var last=new DeathLog(Path.GetDirectoryName(w.Home)).Latest;
    bool same=stable&&last!=null&&(last.Kind=="observed"||last.Kind=="event")&&String.Join("|",last.At)==current;
    bool terrain=TerrainMatch(Landmarks(w),keys);
    if(terrain||same){hits.Add(w);reason=terrain?"terreno":"última morte";}
   }
   if(hits.Count!=1){candidate=null;consistent=0;return;}
   string match=hits[0].Name;
   consistent=candidate==match?consistent+1:1;candidate=match;
   if(consistent<2&&reason=="terreno")return;
   if(SuspendedWorld==match)resume();
   else bind(hits[0]);
   AutoReason=reason;
   if(stable)ReadDeath(death);
  }catch(Exception ex){candidate=null;consistent=0;HistoryError="Perfil automático indisponível · "+ex.Message;}
 }
 internal string HistoryError="";
 internal bool unassignedSelection;
 internal bool NewDeath;
 int[] recorded;
 internal DeathLog Journal(bool unassigned,string root=null){
  if(unassigned)return new DeathLog(Path.Combine(root,"sem-perfil","overworld"));
  if(places==null)throw new InvalidOperationException("Selecione o perfil do mundo.");
  return new DeathLog(Path.GetDirectoryName(places.Home));
 }
 internal void ClearDestination(){selectedDeath=null;NewDeath=false;}
 internal void StartHistory(){
  if(places==null||compass.point==null||compass.dimension!=0)return;
  try{
   var log=Journal(false);
   if(log.Empty)log.Add(compass.point,new DateTimeOffset(File.GetLastWriteTimeUtc(places.Death)).ToUnixTimeMilliseconds(),"legacy");
  }catch(Exception ex){HistoryError=ex.Message;}
 }
 internal void ResetHistory(){
  recorded=null;selectedDeath=null;NewDeath=false;HistoryError="";
 }
 internal void RecordDeath(bool changed,string root){
  if(!compass.fresh||compass.dimension!=0||compass.point==null)return;
  if(!changed&&recorded!=null&&recorded.SequenceEqual(compass.point))return;
  recorded=(int[])compass.point.Clone();
  if(changed&&selectedDeath!=null)NewDeath=true;
  try{
   Journal(places==null,root).Add(recorded,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),changed?"event":"observed");
   HistoryError="";
  }catch(Exception ex){HistoryError=ex.Message;}
 }
}
}
