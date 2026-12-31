using System;
using System.Linq;
using System.Collections.Generic;

namespace GeoScan.Core {
internal interface ITrailStore {
 void Start(int[] point);
 List<int[]> Read();
 void Step(int index,int[] point,bool cut);
}
sealed class Pin {
 internal int Id;
 internal int[] At;
 internal string Name;
 internal bool Favorite;
}
sealed class Visit {
 internal int[] At;
 internal long Time;
 internal bool Break;
 internal int[] Danger;
 internal static bool Connected(int[] a,int[] b){
  return a!=null&&Enumerable.Range(0,3).All(i=>Math.Abs(a[i]-b[i])<=1);
 }
 internal static List<Visit> Layer(IEnumerable<Visit> path,int? y){
  var result=new List<Visit>();int[] previous=null;
  foreach(var v in path){
   if(y.HasValue&&y.Value!=v.At[1]){previous=null;continue;}
   result.Add(new Visit{At=v.At,Time=v.Time,Danger=v.Danger,Break=v.Break||!Connected(previous,v.At)});
   previous=v.At;
  }
  return result;
 }
}
sealed class FlightLog {
 readonly Queue<Visit> buffer=new Queue<Visit>();
 internal void Observe(int[] pos,int[] danger,long ms){
  if(buffer.Count>0&&ms<buffer.Last().Time)buffer.Clear();
  while(buffer.Count>0&&ms-buffer.Peek().Time>60000)buffer.Dequeue();
  var prior=buffer.LastOrDefault();
  if(prior!=null&&ms-prior.Time<220&&prior.At.SequenceEqual(pos)&&(prior.Danger==null)==(danger==null))return;
  buffer.Enqueue(new Visit{At=pos,Danger=danger,Time=ms,Break=prior==null||ms-prior.Time>750||!Visit.Connected(prior.At,pos)});
  while(buffer.Count>600)buffer.Dequeue();
 }
 internal List<Visit> Freeze(long ms,int[] death){
  // The first of the two confirming samples may already be at respawn.
  var points=buffer.Where(v=>v.Time>=ms-60000&&v.Time<ms).ToList();
  points.Add(new Visit{At=death,Time=ms,Break=true});buffer.Clear();return points;
 }
}
sealed class Journey {
 internal readonly List<int[]> Path=new List<int[]>();
 internal int? PinId;
 internal int[] Goal;
 internal string Label,Message;
 internal bool Recording;
 internal int Cursor=-1;
 internal void Stop(string reason=""){Recording=false;Cursor=-1;PinId=null;Goal=null;Label=null;Message=reason;Path.Clear();last=null;}
 internal Journey Snapshot(){
  var copy=new Journey();copy.Restore(this);return copy;
 }
 internal void Restore(Journey other){
  Path.Clear();Path.AddRange(other.Path);
  PinId=other.PinId;Goal=other.Goal;Label=other.Label;Message=other.Message;Recording=other.Recording;Cursor=other.Cursor;
  last=null;
 }
 static int Gap(int[] a,int[] b){return Enumerable.Range(0,3).Max(i=>Math.Abs(a[i]-b[i]));}
 internal void Start(ITrailStore db,int[] here){
  db.Start(here);Stop();Path.Add(here);last=here;Recording=true;Message="Gravando trilha";
 }
 internal void Back(ITrailStore db,int[] here){
  var path=db.Read();
  if(path.Count==0)throw new InvalidOperationException("Inicie uma trilha na entrada primeiro.");
  if(Gap(path.Last(),here)>4)throw new InvalidOperationException("Volte ao fim da trilha em "+String.Join(", ",path.Last())+" antes de retornar.");
  Stop();Path.AddRange(path);last=here;Cursor=Path.Count-1;Advance(here);
 }
 internal void Navigate(Pin p){Stop();PinId=p.Id;Goal=p.At;Label=p.Name;}
 void Advance(int[] p){
  while(Cursor>=0){
   var at=Path[Cursor];
   if(Gap(p,at)>(Cursor==0?0:1)||p[1]!=at[1])break;
   Cursor--;
  }
  if(Cursor<0){Stop("Você chegou à entrada");return;}
  Goal=Path[Cursor];Label="Volta · "+(Cursor+1)+" pontos";
 }
 int[] last;
 internal void Record(ITrailStore db,int[] p,bool death){
  if(death){Stop("Trilha interrompida por morte");last=null;return;}
  if((Recording||Cursor>=0)&&last!=null&&Gap(p,last)>8){Stop("Trilha interrompida por salto de posição");last=null;return;}
  last=p;
  if(Cursor>=0){Advance(p);return;}
  if(!Recording){if(Goal!=null&&p.SequenceEqual(Goal))Stop("Você chegou ao lugar");return;}
  var tip=Path.Last();
  if(p.SequenceEqual(tip))return;
  if(Gap(tip,p)>8){Stop("Trilha interrompida por salto de posição");return;}
  bool replace=false;
  if(Path.Count>1){
   var a=Path[Path.Count-2];int ab=Gap(a,tip),bc=Gap(tip,p);
   replace=Gap(a,p)<=6&&Enumerable.Range(0,3).All(i=>(tip[i]-a[i])*bc==(p[i]-tip[i])*ab);
  }
  if(!replace&&Path.Count>=2048){Stop("Trilha cheia · início preservado");return;}
  int index=Path.Count-(replace?1:0);
  db.Step(index,p,!Visit.Connected(tip,p));
  if(replace)Path[index]=p;else Path.Add(p);
  Message="Gravando trilha · "+Path.Count+" pontos";
 }
}

internal static class Rescue {
 internal static int[] StepTowardDeath(List<Visit> path,int[] here,int[] target){
  if(path==null||target==null||here.SequenceEqual(target))return null;
  int i=path.Count-1;
  while(i>=0&&!path[i].At.SequenceEqual(target))i--;
  for(;i>0&&!path[i].Break&&Visit.Connected(path[i-1].At,path[i].At);i--){
   if(path[i-1].At.SequenceEqual(here))return path[i].At;
  }
  return null;
 }
 internal static List<Visit> RescuePath(List<Visit> snapshot,List<Visit> map){
  var result=new List<Visit>();
  if(snapshot.Count<2)return result;
  var end=snapshot.Last();
  var tip=snapshot[snapshot.Count-2];
  if(end.Time-tip.Time>750||!Visit.Connected(tip.At,end.At))return result;
  if(map!=null&&map.Count>0&&Visit.Connected(map.Last().At,end.At)){
   int start=map.FindLastIndex(p=>p.Break);
   result.AddRange(map.Skip(Math.Max(0,start)));
  }else result.AddRange(snapshot.Take(snapshot.Count-1));
  if(!result.Last().At.SequenceEqual(end.At))result.Add(new Visit{At=end.At,Time=end.Time});
  return result;
 }
}
}
