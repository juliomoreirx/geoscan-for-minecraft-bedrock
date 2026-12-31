using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GeoScan.Core {
 internal interface IFocusTarget { string Key {get;} }

 // Only the identity survives a missing observation. Never reuse its coordinates.
 internal sealed class FocusLock {
  string filter,held;
  long missing=-1;
  internal void Reset(){held=null;missing=-1;}
  internal bool Waiting {get{return missing>=0;}}
  internal T Pick<T>(string current,List<T> options,long now) where T:class,IFocusTarget {
   if(filter!=current){Reset();filter=current;}
   if(held!=null){
    var live=options.Find(s=>s.Key==held);
    if(live!=null){missing=-1;return live;}
    if(missing<0)missing=now;
    if(now-missing<1800)return null;
    Reset();
   }
   var nearest=options.FirstOrDefault();
   if(nearest!=null)held=nearest.Key;
   return nearest;
  }
  internal static long Now {get{return (long)(System.Diagnostics.Stopwatch.GetTimestamp()*1000.0/System.Diagnostics.Stopwatch.Frequency);}}
 }

 internal sealed class MiningHit : IFocusTarget {
  public string Key {get;set;}
  internal int Kind;
  internal string Count;
  internal double X,Y,Z,Distance,Rank;
 }

 internal sealed class MiningState {
  static readonly string[] keys={"diamond","emerald","iron","coal","copper","gold","lapis","redstone","ancient","quartz"};
  internal static int KindCount {get{return keys.Length;}}
  internal static int Kind(string id){return Array.FindIndex(keys,key=>id.Contains(key));}
  internal readonly FocusLock Focus=new FocusLock();
  readonly HashSet<string> mined=new HashSet<string>();
  internal int Hidden {get{return mined.Count;}}
  internal bool Veins;
  internal int Priority;
  internal int Selected {get;private set;}
  internal int Filter {get;private set;}
  internal int Mask {get{return Filter<0?Selected:1<<Filter;}}
  internal MiningState(){Selected=(1<<keys.Length)-1;Filter=-1;}
  internal bool Enabled(int i){return (Selected&(1<<i))!=0;}
  internal void ClearFilter(){Filter=-1;}
  internal void Select(int mask){
   if(mask<=0||mask>=(1<<keys.Length))throw new ArgumentOutOfRangeException("mask");
   Selected=mask;ClearFilter();
  }
  internal void NextFilter(){
   do{Filter=(Filter+2)%(keys.Length+1)-1;}while(Filter>=0&&!Enabled(Filter));
  }
  internal void ReadSelection(IEnumerable<string> lines){
   int mask=0;
   foreach(string key in FilterConfig.Read(lines,keys))mask|=1<<Array.IndexOf(keys,key);
   if(mask!=0)Selected=mask;
  }
  internal string WriteSelection(){
   return FilterConfig.Write(keys.Where((key,i)=>Enabled(i)));
  }
  static double N(string n){return double.Parse(n,CultureInfo.InvariantCulture);}
  internal static List<string[]> Nearest(List<string[]> sample,int mask=1023){
   var nearest=new Dictionary<int,string[]>();
   foreach(var r in sample){
    if(r.Length<5||!r[0].StartsWith("minecraft:"))continue;
    int k=Kind(r[0]);
    if(k<0||(mask&(1<<k))==0)continue;
    if(!nearest.ContainsKey(k)||N(r[4])<N(nearest[k][4]))nearest[k]=r;
   }
   var result=new List<string[]>(nearest.Values);
   result.Sort((a,b)=>N(a[4]).CompareTo(N(b[4])));
   return result;
  }

  internal void ResetVeins(){mined.Clear();Focus.Reset();}
  internal void MarkVein(string expected,string current){
   if(current!=null&&current==expected&&mined.Count<4096){mined.Add(expected);Focus.Reset();}
  }
  internal List<MiningHit> Observe(List<string[]> rows,double x,double y,double z,long now,out MiningHit aim){
   int mask=Mask;
   var choices=new List<MiningHit>();
   foreach(var r in rows){
    int kind,j;
    string key;
    if(Veins){
     if(r[0]!="vein")continue;
     key=String.Join(",",r.Skip(1).Take(4));
     if(mined.Contains(key))continue;
     kind=int.Parse(r[1]);j=5;
    }else{
     if(r[0]!="focus"&&!r[0].StartsWith("minecraft:"))continue;
     j=r[0]=="focus"?2:1;
     kind=j==2?int.Parse(r[1]):Kind(r[0]);
     if(kind<0)continue;
     key=kind+"/"+r[j]+"/"+r[j+1]+"/"+r[j+2];
    }
    if((mask&(1<<kind))==0)continue;
    var hit=new MiningHit{Kind=kind,Key=key,X=N(r[j])+.5,Y=N(r[j+1]),Z=N(r[j+2])+.5};
    hit.Distance=new Target(key,hit.X,hit.Y,hit.Z).Distance(x,y,z);
    if(Veins){
     if(hit.Distance>40)continue;
     hit.Count=r[8];
     hit.Rank=(kind==Priority?1000000:0)+Math.Min(40,N(hit.Count))*2-hit.Distance-2*Math.Abs(hit.Y-y);
    }else if(hit.Distance>40.01)continue;
    choices.Add(hit);
   }
   var ordered=(Veins?choices.OrderByDescending(h=>h.Rank):choices.OrderBy(h=>h.Distance)).ToList();
   var id=Veins?"vein/"+mask+"/"+Priority:"ore/"+mask;
   var chosen=Focus.Pick(id,ordered,now);
   aim=chosen;
   var display=ordered.OrderByDescending(h=>h==chosen);
   return Veins?display.ToList():display.GroupBy(h=>h.Kind).Select(g=>g.First()).ToList();
  }
 }
}
