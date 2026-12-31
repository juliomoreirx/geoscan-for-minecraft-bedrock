using System;
using GeoScan.Core;
class CoreTests {
 static void Check(bool ok){if(!ok)throw new Exception("Core assertion failed");}
 static void CheckFauna(){
  var start = new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
  const string empty = "0,10,0,90", far = empty+"|cow,9,10,0,1";
  var f = new FaunaState { FocusIndex = 0 };
  Action<string,int> sample = (line,ms) => f.Receive(line,ms,start.AddMilliseconds(ms));
  sample(far,0);
  sample(empty,599999);
  Check(f.Observe(599999).Past.Key=="cow/1");
  sample(empty,600000);
  Check(f.Observe(600000).Past==null);
  sample(empty+"|cow,8,10,0,2",601000);
  sample(empty,602999);
  Check(f.Observe(602999).Past.Key=="cow/2");
  sample(empty,603000);
  Check(f.Observe(603000).Past==null);
  sample(far,610000);
  f.Timeout(610001);
  Check(f.Observe(610001).Past==null);
  sample(empty,614000);
  Check(f.Observe(614000).Past!=null);
  sample(null,615000);
  sample("",618000);
  sample(empty,619000);
  Check(f.Observe(619000).Past==null);
  sample(far,620000);
  Check(f.Observe(620000).Aim.Key=="cow/1");
  sample(far+"|cow,1,10,0,2",621000);
  FaunaState.Spot closest;
  f.Nearest(out closest);
  Check(closest.Key=="cow/2" && f.Observe(621000).Aim.Key=="cow/1");
 }
 static void CheckSession(){
  var session=new RadarSession();
  var folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  var world=new Places(folder,"Offline",0);
  Action<Places> bind=w=>session.SetWorld(w,session.ResetRoute,()=>{});
  bind(world);
  session.route.Navigate(new Pin{Id=7,Name="Ponto",At=new[]{4,20,8}});
  session.gate.Lost(20);
  Check(!session.gate.Expired(4019)&&session.gate.Expired(4020));
  session.Suspend(bind);
  Check(session.SuspendedWorld=="OFFLINE"&&session.route.Goal==null&&session.places==null);
  try{session.Resume(false,bind);throw new Exception("resumed without live data");}
  catch(InvalidOperationException){}
  session.Resume(true,bind);
  Check(session.route.PinId==7&&session.places==world&&session.SuspendedWorld==null);
  session.Suspend(bind);
  bind(new Places(folder,"Other",0));
  Check(session.SuspendedWorld==null&&session.route.Goal==null);
  Console.WriteLine("PASS Core session without UI, timeout, guarded resume and switch");
 }
 static void Main(){
  RadarCharacterization.Run();
  CheckFauna();
  CheckSession();
  var mining=new MiningState();
  for(int mask=1;mask<=1023;mask++){
   mining.Select(mask);
   var restored=new MiningState();
   restored.ReadSelection(mining.WriteSelection().Split('\n'));
   Check(restored.Selected==mask);
   for(int kind=0;kind<10;kind++){
    if((mask&(1<<kind))==0)continue;
    restored.NextFilter();
    Check(restored.Filter==kind&&restored.Mask==(1<<kind));
   }
   restored.NextFilter();
   Check(restored.Filter==-1&&restored.Mask==mask);
  }
  Console.WriteLine("PASS 1023 mining filter round trips and focus cycles");
  double rad=Math.PI/180;
  var target=new Target("cow",-7,-51,-2);
  Check(target.Distance(-4,-55,-2)==5);
  foreach(double yaw in new[]{-1,0,1,359,360,361}){
   var a=Target.Bearing(0,1,yaw*rad);
   Check(Math.Abs(a/rad+Math.IEEERemainder(yaw,360))<1e-8);
  }
  Check(Target.Bearing(-1,0,0)>0&&Target.Bearing(1,0,0)<0);
  Check(Target.Warning(18,3)==3&&Target.Warning(19,3)==2&&Target.Warning(34,2)==2&&Target.Warning(35,2)==1);
  var q=new AlertQueue();string order="";
  q.Add("expired",5,1,()=>order+="x");q.Add("base",1,9,()=>order+="b");
  q.Add("warden",2,9,()=>order+="w");q.Add("warden",3,9,()=>order+="W");
  q.Dispatch(2);q.Dispatch(3);Check(order=="Wb"&&!q.Dispatch(4));
  string[] ids={"iron","gold"};
  var imported=FilterConfig.Read(new[]{"gold","unknown"},ids);
  Check(imported.Length==1&&FilterConfig.Read(FilterConfig.Write(imported).Split('\n'),ids)[0]=="gold");
  Console.WriteLine("Core OK, runtime "+Environment.Version);
 }
}
