using GeoScan.Core;
using System;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
class Verify {
 static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static object Get(Form f,string name){var field=f.GetType().GetField(name,flags);return field!=null?field.GetValue(f):f.GetType().GetProperty(name,flags).GetValue(f,null);}
 static int Live(bool radar){
  var games=Process.GetProcessesByName("Minecraft.Windows");
  if(games.Length!=1)return 10;
  using(var f=radar?(Form)Activator.CreateInstance(typeof(Radar),flags,null,new object[]{games[0],10,10,0,true,true},null):new Fauna()){
   var handle=f.Handle;
   var health=(Health)Get(f,"health");
   try{
    f.GetType().GetMethod("StartReader",flags).Invoke(f,radar?new object[]{0}:null);
    var clock=Stopwatch.StartNew();var stable=new Stopwatch();
    while(clock.ElapsedMilliseconds<25000){
     Application.DoEvents();System.Threading.Thread.Sleep(25);
     if(health.State!=Health.Live||health.Expire()){stable.Reset();continue;}
     stable.Start();
     if(stable.ElapsedMilliseconds<3000)continue;
     InputTests.Render(f,radar?"radar":"fauna");using(var bitmap=new Bitmap(f.Width,f.Height)){
      f.DrawToBitmap(bitmap,new Rectangle(0,0,f.Width,f.Height));
      bitmap.Save(radar?"build/realradar.png":"build/realfauna.png");
     }
     Console.WriteLine(health.State+" "+health.Detail+" Warden="+health.Monitored);return 0;
    }
    Console.WriteLine(health.State+" "+health.Detail);return 11;
   }finally{
    var engine=(EngineClient)Get(f,"engine");if(engine!=null)engine.Dispose();
    var child=(Process)Get(f,"reader");
    if(child!=null&&!child.HasExited&&child.ProcessName==(radar?"locator":"animals")){child.Kill();child.WaitForExit(2000);}
   }
  }
 }
 [STAThread]static int Main(string[] args){
  if(args[0]=="engine")return EngineTests.Run(int.Parse(args[1]),args.Length>2);
  if(args[0]=="live")return Live(args[1]=="radar");
  if(args[0]=="journey"){Radar.CharacterizeJourney();return 0;}
  if(args[0]=="fauna-state"){Fauna.CharacterizeFauna();return 0;}
  if(args[0]=="mining"){Radar.CharacterizeMining();return 0;}
  if(args[0]=="dialogs"){DialogTests.Run();return 0;}
  if(args[0]=="characterize"){RadarCharacterization.Run();return 0;}
  if(args[0]=="resume")return Radar.TestResume();
  if(args[0]=="health"){HealthTests.Run();InputTests.Run();return 0;}
  string module=args[0];
  bool radar=module=="radar";
  string path=Path.GetFullPath("build/"+module+args[2]+".gsrec");
  string[] frames=radar?new[]{"player,1,20,4|angles,0,0|minecraft:iron_ore,4,20,4,3.50,dy,0","player,2,20,4|angles,90,0|warden,2,20,14|minecraft:diamond_ore,5,20,4,3.50,dy,0"}:new[]{"1,20,4,0|cow,11,20,4,3","2,20,4,90|cow,10,20,4,3|pig,4,20,4,8"};
  if(args[1]=="record"){
   if(!Session.Init(new[]{"--record",path,"overworld"},module))return 1;
   Session.Record(frames[0]);System.Threading.Thread.Sleep(300);Session.Record(frames[1]);return 0;
  }
  if(!Session.Init(new[]{"--replay",path},module))return 2;
  using(var f=radar?(Form)Activator.CreateInstance(typeof(Radar),flags,null,new object[]{Process.GetCurrentProcess(),10,10,0,true,true},null):new Fauna()){
   f.Opacity=0;f.ShowInTaskbar=false;f.Show();
   var clock=Stopwatch.StartNew();int n=0;
   while(clock.ElapsedMilliseconds<3500&&n<2){
    Application.DoEvents();System.Threading.Thread.Sleep(5);
    if(Get(f,"reader")!=null||Get(f,"engine")!=null)throw new Exception("Unexpected reader");
    string got;
    if(radar){
     var rows=(List<string[]>)Get(f,"data");
     got=String.Join("|",rows.ConvertAll(r=>String.Join(",",r)));
     if(got==frames[1]&&(WardenAlert.Find(rows).range!=10||Radar.Nearest(rows)[0][0]!="minecraft:diamond_ore"))return 3;
    }else got=(string)Get(f,"frame");
    if(got!=frames[n])continue;
    string packet="GS1:"+module+":42:"+frames[n];
    if(EngineClient.Parse(packet,module,43)!=got)return 8;
    Deck deck=radar?((Radar)f).View():((Fauna)f).View();
    if(radar&&n==1){
     if(deck.Aim!=null||!((Radar)f).oreLock.Waiting)throw new Exception("missing block must not silently change target");
     ((Radar)f).SelectOres(1);deck=((Radar)f).View();
    }
    if(!deck.HasPlayer||deck.Aim==null||deck.Aim.Name.IndexOf(radar?n==0?"Ferro":"Diamante":"Vaca")!=0)return 9;
    Unified.RenderTest(deck,module);
    InputTests.Render(f,module);using(var img=new Bitmap(f.Width,f.Height))f.DrawToBitmap(img,f.ClientRectangle);
    Console.WriteLine(module+" frame "+n+" @"+clock.ElapsedMilliseconds+" ms");n++;
   }
   if(radar&&n==2){
    var local=new Places("build",args[2]+"a",0);
    var realm=new Places("build",args[2]+"b",0);
    var bind=typeof(Radar).GetMethod("SetWorld",flags);
    var trail=(Trail)Get(f,"trail");
    bind.Invoke(f,new object[]{local});
    var toggle=typeof(Radar).GetMethod("ToggleHomeNow",flags);
    toggle.Invoke(f,null);
    if(trail.home!=null)throw new Exception("Base marked with partial reading");
    ((Radar)f).Sample(new List<string[]>{new[]{"player","2","20","4"},new[]{"angles","90","0"},new[]{"sections","30","decoded","10","confirmed","5"},new[]{"loot_ready"}});
    toggle.Invoke(f,null);
    if(trail.home==null)throw new Exception("Base missing after full sample");
    typeof(Radar).GetMethod("ReadDeath",flags).Invoke(f,new object[]{new[]{"death","12","20","5","0"}});
    typeof(Radar).GetMethod("ReadDeath",flags).Invoke(f,new object[]{new[]{"death","12","20","5","0"}});
    bind.Invoke(f,new object[]{realm});
    if(trail.home!=null||((CompassPoint)Get(f,"compass")).point!=null)return 5;
    bind.Invoke(f,new object[]{local});
    ((Radar)f).Command("home");if(((Radar)f).View().Aim.Name!="Base")return 12;
    if(trail.home==null||trail.home[0]!=2||((CompassPoint)Get(f,"compass")).point[0]!=12)return 6;
    // A short gap keeps the profile; lost continuity suspends it until confirmed.
    typeof(Radar).GetMethod("ClearReading",flags).Invoke(f,null);
    if(trail.home==null||Get(f,"places")==null)return 7;
    ((Radar)f).Discontinuity();
    if(trail.home!=null||Get(f,"places")!=null||((Radar)f).SuspendedWorld==null)return 13;
    ((Radar)f).Sample(new List<string[]>{new[]{"player","2","20","4"},new[]{"angles","90","0"},new[]{"sections","30","decoded","10","confirmed","5"},new[]{"loot_ready"}});
    ((Radar)f).Resume();
    if(trail.home==null||((Radar)f).SuspendedWorld!=null||((CompassPoint)Get(f,"compass")).point[0]!=12)return 14;
    Console.WriteLine("Radar world switch and disconnect OK");
   }
   f.Close();
   return n==2&&clock.ElapsedMilliseconds>=260?0:4;
  }
 }
}
