using GeoScan.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

// Verify.exe only. Every run receives an isolated copy of the 2.5.0 fixture.
partial class Radar {
 static void CheckTrip(bool ok,string detail){
  if(!ok)throw new Exception("Journey: "+detail);
 }
 internal static void CharacterizeJourney(){
  if(!Session.Portable)throw new InvalidOperationException("Use isolated fixture");
  using(var r=Embed(Process.GetCurrentProcess())){
   try{r.CheckJourney();}finally{r.ChangeRoute();}
  }
 }
 void CheckJourney(){
  recognitionRoot=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"reference");
  var a=new Places(recognitionRoot,"Reference",0);
  var folder=Path.GetDirectoryName(a.Home);
  var before=Directory.GetFiles(folder).ToDictionary(p=>p,File.ReadAllBytes);
  SetWorld(a);
  CheckTrip(trail.home.SequenceEqual(new[]{-3,66,8})&&recovery.manual&&recovery.target.SequenceEqual(new[]{9,-8,6}),"base and manual");
  CheckTrip(compass.point.SequenceEqual(new[]{-2,64,9})&&!compass.fresh,"stored compass is not live");
  var log=Journal(false);
  CheckTrip(log.Load().Count==2&&log.Load().Last().At[0]==18,"history");
  using(var db=new RouteDb(a)){
   var pin=db.List().Single();
   CheckTrip(pin.Favorite&&pin.Name=="Mina Norte"&&pin.At.SequenceEqual(new[]{-8,-42,3}),"favorite");
   CheckTrip(db.Read().Count==3&&db.Map().Count==3,"trail and visits");
   var trace=db.Incident(db.Events().Single());
   CheckTrip(trace.Count==2&&trace[0].Danger[0]==-6&&trace[1].Break,"black box");
   var back=new Journey();
   back.Back(db,new[]{-2,64,9});
   CheckTrip(back.Goal.SequenceEqual(new[]{-3,64,8}),"return step");
   back.Record(db,new[]{-3,64,8},false);
   CheckTrip(back.Goal==null&&back.Cursor==-1,"arrival");
  }
  CheckTrip(before.Count==5&&before.All(f=>File.ReadAllBytes(f.Key).SequenceEqual(f.Value)),"no file rewritten on load");
  Console.WriteLine("PASS 2.5.0 fixture: five original files unchanged on read");

  Action<int,int> sample=(x,death)=>Sample(new List<string[]>{
   new[]{"player",x.ToString(),"64","9"},new[]{"angles","0","0"},
   new[]{"sections","30","decoded","10","confirmed","5"},new[]{"loot_ready"},
   new[]{"death",death.ToString(),"64","9","0"}});
  sample(-3,-2);sample(-3,-2);
  CheckTrip(log.Load().Count==2&&compass.fresh,"initial observation");
  Travel("start",Generation);sample(-2,-2);
  Sample(new List<string[]>());
  CheckTrip(!View().HasPlayer&&route.Recording&&Profile=="REFERENCE","short loss");
  Discontinuity();
  CheckTrip(SuspendedWorld=="REFERENCE"&&!route.Recording&&store==null,"suspended");
  sample(-2,-2);
  CheckTrip(SuspendedWorld=="REFERENCE","single sample");
  sample(-2,-2);
  CheckTrip(Profile=="REFERENCE"&&AutoReason!=""&&route.Recording&&store!=null,"automatic restore");
  sample(-1,-1);
  CheckTrip(route.Recording&&log.Load().Count==2,"unconfirmed death");
  sample(100,-1);sample(100,-1);
  CheckTrip(!route.Recording&&recovery.active&&log.Load().Count==3&&log.Latest.At[0]==-1,"confirmed death and respawn");
  var events=store.Events();
  CheckTrip(events.Count==2&&store.Incident(events.First()).Last().At[0]==-1,"death point instead of spawn");
  CheckTrip(!store.Incident(events.First()).Any(v=>v.At[0]==100),"respawn excluded");
  var other=new Places(recognitionRoot,"Other",0);other.Create();
  SetWorld(other);
  CheckTrip(!HasBase&&selectedDeath==null&&!recovery.active&&Journal(false).Empty&&store==null,"world isolation");
  SetWorld(a);
  CheckTrip(Journal(false).Load().Count==3&&HasBase,"original profile preserved");
  Console.WriteLine("PASS loss, suspension, automatic restore, death, respawn, switch and reopen");
 }
}
