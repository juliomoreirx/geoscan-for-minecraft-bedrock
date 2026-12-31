using System;
using System.Collections.Generic;
using System.Globalization;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("CoreTests")]

namespace GeoScan.Core {
class Trail {
 public static string Offset(int dx,int dz){
  if(dx==0&&dz==0)return "Na coluna do alvo";
  string x=dx==0?"":Math.Abs(dx)+(dx>0?" leste":" oeste");
  string z=dz==0?"":Math.Abs(dz)+(dz>0?" sul":" norte");
  return x+(dx!=0&&dz!=0?"   +   ":"")+z;
 }
 public int[] home;
 public string ReturnHint(int[] here,string key="Ctrl+Shift+B"){
  if(home==null)return key+" marca a base";
  if(here==null)return "Aguardando posição";
  int dx=home[0]-here[0],dy=home[1]-here[1],dz=home[2]-here[2];
  if(dx==0&&dz==0)return dy==0?"Você chegou à base":(dy>0?"Suba ":"Desça ")+Math.Abs(dy)+(Math.Abs(dy)==1?" bloco":" blocos");
  return Offset(dx,dz);
 }
 public static int[] Block(string[] p){
  int[] b=new int[3];
  for(int i=0;i<3;i++)b[i]=(int)Math.Floor(double.Parse(p[i+1],CultureInfo.InvariantCulture));
  return b;
 }
 public void ToggleHome(string[] p){
  if(home!=null)home=null;
  else if(p!=null)home=Block(p);
 }
 public readonly List<int[]> points=new List<int[]>();
 public void Record(string[] p){
  if(p==null)return;
  int[] b=Block(p);
  if(points.Count>0){
   var last=points[points.Count-1];
   double dx=b[0]-last[0],dz=b[2]-last[2];
   bool atBase=home!=null&&b[0]==home[0]&&b[1]==home[1]&&b[2]==home[2];
   if(dx==0&&dz==0&&b[1]==last[1])return;
   if(!atBase&&dx*dx+dz*dz<9 && Math.Abs(b[1]-last[1])<2)return;
  }
  points.Add(b);
  if(points.Count>5)points.RemoveAt(0);
 }
}

class Drops {
 public class Item {
  public string name; public int[] pos; public double range;
  public bool valuable {get{return name=="echo_shard"||name=="enchanted_golden_apple"||name=="appleenchanted"||name=="disc_fragment_5"||name=="silence_armor_trim_smithing_template"||name=="ward_armor_trim_smithing_template"||name=="diamond"||name=="redstone"||name=="redstone_dust"||name.StartsWith("diamond_");}}
  public string Label {get{
   switch(name){
    case "echo_shard":return "Fragmento de eco";case "disc_fragment_5":return "Fragmento do disco 5";case "enchanted_golden_apple":case "appleenchanted":return "Maçã encantada";case "silence_armor_trim_smithing_template":return "Molde Silence";case "ward_armor_trim_smithing_template":return "Molde Ward";case "diamond":return "Diamante";case "redstone":case "redstone_dust":return "Redstone";
    case "cobbled_deepslate":return "Ardósia";case "bone":return "Osso";case "bow":return "Arco";case "rotten_flesh":return "Carne podre";case "unknown":return "Desconhecido";
    default:return name.Replace('_',' ');
   }
  }}
 }
 public List<Item> best=new List<Item>();
 public int[] goal;
 public bool ready;
 bool baseline;
 HashSet<string> previous=new HashSet<string>();
 static double Distance(int[] a,int[] b){
  double x=a[0]-b[0],y=a[1]-b[1],z=a[2]-b[2];return Math.Sqrt(x*x+y*y+z*z);
 }
 public bool Update(List<string[]> rows,int[] here,int[] last){
  goal=null;best.Clear();ready=rows.Exists(v=>v[0]=="loot_ready");
  if(!ready||here==null)return false;
  var all=new List<Item>();var near=new HashSet<string>();
  foreach(var v in rows){
   if(v[0]!="drop"||v.Length!=5)continue;
   var pt=Trail.Block(new[]{"player",v[2],v[3],v[4]});
   var item=new Item{name=v[1],pos=pt,range=Distance(pt,here)};
   all.Add(item);
   if(item.range<=7&&item.name!="unknown")near.Add(item.name);
  }
  int fresh=0;foreach(var id in near)if(!previous.Contains(id))fresh++;
  bool burst=baseline&&last!=null&&Distance(last,here)<=5&&fresh>=4;
  baseline=true;previous=near;
  double score=-1e6;
  foreach(var center in all){
   var group=all.FindAll(it=>Distance(it.pos,center.pos)<=5);
   double rank=(center.valuable?100000:0)+group.Count*10-center.range*.15;
   if(rank>score){score=rank;goal=center.pos;best=group;}
  }
  best.Sort((a,b)=>a.valuable==b.valuable?a.range.CompareTo(b.range):a.valuable?-1:1);
  return burst;
 }
}

class Landmark {
 public string type;public int[] pos;public double range;
 public bool chest {get{return type=="chest"||type=="trapped_chest";}}
 public bool Near(Landmark s,double radius){
  double x=pos[0]-s.pos[0],y=pos[1]-s.pos[1],z=pos[2]-s.pos[2];
  return x*x+y*y+z*z<=radius*radius;
 }
 public static List<Landmark> Read(List<string[]> data){
  var sites=new List<Landmark>();
  foreach(var v in data)if(v.Length==6&&v[0]=="site")
   sites.Add(new Landmark{type=v[1],pos=new[]{int.Parse(v[2]),int.Parse(v[3]),int.Parse(v[4])},range=double.Parse(v[5],CultureInfo.InvariantCulture)});
  sites.Sort((a,b)=>a.range.CompareTo(b.range));return sites;
 }
}

class WardenAlert {
 public double dx,dy,dz,range,angle;
 public int x,y,z;
 public bool facing;
 int previous;
 public void Follow(WardenAlert prior){previous=prior==null?0:prior.Level;}
 public int Level {get{return Target.Warning(range,previous);}}
 public string Direction {
  get{
   if(dx*dx+dz*dz<.25)return "Na vertical";
   string[] names={"Frente","Frente dir.","Direita","Atrás dir.","Atrás","Atrás esq.","Esquerda","Frente esq."};
   string[] cardinal={"Norte","Nordeste","Leste","Sudeste","Sul","Sudoeste","Oeste","Noroeste"};
   int sector=((int)Math.Floor(angle*4/Math.PI+.5)%8+8)%8;
   return (facing?names:cardinal)[sector];
  }
 }
 static double Read(string s){return double.Parse(s,CultureInfo.InvariantCulture);}
 public static WardenAlert Find(List<string[]> rows){
  var p=rows.Find(v=>v[0]=="player");if(p==null)return null;
  var a=rows.Find(v=>v[0]=="angles");
  WardenAlert nearest=null;
  foreach(var v in rows){
   if(v.Length!=4||v[0]!="warden")continue;
   double dx=Read(v[1])-Read(p[1]),dy=Read(v[2])-Read(p[2]),dz=Read(v[3])-Read(p[3]);
   double d=new Target("warden",dx,dy,dz).Distance(0,0,0);
   if(nearest!=null&&nearest.range<=d)continue;
   var b=Trail.Block(v);
   nearest=new WardenAlert{dx=dx,dy=dy,dz=dz,x=b[0],y=b[1],z=b[2],range=d,facing=a!=null,
    angle=Target.Bearing(dx,dz,a==null?Math.PI:Read(a[1])*Math.PI/180)};
  }
  return nearest;
 }
 public static int Channel(double angle){
  var side=Math.Sin(angle);return side<-.35?1:side>.35?2:0;
 }
 public static int Interval(double meters){
  return 200+(int)Math.Round(1300*Math.Min(32,Math.Max(0,meters))/32);
 }
}
}
