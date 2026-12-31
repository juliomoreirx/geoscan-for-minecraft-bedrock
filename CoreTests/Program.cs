using System;
using GeoScan.Core;
class CoreTests {
 static void Check(bool ok){if(!ok)throw new Exception("Core assertion failed");}
 static void Main(){
  RadarCharacterization.Run();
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
