using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

class Recovery {
 readonly string file;
 public int[] target,last;
 public string stamp;
 public bool manual,active,failed;

 DateTime previous;

 public Recovery(string file){
  this.file=file;
  try{
   if(!File.Exists(file))return;
   var a=File.ReadAllText(file).Split('|');
   int x,y,z;
   if(a.Length!=5||!int.TryParse(a[0],out x)||!int.TryParse(a[1],out y)||!int.TryParse(a[2],out z)||Math.Abs((long)x)>30000000||Math.Abs((long)z)>30000000||y< -100||y>500)return;
   DateTime date;
   if((a[4]!="M"&&a[4]!="P")||
      (!DateTime.TryParseExact("2000 "+a[3],"yyyy dd/MM HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out date)&&
       !DateTime.TryParseExact("2000 "+a[3],"yyyy dd/MM HH:mm",CultureInfo.CurrentCulture,DateTimeStyles.None,out date))){
    failed=true;return;
   }
   target=new[]{x,y,z};stamp=a[3];manual=a[4]=="M";
  }catch(IOException){failed=true;}catch(UnauthorizedAccessException){failed=true;}
 }
 public void Save(int[] point,DateTime time,bool marked){
  if(point==null)return;
  target=(int[])point.Clone();stamp=time.ToLocalTime().ToString("dd/MM HH:mm",CultureInfo.InvariantCulture);manual=marked;
  active=true;failed=false;
  try{
   Places.Write(file,String.Join("|",target)+"|"+stamp+"|"+(manual?"M":"P"));
  }catch(IOException){failed=true;}catch(UnauthorizedAccessException){failed=true;}
 }
 public bool Observe(int[] here,DateTime now,bool burst=false){
  bool save=burst&&last!=null&&(now-previous).TotalSeconds<2;
  if(save)Save(here,now,false);
  last=here;previous=now;return save;
 }
}

class CompassPoint {
 readonly string file;
 string pending,confirmed;
 public int[] point;
 public int dimension;
 public bool fresh,failed;
 public string World {get{return dimension==0?"Mundo superior":dimension==1?"Nether":"End";}}
 public CompassPoint(string path){
  file=path;
  try{if(File.Exists(file))Parse(File.ReadAllText(file));}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 bool Parse(string line){
  var a=line.Split(',');int x,y,z,d;
  if(a.Length!=5||a[0]!="death"||!int.TryParse(a[1],out x)||!int.TryParse(a[2],out y)||!int.TryParse(a[3],out z)||!int.TryParse(a[4],out d)||d<0||d>2||Math.Abs((long)x)>30000000||Math.Abs((long)z)>30000000||Math.Abs((long)y)>2048)return false;
  point=new[]{x,y,z};dimension=d;return true;
 }
 public bool Update(string[] row){
  var line=row==null?null:String.Join(",",row);
  fresh=false;
  if(line==null||pending!=line){pending=line;return false;}
  if(line=="death,none"){point=null;confirmed=line;return false;}
  if(!Parse(line))return false;
  fresh=true;
  if(line==confirmed)return false;
  bool changed=confirmed!=null;confirmed=line;failed=false;
  try{
   Places.Write(file,line);
  }catch(IOException){failed=true;}catch(UnauthorizedAccessException){failed=true;}
  return changed;
 }
}

sealed class DeathEntry {
 internal long Stamp;
 internal string Kind;
 internal int[] At;
 internal string Label {get{return Kind=="recovered"?"Ponto recuperado":Kind=="legacy"?"Registro antigo":Kind=="observed"?"Bússola observada":"Morte detectada";}}
 internal string When {get{return DateTimeOffset.FromUnixTimeMilliseconds(Stamp).LocalDateTime.ToString("dd/MM/yyyy HH:mm:ss");}}
 internal string XYZ {get{return "X "+At[0]+"   Y "+At[1]+"   Z "+At[2];}}
 internal string Encode(){return Stamp+"|"+Kind+"|"+String.Join("|",At);}
 internal static DeathEntry Parse(string line){
  var f=line.Split('|');long t;var p=new int[3];
  if(f.Length!=5||!long.TryParse(f[0],out t)||t<946684800000L||t>253402214400000L||
    !new[]{"observed","recovered","legacy","event","hidden"}.Contains(f[1]))throw new InvalidDataException("Registro de morte inválido.");
  for(int k=0;k<3;k++)if(!int.TryParse(f[k+2],out p[k])||Math.Abs((long)p[k])>30000000)
   throw new InvalidDataException("Coordenadas inválidas.");
  if(p[1]<-64||p[1]>319)throw new InvalidDataException("Altura fora da Superfície.");
  return new DeathEntry{At=p,Stamp=t,Kind=f[1]};
 }
}
sealed class DeathLog {
 readonly string file;
 internal DeathLog(string folder){file=Path.Combine(folder,"mortes-v1.txt");}
 internal List<DeathEntry> Load(){return All().Where(r=>r.Kind!="hidden").ToList();}
 internal DeathEntry Latest {get{return All().FirstOrDefault();}}
 internal bool Empty {get{return All().Count==0;}}
 internal void Remove(DeathEntry item){
  var all=All();int i=all.FindIndex(r=>r.Encode()==item.Encode());
  if(i<0)throw new IOException("A lista mudou. Abra Mortes novamente.");
  if(i==0)all[i].Kind="hidden";else all.RemoveAt(i);
  Places.Write(file,String.Join(Environment.NewLine,all.Select(r=>r.Encode())));
 }
 List<DeathEntry> All(){
  if(!File.Exists(file))return new List<DeathEntry>();
  if(new FileInfo(file).Length>524288)throw new IOException("Histórico cheio. Os registros foram preservados.");
  return File.ReadAllLines(file).Where(s=>s.Length>0).Select(DeathEntry.Parse).OrderByDescending(e=>e.Stamp).ToList();
 }
 internal void Add(int[] at,long stamp,string kind){
  var rows=All();
  var entry=DeathEntry.Parse(stamp+"|"+kind+"|"+String.Join("|",at));
  if(rows.Any(r=>r.Stamp==stamp&&r.At.SequenceEqual(at)))return;
  if(kind!="event"&&rows.Count>0&&rows[0].At.SequenceEqual(at))return;
  rows.RemoveAll(r=>r.Kind=="hidden");
  if(rows.Count>=4096)throw new IOException("Histórico cheio. Os 4096 pontos foram preservados.");
  rows.Insert(0,entry);
  Places.Write(file,String.Join(Environment.NewLine,rows.Select(r=>r.Encode())));
 }
}
