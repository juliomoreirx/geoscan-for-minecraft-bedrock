using System;
using System.Collections.Generic;
using System.Linq;

namespace GeoScan.Core {
 public struct Target {
  public readonly string Kind;
  public readonly double X,Y,Z;
  public Target(string kind,double x,double y,double z){Kind=kind;X=x;Y=y;Z=z;}
  public double Distance(double x,double y,double z){
   double dx=X-x,dy=Y-y,dz=Z-z;
   return Math.Sqrt(dx*dx+dy*dy+dz*dz);
  }
  // Bedrock yaw starts at +Z. Positive angles turn to the right.
  public static double Bearing(double dx,double dz,double yawRadians){
   if(dx==0&&dz==0)return 0;
   return Math.IEEERemainder(Math.Atan2(-dx,dz)-yawRadians,2*Math.PI);
  }
  public static int Warning(double range,int previous){
   if(range<=16||(previous==3&&range<19))return 3;
   return range<=32||(previous>=2&&range<35)?2:1;
  }
 }
 public sealed class AlertQueue {
  sealed class Notice {public int priority;public long expires;public Action show;}
  readonly Dictionary<string,Notice> pending=new Dictionary<string,Notice>();
  public void Add(string key,int priority,long expires,Action show){
   pending[key]=new Notice{priority=priority,expires=expires,show=show};
  }
  public void Cancel(string key){pending.Remove(key);}
  public bool Dispatch(long now){
   foreach(var key in pending.Where(p=>p.Value.expires<=now).Select(p=>p.Key).ToArray())pending.Remove(key);
   if(pending.Count==0)return false;
   var first=pending.OrderByDescending(p=>p.Value.priority).First();
   pending.Remove(first.Key);first.Value.show();return true;
  }
 }
 public static class FilterConfig {
  public const string Header="GeoScan.Filters/1";
  public static string[] Read(IEnumerable<string> lines,string[] allowed){
   var data=lines.ToArray();
   if(data.Length>0&&data[0].StartsWith("GeoScan.Filters/")&&data[0]!=Header)
    throw new System.IO.InvalidDataException("Versão desconhecida do filtro.");
   return allowed.Intersect(data).ToArray();
  }
  public static string Write(IEnumerable<string> ids){
   return String.Join("\n",new[]{Header}.Concat(ids.Distinct()));
  }
 }
}
