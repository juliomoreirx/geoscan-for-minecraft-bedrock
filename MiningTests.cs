using GeoScan.Core;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;

// Verify.exe only. Use real persistence in a fresh portable directory.
partial class Radar {
 static void ExpectMining(bool condition,string scenario){
  if(!condition)throw new Exception("Mining: "+scenario);
 }
 internal static void CharacterizeMining(){
  if(!Session.Portable||File.Exists(prefs)||File.Exists(prefs+".v1"))
   throw new InvalidOperationException("A fresh portable fixture is required.");
  Directory.CreateDirectory(Path.GetDirectoryName(prefs));
  string legacy="gold\nredstone\nunknown\ngold";
  string versioned=prefs+".v1";
  using(var r=Embed(Process.GetCurrentProcess())){
   r.LoadSelection();ExpectMining(r.selected==1023,"default");
   File.WriteAllText(prefs,legacy);r.LoadSelection();
   ExpectMining(r.selected==160,"legacy IDs and duplicates");
   r.NextFilter();ExpectMining(r.filter==5,"gold");
   r.NextFilter();ExpectMining(r.filter==7,"redstone");
   r.NextFilter();ExpectMining(r.filter==-1,"all selected");
   r.NextFilter();r.ApplyOres(513);
   ExpectMining(r.filter==-1&&File.ReadAllText(versioned)=="GeoScan.Filters/1\ndiamond\nquartz","format and order");
   ExpectMining(File.ReadAllText(prefs)==legacy,"legacy preserved");
  }
  using(var r=Embed(Process.GetCurrentProcess())){
   r.LoadSelection();ExpectMining(r.selected==513,"reopen and prefer v1");
   r.ApplyOres(160);
   r.SelectOres(1);r.LoadSelection();ExpectMining(r.selected==160,"overwrite and reload");
   foreach(string text in new[]{"","unknown","GeoScan.Filters/2\niron"}){
    File.WriteAllText(versioned,text);r.SelectOres(4);r.LoadSelection();
    ExpectMining(r.selected==4&&File.ReadAllText(versioned)==text,"unsupported file unchanged");
   }
   foreach(int bad in new[]{0,1024,-1}){
    try{r.SelectOres(bad);throw new Exception("invalid mask accepted");}catch(ArgumentOutOfRangeException){}
   }
   Console.WriteLine("PASS mining preferences: legacy, v1, order, reopen, replacement, malformed input, masks");
   r.SelectOres(5);
   Action<string> read=s=>r.Sample(("player,0.5,20,0.5|angles,0,0|sections,30,decoded,10,confirmed,5|loot_ready|"+s).Split('|').Select(t=>t.Split(',')).ToList());
   read("minecraft:diamond_ore,8,20,0,8,dy,0|minecraft:iron_ore,12,20,0,12,dy,0|minecraft:gold_ore,1,20,0,1,dy,0");
   ExpectMining(r.View().Aim.Key=="0/8/20/0"&&r.View().Rows.Count==2,"nearest selected");
   read("focus,0,8,20,0|minecraft:deepslate_diamond_ore,2,20,0,2,dy,0|minecraft:iron_ore,1,20,0,1,dy,0");
   ExpectMining(r.View().Aim.Key=="0/8/20/0"&&r.View().Rows.Count==2,"identity before distance, one row per kind");
   read("minecraft:iron_ore,1,20,0,1,dy,0");
   ExpectMining(r.View().Aim==null&&r.oreLock.Waiting,"missing target paused");
   r.SelectOres(4);ExpectMining(r.View().Aim.Key=="2/1/20/0","filter resets focus");
   r.SelectOres(5);r.Priority=0;r.VeinMode(true);
   read("vein,0,40,20,0,40,20,0,1|vein,2,1,20,0,1,20,0,4|vein,0,41,20,0,41,20,0,8");
   var first=r.View().Aim;
   ExpectMining(first.Key=="0,40,20,0"&&r.View().Rows.Count==2,"priority and inclusive radius");
   r.MarkVein("wrong");ExpectMining(r.View().Aim.Key==first.Key,"stale mark");
   r.MarkVein(first.Key);ExpectMining(r.View().Aim.Key=="2,1,20,0","mined");
   r.ResetVeins();ExpectMining(r.View().Aim.Key==first.Key,"restore");
   r.ResetVeins();r.Priority=1;
   read("vein,2,3,22,0,3,22,0,4|vein,0,5,20,0,5,20,0,4");
   ExpectMining(r.View().Aim.Key=="0,5,20,0","vertical penalty");
   var focus=new FocusLock();var choices=new List<Signal>{new Signal("A",0,0,0,""){Key="a"}};
   focus.Pick("f",choices,0);choices[0].Key="b";
   ExpectMining(focus.Pick("f",choices,100)==null&&focus.Pick("f",choices,1899)==null&&focus.Pick("f",choices,1900).Key=="b","1800ms grace");
   Console.WriteLine("PASS mining focus, filters, loss, veins, priority, rank and radius");
  }
 }
}
