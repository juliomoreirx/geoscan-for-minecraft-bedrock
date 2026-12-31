using System;
using System.Collections.Generic;
using GeoScan.Core;

static class RadarCharacterization {
 static void Check(bool ok,string rule){
  if(!ok)throw new Exception("Radar: "+rule);
 }
 static List<string[]> Rows(params string[] lines){
  return new List<string[]>(Array.ConvertAll(lines,s=>s.Split(',')));
 }
 static void TrailAndBase(){
  var t=new Trail();
  var home=new[]{"player","-0.2","-8.1","3.99"};
  t.ToggleHome(home);
  Check(String.Join(",",t.home)=="-1,-9,3","floor negative coordinates");
  Check(t.ReturnHint(new[]{-1,-10,3})=="Suba 1 bloco","vertical hint");
  Check(t.ReturnHint(new[]{1,-9,0})=="2 oeste   +   3 sul","horizontal hint");
  t.Record(new[]{"player","0","-9","3"});
  t.Record(new[]{"player","2","-8","3"});
  Check(t.points.Count==1,"skip short step");
  t.Record(home);t.Record(home);
  Check(t.points.Count==2&&t.ReturnHint(t.points[1])=="Você chegou à base","arrival and duplicate");
  t.Record(new[]{"player","-1","-7","3"});
  Check(t.points.Count==3,"two-layer step");
  foreach(string x in new[]{"2","5","8","11","14"})t.Record(new[]{"player",x,"-7","3"});
  Check(t.points.Count==5&&t.points[0][0]==2&&t.points[4][0]==14,"five most recent steps");
  t.ToggleHome(null);
  Check(t.home==null&&t.points.Count==5,"clear only home");
 }
 static void Loot(){
  var d=new Drops();var here=new[]{0,0,0};
  var rows=Rows("loot_ready","drop,bone,0,0,0","drop,bow,1,0,0","drop,redstone,7,0,0","drop,diamond,6,0,0","drop,unknown,11,0,0");
  Check(!d.Update(Rows("loot_ready"),here,null),"first sample");
  Check(d.Update(rows,here,new[]{3,4,0}),"four new nearby kinds at movement limit");
  Check(d.goal[0]==6&&d.best.Count==4&&d.best[0].Label=="Diamante"&&d.best[1].Label=="Redstone","valuable center, inclusive radius and order");
  Check(!d.Update(rows,here,here),"no repeat burst");
  Check(!d.Update(Rows(),here,here)&&!d.ready&&d.goal==null&&d.best.Count==0,"no stale group");
 }
 static void Sites(){
  var sites=Landmark.Read(Rows("site,trapped_chest,3,4,0,5.0","site,sculk_sensor,0,0,0,0.5","site,chest"));
  Check(sites.Count==2&&!sites[0].chest&&sites[1].chest,"valid sites ordered by range");
  Check(sites[1].Near(sites[0],5)&&!sites[1].Near(sites[0],4.99),"3D radius");
 }
 static void Warden(){
  Check(WardenAlert.Find(Rows("warden,1,0,0"))==null,"no player");
  var w=WardenAlert.Find(Rows("player,0,0,0","angles,0,0","warden,0,0,20","warden,-10,0,0","warden,10,0,0"));
  Check(w.x==-10&&w.Direction=="Direita"&&w.Level==3,"nearest, stable tie and heading");
  var next=WardenAlert.Find(Rows("player,0,0,0","warden,0,0,-18"));
  Check(next.Direction=="Norte"&&next.Level==2,"cardinal fallback");
  next.Follow(w);Check(next.Level==3,"warning hysteresis");
  Check(WardenAlert.Find(Rows("player,0,0,0","warden,0,-4,0")).Direction=="Na vertical","vertical");
  Check(WardenPulse.Interval(-1)==200&&WardenPulse.Interval(16)==850&&WardenPulse.Interval(40)==1500,"pulse limits");
  Check(WardenPulse.Channel(-Math.PI/2)==1&&WardenPulse.Channel(0)==0&&WardenPulse.Channel(Math.PI/2)==2,"stereo");
 }
 internal static void Run(){
  TrailAndBase();Loot();Sites();Warden();
  Console.WriteLine("Radar characterization OK: trail, base, drops, sites, Warden");
 }
}
