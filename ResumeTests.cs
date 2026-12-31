using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

// Compiled into Verify.exe only. Never start the game reader or use installed profiles.
partial class Radar {
 internal static int TestResume(){
  int failures=0;
  foreach(string scenario in new[]{"mode","shortcut","same","different","ambiguous","temporary","explicit"}){
   try{
    using(var r=Embed(Process.GetCurrentProcess()))r.CheckResume(scenario);
    Console.WriteLine("PASS resume "+scenario);
   }catch(Exception ex){Console.WriteLine("FAIL resume "+scenario+" "+ex.Message);failures++;}
  }
  return failures;
 }
 void CheckResume(string scenario){
  recognitionRoot=Path.GetFullPath(Path.Combine("build","resume-"+Guid.NewGuid().ToString("N")));
  var a=new Places(recognitionRoot,"A",0);
  var b=new Places(recognitionRoot,"B",0);
  a.Create();b.Create();
  var first=new DeathLog(Path.GetDirectoryName(a.Home));
  var second=new DeathLog(Path.GetDirectoryName(b.Home));
  first.Add(new[]{12,20,0},1700000000000L,"observed");
  first.Add(new[]{34,20,0},1700000001000L,"observed");
  second.Add(new[]{scenario=="ambiguous"?34:56,20,0},1700000002000L,"observed");
  Action<int> frame=x=>Sample(new List<string[]>{
   new[]{"player","0","20","0"},new[]{"angles","0","0"},
   new[]{"sections","30","decoded","10","confirmed","5"},new[]{"loot_ready"},
   new[]{"death",x.ToString(),"20","0","0"}});
  SetWorld(a);frame(34);frame(34);
  ChooseDeath(first.Load()[1],Generation,false);
  Discontinuity();
  if(SuspendedWorld!="A"||places!=null)throw new Exception("setup");
  if(scenario=="mode")VeinMode(true);
  if(scenario=="shortcut")ClearDestination();
  if(scenario=="temporary")Command("temp");
  if(scenario=="explicit")SetWorld(b);
  if(scenario=="mode"||scenario=="shortcut"){
   if(SuspendedWorld!="A")throw new Exception("lost suspended world");
   Resume();
  }else{
   int x=scenario=="different"||scenario=="explicit"?56:34;
   frame(x);
   if(scenario=="same"&&places!=null)throw new Exception("single reading accepted");
   frame(x);
  }
  if(scenario=="ambiguous"){
   if(SuspendedWorld!="A"||places!=null||selectedDeath!=null)throw new Exception("ambiguous match");
   Resume();
  }
  if(SuspendedWorld!=null)throw new Exception("still suspended");
  if(scenario=="temporary"){
   if(places!=null||!manualSession)throw new Exception("temporary override");
  }else if(scenario=="different"||scenario=="explicit"){
   if(Profile!="B"||selectedDeath!=null||recovery.active)throw new Exception("old target leaked");
  }else if(Profile!="A"||selectedDeath==null||selectedDeath.At[0]!=12||!recovery.active)
   throw new Exception("previous destination missing");
  if(first.Load().Count!=2||second.Load().Count!=1)throw new Exception("unexpected journal writes");
 }
}
