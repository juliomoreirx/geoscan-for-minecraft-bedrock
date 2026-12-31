using GeoScan.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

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
}

class WardenPulse : IDisposable {
 readonly string path;
 readonly MemoryStream[] waves=new MemoryStream[3];
 readonly System.Media.SoundPlayer[] tones=new System.Media.SoundPlayer[3];
 int channel;
 public bool Stereo=false;
 public static int Channel(double angle){
  var side=Math.Sin(angle);return side<-.35?1:side>.35?2:0;
 }
 internal static MemoryStream Tone(int pan){
  var wave=new MemoryStream();
  const int rate=22050,count=1984;
  var w=new BinaryWriter(wave);
  w.Write(0x46464952);w.Write(36+count*4);w.Write(0x45564157);
  w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)2);
  w.Write(rate);w.Write(rate*4);w.Write((short)4);w.Write((short)16);
  w.Write(0x61746164);w.Write(count*4);
  for(int i=0;i<count;i++){
   double t=i/(double)rate,env=Math.Min(1,Math.Min(i/140.0,(count-1-i)/500.0));
   short sample=(short)(6500*env*Math.Sin(2*Math.PI*880*t));
   w.Write((short)(pan==2?sample/4:sample));w.Write((short)(pan==1?sample/4:sample));
  }
  w.Flush();wave.Position=0;return wave;
 }
 readonly Action play,lost;
 MemoryStream lostWave;
 System.Media.SoundPlayer lostTone;
 public bool Enabled=true,Failed;
 long previous=-1;
 public WardenPulse(string file,Action preview=null){
  path=file;
  try{
   if(File.Exists(path)){
    var value=File.ReadAllText(path).Trim();
    Enabled=value=="1";Failed=!Enabled&&value!="0";
   }
  }catch(IOException){Failed=true;Enabled=false;}catch(UnauthorizedAccessException){Failed=true;Enabled=false;}
  if(preview!=null){play=preview;lost=preview;return;}
  for(int i=0;i<3;i++){waves[i]=Tone(i);tones[i]=new System.Media.SoundPlayer(waves[i]);}
  play=()=>tones[channel].Play();
  lostWave=LostWave();lostTone=new System.Media.SoundPlayer(lostWave);
  lost=()=>lostTone.Play();
 }
 internal static MemoryStream LostWave(){
  var wave=new MemoryStream();
  const int rate=22050,count=13230;
  var w=new BinaryWriter(wave);
  w.Write(0x46464952);w.Write(36+count*2);w.Write(0x45564157);
  w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);
  w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
  w.Write(0x61746164);w.Write(count*2);
  for(int i=0;i<count;i++){
   int half=count/2,at=i%half;
   double env=Math.Min(1,Math.Min(at/200.0,(half-1-at)/900.0));
   w.Write((short)(8000*env*Math.Sin(2*Math.PI*(i<half?440:294)*i/rate)));
  }
  w.Flush();wave.Position=0;return wave;
 }
 public void Lost(){
  if(!Enabled)return;
  try{lost();}catch(InvalidOperationException){Failed=true;Enabled=false;}
 }
 public static int Interval(double meters){
  return 200+(int)Math.Round(1300*Math.Min(32,Math.Max(0,meters))/32);
 }
 public void Toggle(){
  Enabled=!Enabled;previous=-1;Failed=false;
  if(!Enabled&&tones[channel]!=null)tones[channel].Stop();
  try{Places.Write(path,Enabled?"1":"0");}
  catch(IOException){Failed=true;}catch(UnauthorizedAccessException){Failed=true;}
 }
 public void Tick(long now,double distance,bool fresh,double angle=0){
  if(!Enabled||!fresh||!(distance<=32))return;
  if(previous>=0&&now-previous<Interval(distance))return;
  previous=now;channel=Stereo?Channel(angle):0;
  try{play();}catch(InvalidOperationException){Failed=true;Enabled=false;}
 }
 public void Dispose(){for(int i=0;i<3;i++){if(tones[i]!=null)tones[i].Dispose();if(waves[i]!=null)waves[i].Dispose();}if(lostTone!=null)lostTone.Dispose();if(lostWave!=null)lostWave.Dispose();}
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

partial class Radar:Form {
 readonly Health health=new Health();
 internal Action AlertChanged=null;
 readonly LossGate gate=new LossGate();
 readonly LossWatch watch=new LossWatch();
 long threatSeen=-60000;
 // Drops live readings only. The world profile survives short gaps.
 void ClearReading(){
  if(data.Count>0||places!=null)gate.Lost(soundClock.ElapsedMilliseconds);
  data.Clear();threat=null;warningLevel=0;IndexSites();chosen=null;recovery.last=null;compass.Update(null);drops=new Drops();Invalidate();
  if(AlertChanged!=null)AlertChanged();
 }

 bool showSites;
 List<Landmark> sites=new List<Landmark>(),targets=new List<Landmark>();
 Landmark chosen,core,shrieker,sensor;
 int chestCount;
 void ToggleSites(){showSites=!showSites;Invalidate();}
 void NextSite(){
  showSites=true;
  if(targets.Count>0)chosen=targets[(targets.IndexOf(chosen)+1)%targets.Count];
  Invalidate();
 }
 void IndexSites(){
  sites=Landmark.Read(data);
  core=sites.Find(q=>q.type=="reinforced_deepslate");
  shrieker=sites.Find(q=>q.type=="sculk_shrieker");
  sensor=sites.Find(q=>q.type=="sculk_sensor");
  targets=sites.FindAll(q=>q.chest);chestCount=targets.Count;
  if(core!=null)targets.Insert(0,core);
  var old=chosen;
  chosen=old==null?null:targets.Find(q=>q.type==old.type&&q.Near(old,0));
  if(chosen==null&&targets.Count>0)chosen=targets[0];
 }
 void PaintSites(Graphics g,string[] p,double heading,Color mint,Color muted){
  var amber=Color.FromArgb(255,194,93);
  LabelAt(g,"BAÚS   "+chestCount+"    /    160 m",158,45,12,mint,true);
  LabelAt(g,core==null?"Cidade sem confirmação":"Ardósia reforçada detectada",158,65,12,core==null?muted:mint);
  if(p==null||chosen==null)LabelAt(g,p==null?"Aguardando posição":"Sem alvo nos dados lidos",158,100,13,Color.White);
  else{
   var b=chosen.pos;
   bool spawner=sites.Exists(q=>q.type=="mob_spawner"&&q.Near(chosen,6));
   string tag=chosen.type=="trapped_chest"?"Baú armadilha":chosen.chest?"Baú":"Ardósia reforçada";
   LabelAt(g,tag+"   "+(targets.IndexOf(chosen)+1)+"/"+targets.Count+"    "+chosen.range.ToString("0.0")+" m",158,88,13,Color.White,true);
   LabelAt(g,"X "+b[0]+"    Y "+b[1]+"    Z "+b[2],158,109,14,mint,true);
   LabelAt(g,spawner?"Gerador a até 6 m":chosen.chest?"Conteúdo desconhecido":"Possível Cidade Ancestral",158,133,12,amber);
   var here=Trail.Block(p);
   LabelAt(g,Trail.Offset(b[0]-here[0],b[2]-here[2]),158,155,12,Color.White);
   foreach(var s in targets){
    if(s==chosen||s.range>40)continue;
    double dx=s.pos[0]+.5-N(p[1]),dz=s.pos[2]+.5-N(p[3]),t=Target.Bearing(dx,dz,heading);
    double r=14+47*Math.Sqrt(Math.Sqrt(dx*dx+dz*dz)/40);
    g.FillEllipse(Brushes.Gold,78+(float)(Math.Sin(t)*r),112-(float)(Math.Cos(t)*r),6,6);
   }
  }
  if(shrieker!=null)LabelAt(g,"Gritador   "+shrieker.range.ToString("0.0")+" m   ·   Y "+shrieker.pos[1],158,184,12,amber,true);
  if(sensor!=null)LabelAt(g,"Sensor     "+sensor.range.ToString("0.0")+" m   ·   Y "+sensor.pos[1],158,204,12,muted);
  LabelAt(g,shortcuts.Hint('N')+"  Próximo",14,195,11,mint,true);
  LabelAt(g,shortcuts.Hint('C')+"  Voltar",14,214,11,muted);
 }

 readonly WardenPulse pulse=new WardenPulse(Path.Combine(prefsDir,"warden-som.txt"));
 readonly Timer soundTimer=new Timer{Interval=40};
 readonly Stopwatch soundClock=Stopwatch.StartNew();
 bool soundKey;
 void ToggleSound(){pulse.Toggle();if(AlertChanged!=null)AlertChanged();Invalidate();}

 WardenAlert threat;
 int warningLevel;
 readonly Stopwatch lastWarning=new Stopwatch();
 readonly AlertQueue alerts=new AlertQueue();
 long nextNotice;
 void Notify(string key,int priority,string title,string message,ToolTipIcon icon){
  alerts.Add(key,priority,soundClock.ElapsedMilliseconds+12000,
   ()=>tray.ShowBalloonTip(4000,title,message,icon));
  if(priority>=2){alerts.Dispatch(soundClock.ElapsedMilliseconds);nextNotice=soundClock.ElapsedMilliseconds+4500;}
 }
 void SignalLost(){
  pulse.Lost();
  if(tray!=null)Notify("sinal",3,"Warden sem monitoramento",
   soundClock.ElapsedMilliseconds-threatSeen<30000?"O sinal caiu com um Warden detectado há pouco. Ele pode continuar por perto.":"O silêncio agora não indica segurança.",ToolTipIcon.Warning);
  if(AlertChanged!=null)AlertChanged();
 }
 void UpdateWarden(){
  var prior=threat;
  threat=health.Monitored?WardenAlert.Find(data):null;
  if(threat!=null)threatSeen=soundClock.ElapsedMilliseconds;
  if(threat!=null)threat.Follow(prior);
  if(threat==null){
   if(data.Exists(v=>v[0]=="loot_ready")&&lastWarning.ElapsedMilliseconds>10000)warningLevel=0;
   return;
  }
  if(!pulse.Enabled||threat.Level<2||threat.Level<=warningLevel||tray==null)return;
  if(lastWarning.IsRunning&&lastWarning.ElapsedMilliseconds<10000&&threat.Level<3)return;
  warningLevel=threat.Level;lastWarning.Restart();
  Notify("warden",threat.Level,"Warden a "+threat.range.ToString("0.0")+" m",threat.Direction+"   •   Y "+threat.y,ToolTipIcon.Warning);
 }
 void PaintWarden(Graphics g,bool player,bool indexed){
  var w=player?threat:null;
  Color ink=w==null?Color.FromArgb(139,170,180):w.Level==3?Color.FromArgb(255,107,107):w.Level==2?Color.FromArgb(255,192,87):Color.FromArgb(139,213,252);
  using(var bg=new SolidBrush(Color.FromArgb(24,ink)))g.FillRectangle(bg,10,270,402,43);
  using(var brush=new SolidBrush(ink)){
   g.FillEllipse(brush,18,281,7,7);
   LabelAt(g,"WARDEN",30,276,12,ink,true);
   LabelAt(g,(soundKey?shortcuts.Hint('S',false)+" · ":"")+(pulse.Failed?"ERRO":pulse.Enabled?"SOM ON":"MUDO"),315,293,11,pulse.Enabled?ink:Color.Silver,true);
   if(!health.Monitored){
    LabelAt(g,"NÃO MONITORADO",103,276,12,Color.Orange,true);
    LabelAt(g,(Session.Replay?"Replay":health.State)+" · "+health.Detail,18,293,11,Color.White);return;
   }
   if(w==null){
    LabelAt(g,!player?"Sem sinal do jogador":!indexed?"Localizando entidades…":"Ao vivo · sem detecção",103,276,12,ink);
    LabelAt(g,"Somente entidades carregadas pelo jogo",18,293,11,ink);return;
   }
   LabelAt(g,w.range.ToString("0.0")+" m",101,274,15,ink,true);
   LabelAt(g,w.Direction,193,276,13,Color.White,true);
   LabelAt(g,w.Level==3?"PERIGO":w.Level==2?"ATENÇÃO":"DETECTADO",315,276,12,ink,true);
   LabelAt(g,"X "+w.x+"    Y "+w.y+"    Z "+w.z,17,293,12,Color.White);
   LabelAt(g,Math.Abs(w.dy)<.5?"Mesma altura":Math.Abs(w.dy).ToString("0.0")+" m "+(w.dy>0?"acima":"abaixo"),193,293,12,ink);
   if(w.dx*w.dx+w.dz*w.dz>=.25){
    double r=14+47*Math.Sqrt(Math.Min(1,Math.Sqrt(w.dx*w.dx+w.dz*w.dz)/40));
    float u=81+(float)(r*Math.Sin(w.angle)),v=115-(float)(r*Math.Cos(w.angle));
    g.FillEllipse(Brushes.Black,u-8,v-8,16,16);
    using(var pen=new Pen(ink,2))g.DrawEllipse(pen,u-8,v-8,16,16);
    LabelAt(g,"W",u-7,v-8,11,ink,true);
   }
  }
 }

 CompassPoint compass=new CompassPoint(null);
 bool manualView;
 bool UsingCompass {get{return !manualView&&compass.point!=null;}}
 Recovery recovery=new Recovery(null);
 bool showDrops;
 Drops drops=new Drops();
 void ToggleDrops(){if(Discreet)return;showSites=false;showDrops=!showDrops;Invalidate();}
 void ToggleRecovery(){ClearDestination();showSites=false;showDrops=false;recovery.active=(manualView&&compass.point!=null)||!recovery.active;manualView=recovery.active&&compass.point==null&&recovery.target!=null;Invalidate();}
 void MarkRecovery(){ClearDestination();showSites=false;showDrops=false;manualView=true;recovery.Save(recovery.last,DateTime.UtcNow,true);Invalidate();}

 readonly Trail trail=new Trail();
 bool showTrail;
 bool returnHome=false;
 internal bool Returning {get{return returnHome&&trail.home!=null&&!showSites&&!showDrops&&!recovery.active;}}
 Form selector;
 internal int selected=(1<<10)-1;
 static string prefsDir {get{
#if PREVIEW
  return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings");
#else
  return Path.Combine(Session.DataRoot,Session.Replay?"GeoScanReplay":"GeoScan");
#endif
 }}
 static string prefs {get{return Path.Combine(prefsDir,"minerios.txt");}}
 static string posPrefs {get{return Path.Combine(prefsDir,"posicao.txt");}}
 static string modePrefs {get{return Path.Combine(prefsDir,"modo.txt");}}
 static string topPrefs {get{return Path.Combine(prefsDir,"topo.txt");}}
 bool EnabledOre(int i){return (selected & (1<<i))!=0;}
 void LoadSelection(){
  try{
   var path=File.Exists(prefs+".v1")?prefs+".v1":prefs;
   if(!File.Exists(path))return;
   int mask=0;
   foreach(string key in FilterConfig.Read(File.ReadAllLines(path),keys)){
    int i=Array.IndexOf(keys,key);
    if(i>=0)mask|=1<<i;
   }
   if(mask!=0)selected=mask;
  }catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 internal void SelectOres(int mask){
  if(mask<=0||mask>=(1<<keys.Length))throw new ArgumentOutOfRangeException("mask");
  selected=mask;filter=-1;showTrail=returnHome=false;Invalidate();
 }
 void SaveSelection(){
  var list=new List<string>();
  for(int i=0;i<keys.Length;i++)if(EnabledOre(i))list.Add(keys[i]);
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(prefs));
   Places.Write(prefs+".v1",FilterConfig.Write(list));
  }catch(Exception ex){
   MessageBox.Show("Filtro aplicado só nesta sessão. "+ex.Message);
  }
 }
 static Color DotColor(int k){return ColorTranslator.FromHtml("#"+colors[k]);}
 static Color Ink(int k){return k==3?Color.FromArgb(218,225,231):k==4?Color.FromArgb(227,168,118):DotColor(k);}
 static void Dot(Graphics g,int k,float x,float y,float d){
  using(var brush=new SolidBrush(DotColor(k)))g.FillEllipse(brush,x,y,d,d);
  if(k==3)using(var pen=new Pen(Color.FromArgb(211,222,228),1.25f))g.DrawEllipse(pen,x,y,d,d);
 }
 internal Action UiFilters=null,UiCommands=null;
 internal bool Discreet;
 internal static List<string[]> SafeRows(List<string[]> rows){
  return rows.FindAll(r=>r.Length>0&&!r[0].StartsWith("minecraft:",StringComparison.Ordinal)&&r[0]!="drop"&&r[0]!="vein"&&r[0]!="focus");
 }
 internal void Privacy(bool enabled){
  Discreet=enabled;
  if(enabled){
   data=SafeRows(data);drops=new Drops();showDrops=false;filter=-1;
  }
  UpdateMicro();Invalidate();
 }
 void OpenSelector(){
  if(Discreet)return;
  if(UiFilters!=null){UiFilters();return;}
  if(selector!=null){selector.Activate();return;}
  var area=Screen.FromControl(this).WorkingArea;
  int sx=Math.Max(area.Left,Math.Min(area.Right-416,Location.X+(Width-416)/2));
  int sy=Math.Max(area.Top,Math.Min(area.Bottom-390,Location.Y+(Height-390)/2));
  var f=selector=new Form{Text="GeoScan | Minérios",ClientSize=new Size(406,354),TopMost=true,
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
   StartPosition=detached?FormStartPosition.Manual:FormStartPosition.CenterScreen,
   BackColor=BackColor,ForeColor=Color.White};
  if(detached)f.Location=new Point(sx,sy);
  f.Font=new Font("Segoe UI",10);
  var mint=Color.FromArgb(103,239,201);
  f.Controls.Add(new Label{Text="Minérios no radar",Left=20,Top=14,Width=360,Height=32,Font=new Font("Segoe UI",15,FontStyle.Bold),ForeColor=mint});
  var status=new Label{Left=21,Top=46,Width=370,Height=26};
  f.Controls.Add(status);
  var checks=new CheckBox[keys.Length];
  Func<string,int,int,Button> button=(text,left,width)=>{
   var b=new Button{Text=text,Left=left,Top=299,Height=36,Width=width,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(28,48,56),ForeColor=Color.White};
   b.FlatAppearance.BorderSize=0;f.Controls.Add(b);return b;
  };
  var all=button("Todos",20,82);var clear=button("Limpar",110,82);
  var apply=button("Aplicar",264,122);apply.BackColor=mint;apply.ForeColor=BackColor;
  Action update=()=>{
   int n=Array.FindAll(checks,c=>c!=null&&c.Checked).Length;
   apply.Enabled=n>0;
   status.Text=n==0?"Escolha pelo menos um minério.":n+" de "+checks.Length+" selecionados. A seleção fica salva.";
  };
  for(int i=0;i<keys.Length;i++){
   int k=i,x=20+(i%2)*188,y=78+(i/2)*42;
   var c=checks[i]=new CheckBox{Left=x,Top=y,Width=178,Height=35,Text=labels[i],Checked=EnabledOre(i),
    BackColor=Color.FromArgb(19,36,43),ForeColor=Ink(i),Padding=new Padding(8,0,0,0),TextAlign=ContentAlignment.MiddleLeft};
   c.Paint+=(o,e)=>{e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Dot(e.Graphics,k,154,12,10);};
   c.CheckedChanged+=(o,e)=>update();f.Controls.Add(c);
  }
  all.Click+=(o,e)=>Array.ForEach(checks,c=>c.Checked=true);
  clear.Click+=(o,e)=>Array.ForEach(checks,c=>c.Checked=false);
  apply.Click+=(o,e)=>{
   int mask=0;for(int i=0;i<checks.Length;i++)if(checks[i].Checked)mask|=1<<i;
   if(mask==0)return;
   SelectOres(mask);SaveSelection();f.Close();
  };
  f.AcceptButton=apply;f.KeyPreview=true;f.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Escape)f.Close();};
  f.FormClosed+=(o,e)=>{selector=null;};
  update();f.Show();f.Activate();
 }
 int filter=-1;
 internal static List<string[]> Nearest(List<string[]> sample,int mask=1023){
  var nearest=new Dictionary<int,string[]>();
  foreach(var r in sample){
   if(r.Length<5||!r[0].StartsWith("minecraft:"))continue;
   int k=Array.FindIndex(keys,key=>r[0].Contains(key));
   if(k<0||(mask&(1<<k))==0)continue;
   if(!nearest.ContainsKey(k)||N(r[4])<N(nearest[k][4]))nearest[k]=r;
  }
  var result=new List<string[]>(nearest.Values);
  result.Sort((a,b)=>N(a[4]).CompareTo(N(b[4])));
  return result;
 }
 internal void NextFilter(){
  if(Discreet)return;
  do{filter=(filter+2)%(keys.Length+1)-1;}while(filter>=0&&!EnabledOre(filter));
  showTrail=returnHome=false;Invalidate();
 }
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Box b);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box b);
 [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 struct Box {public int l,t,r,b;}
 static readonly bool inspect=Environment.GetEnvironmentVariable("GEOSCAN_INSPECT")=="1";
 internal bool embedded=false;
 bool detached,explicitPos,keepOnTop=true,dragging;
 Point dragOffset;
 int painted, signals;
 readonly Process game;
 EngineClient engine;
 volatile Process reader;
 int retryDelay=2;
 readonly Stopwatch retryClock=new Stopwatch();
 readonly Stopwatch arrival=new Stopwatch();
 bool away;
 void StopReader(){
  if(engine!=null){engine.Dispose();engine=null;}
  var old=reader;reader=null;
  data.Clear();Invalidate();
  if(old==null)return;
  try{if(!old.HasExited)old.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  old.Dispose();
 }
 void Retry(){
  StopReader();health.Set(Health.Lost,"Leitor desconectado");ClearReading();retryClock.Restart();
 }
 readonly Timer timer=new Timer();
 bool exitKey;
 System.Threading.EventWaitHandle reopen;
 NotifyIcon tray;
 ContextMenuStrip BuildMenu(){
  var menu=new ContextMenuStrip();
  var filterItem=new ToolStripMenuItem("Selecionar minérios ("+shortcuts.Hint('F')+")",null,(o,e)=>OpenSelector());
  var trailItem=new ToolStripMenuItem("Histórico / Radar ("+shortcuts.Hint('H')+")",null,(o,e)=>{showSites=false;showDrops=false;recovery.active=false;ClearDestination();returnHome=false;showTrail=!showTrail;Invalidate();});
  var homeItem=new ToolStripMenuItem("Marcar base ("+shortcuts.Hint('B')+")",null,(o,e)=>ToggleHomeNow());
  var focusItem=new ToolStripMenuItem("Alternar foco ("+shortcuts.Hint('M')+")",null,(o,e)=>NextFilter());
  var externalItem=new ToolStripMenuItem("Janela externa (fora do Minecraft)",null,(o,e)=>SetDetached(!detached));
  var monitorItem=new ToolStripMenuItem("Mover para outro monitor",null,(o,e)=>{if(!detached)SetDetached(true);MoveToNextMonitor();});
  var topItem=new ToolStripMenuItem("Sempre no topo",null,(o,e)=>{keepOnTop=!keepOnTop;SaveKeepOnTop();if(detached)TopMost=keepOnTop;});
  var exitItem=new ToolStripMenuItem("Encerrar GeoScan ("+shortcuts.Hint('G')+")",null,(o,e)=>AskExit());
  menu.Items.AddRange(new ToolStripItem[]{filterItem,trailItem,homeItem,focusItem,new ToolStripSeparator(),externalItem,monitorItem,topItem,new ToolStripSeparator(),exitItem});
  menu.Items.Insert(3,new ToolStripMenuItem("Retorno aos itens ("+shortcuts.Hint('D')+")",null,(o,e)=>ToggleRecovery()));
  menu.Items.Insert(4,new ToolStripMenuItem("Salvar último ponto para retorno ("+shortcuts.Hint('R')+")",null,(o,e)=>MarkRecovery()));
  menu.Items.Insert(3,new ToolStripMenuItem("Drops no chão ("+shortcuts.Hint('L')+")",null,(o,e)=>ToggleDrops()));
  var soundItem=new ToolStripMenuItem("Som do Warden",null,(o,e)=>ToggleSound());
  menu.Items.Insert(0,soundItem);
  menu.Items.Insert(1,new ToolStripMenuItem("Baús e Cidade Ancestral ("+shortcuts.Hint('C')+")",null,(o,e)=>ToggleSites()));
  menu.Items.Insert(2,new ToolStripMenuItem("Próximo alvo ("+shortcuts.Hint('N')+")",null,(o,e)=>NextSite()));
  menu.Opening+=(o,e)=>{
   soundItem.Checked=pulse.Enabled;soundItem.Text=(pulse.Failed?"Som do Warden · erro":"Som do Warden")+(soundKey?" ("+shortcuts.Hint('S')+")":"");
   trailItem.Checked=showTrail;
   homeItem.Text=trail.home!=null?"Limpar base ("+shortcuts.Hint('B')+")":"Marcar base ("+shortcuts.Hint('B')+")";
   externalItem.Visible=monitorItem.Visible=topItem.Visible=!embedded;
   externalItem.Checked=detached;
   monitorItem.Enabled=Screen.AllScreens.Length>1;
   topItem.Checked=keepOnTop;
   topItem.Enabled=detached;
  };
  var saved=menu.Items.Add("Ver ponto manual salvo",null,(o,e)=>{showSites=showDrops=false;manualView=recovery.active=true;Invalidate();});
  menu.Opening+=(o,e)=>saved.Enabled=recovery.target!=null;
  var compact=new ToolStripMenuItem("Micro HUD sobre o jogo",null,(o,e)=>{
   if(micro==null){micro=new MicroHud();UpdateMicro();}
   else{micro.Close();micro=null;}
  });
  menu.Items.Insert(0,compact);
  menu.Opening+=(o,e)=>compact.Checked=micro!=null;
  AddWorldMenu(menu);
  return menu;
 }
 void ShowTray(){
  tray=new NotifyIcon{Icon=this.Icon,Text="GeoScan | Radar ativo",ContextMenuStrip=embedded?null:BuildMenu(),Visible=true};
  if(embedded)tray.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Right&&UiCommands!=null)UiCommands();};
  tray.DoubleClick+=(o,e)=>OpenSelector();
  if(shortcuts.Error!=null)Notify("config",1,"GeoScan",shortcuts.Error,ToolTipIcon.Warning);
  if(!exitKey)Notify("shortcut",1,"GeoScan ativo","Atalho de saída ocupado. Use este ícone para encerrar.",ToolTipIcon.Info);
 }
 protected override void OnFormClosed(FormClosedEventArgs e){
  if(tray!=null){
   tray.Visible=false;if(tray.ContextMenuStrip!=null)tray.ContextMenuStrip.Dispose();tray.Dispose();
  }
  if(ContextMenuStrip!=null){
   var m=ContextMenuStrip;ContextMenuStrip=null;m.Dispose();
  }
  if(micro!=null){micro.Close();micro=null;}
  soundTimer.Dispose();pulse.Dispose();
  base.OnFormClosed(e);
 }
 readonly int x,y;
 readonly Stopwatch age=Stopwatch.StartNew();

 List<string[]> data=new List<string[]>();
 volatile bool closing;
 protected override bool ShowWithoutActivation {get{return !detached;}}
 protected override CreateParams CreateParams {get{var c=base.CreateParams;if(!detached)c.ExStyle|=inspect?0x08000000:0x080800A0;return c;}}
 void RegisterHotKeys(){
  if(Session.Replay||!IsHandleCreated)return;
  for(int id=1;id<=11;id++){
   bool ok=RegisterHotKey(Handle,id,0x4006,shortcuts[id]);
   shortcuts.Registered(id,ok);
   if(id==9)soundKey=ok;
   if(id==1)exitKey=ok;
  }
 }
 void UnregisterHotKeys(){
  if(Session.Replay||!IsHandleCreated)return;
  for(int id=1;id<=11;id++)UnregisterHotKey(Handle,id);
 }
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  RegisterHotKeys();
 }
 protected override void OnHandleDestroyed(EventArgs e){
  UnregisterHotKeys();
  base.OnHandleDestroyed(e);
 }
 void ToggleHomeNow(){
  away=false;arrival.Reset();
  if(data.Count==0||!health.Fresh||health.State!=Health.Live)return;
  var old=trail.home;
  trail.ToggleHome(age.ElapsedMilliseconds>1400?null:data.Find(v=>v[0]=="player"));
  try{if(places!=null)places.SaveHome(trail.home);}
  catch(Exception ex){trail.home=old;MessageBox.Show(ex.Message,"Falha ao salvar base");}
  if(trail.home==null)returnHome=false;
  Invalidate();
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312){
   bool active=detached||GetForegroundWindow()==game.MainWindowHandle;
   if(m.WParam.ToInt32()==10&&active)ToggleSites();
   else if(m.WParam.ToInt32()==11&&active)NextSite();
   else if(m.WParam.ToInt32()==9)ToggleSound();
   else if(m.WParam.ToInt32()==8&&active)ToggleDrops();
   else if(m.WParam.ToInt32()==6&&active)ToggleRecovery();
   else if(m.WParam.ToInt32()==7&&active)MarkRecovery();
   else if(m.WParam.ToInt32()==1)AskExit();
   else if(m.WParam.ToInt32()==2&&active){
    showSites=false;showDrops=false;recovery.active=false;ClearDestination();returnHome=false;showTrail=!showTrail;Invalidate();
   }else if(m.WParam.ToInt32()==3&&active){
    ToggleHomeNow();
   }else if(m.WParam.ToInt32()==4&&active){
    NextFilter();
   }else if(m.WParam.ToInt32()==5&&active){
    OpenSelector();
   }
   return;
  }
  base.WndProc(ref m);
 }
 internal void Sample(List<string[]> ready){
  var frame=String.Join("|",ready.ConvertAll(r=>String.Join(",",r)));
  if(!health.Accept(frame,true,engine==null?0:engine.QueueMs)){ClearReading();if(Session.Recording)Session.Record("");return;}
  if(gate.Expired(soundClock.ElapsedMilliseconds))Suspend();
  Recognize(ready);
  if(Discreet){
   ready=SafeRows(ready);
   frame=String.Join("|",ready.ConvertAll(r=>String.Join(",",r)));
  }
  if(Session.Recording)Session.Record(frame);
  gate.Clear();
  bool hadThreat=threat!=null;
  data=ready;age.Restart();UpdateWarden();
  if(threat!=null||hadThreat){
   if(AlertChanged!=null)AlertChanged();
   if(threat!=null&&soundTimer.Enabled)pulse.Tick(soundClock.ElapsedMilliseconds,threat.range,(engine!=null||reader!=null)&&health.Fresh,threat.angle);
   UpdateMicro();
  }
  IndexSites();
  var player=data.Find(v=>v[0]=="player");
  trail.Record(player);
  bool died=ReadDeath(data.Find(v=>v[0]=="death"));
  if(died){returnHome=false;manualView=false;showSites=false;showDrops=false;recovery.active=true;}
  if(player!=null){var loc=Trail.Block(player);MoveRoute(loc,died);drops.Update(ready,loc,recovery.last);
   recovery.last=loc;}
  if(player!=null){
   retryDelay=2;
   if(trail.home!=null){
    var b=Trail.Block(player);
    bool here=b[0]==trail.home[0]&&b[1]==trail.home[1]&&b[2]==trail.home[2];
    if(here&&away){
     arrival.Restart();
     if(Environment.GetEnvironmentVariable("GEOSCAN_VERIFY_RETURN")=="1"){
      try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"GeoScan-last-return.txt"),DateTime.UtcNow.ToString("O"));}
      catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
    away=!here;
   }
  }
  Invalidate();
 }
 void StartReader(int cycles){
  retryClock.Reset();age.Restart();
  if(!health.Check(game)){ClearReading();return;}
  if(cycles==0&&EngineClient.Enabled){
   engine=new EngineClient(game,this,"radar",line=>{
    var rows=new List<string[]>();
    if(line!="")foreach(string row in line.Split('|'))rows.Add(row.Split(','));
    Sample(rows);
   },Discontinuity);
   return;
  }
  var worker=reader=new Process();
  var pending=new List<string[]>();
  worker.StartInfo=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"locator.exe"),game.Id+" "+(cycles>0?cycles.ToString():"live"));
  worker.StartInfo.UseShellExecute=false;worker.StartInfo.CreateNoWindow=true;worker.StartInfo.RedirectStandardOutput=true;
  worker.OutputDataReceived+=(o,e)=>{
   if(e.Data==null||closing||worker!=reader)return;
   string[] r=e.Data.Split(',');
   if(r[0]=="reindex"||r[0]=="unavailable")pending.Clear();
   else if(r[0]=="site"||r[0]=="warden"||r[0]=="death"||r[0]=="drop"||r[0]=="loot_ready"||r[0]=="angles"||r[0]=="player"||r[0]=="sections"||r[0]=="validation"||r[0].StartsWith("minecraft:"))pending.Add(r);
   else if(r[0]!="elapsed_us")return;
   if(r[0]=="reindex"||r[0]=="elapsed_us"||r[0]=="unavailable"){
    if(r[0]=="elapsed_us" && Environment.GetEnvironmentVariable("GEOSCAN_WALK")=="1")
      try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"walk.txt"),DateTime.UtcNow.ToString("O")+"|"+String.Join("|",pending.ConvertAll(v=>String.Join(",",v)))+Environment.NewLine);}catch(IOException){}catch(UnauthorizedAccessException){}
    var ready=pending;pending=new List<string[]>();
    try{BeginInvoke((Action)(()=>{
     if(closing||worker!=reader)return;
     Sample(ready);
    }));}catch(InvalidOperationException){}
   }
  };
  try{worker.Start();worker.BeginOutputReadLine();}
  catch(System.ComponentModel.Win32Exception){Retry();}
  catch(InvalidOperationException){Retry();}
 }
 Radar(Process g,int left,int top,int cycles):this(g,left,top,cycles,true,false){}
 Radar(Process g,int left,int top,int cycles,bool detachedMode,bool hasExplicitPos){
  game=g;x=left;y=top;detached=detachedMode;explicitPos=hasExplicitPos;
  keepOnTop=LoadKeepOnTop();
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Information;
  Text="GeoScan | Radar";FormBorderStyle=Session.Replay?FormBorderStyle.FixedSingle:FormBorderStyle.None;
  StartPosition=FormStartPosition.Manual;ShowInTaskbar=detached||inspect;TopMost=!detached||keepOnTop;DoubleBuffered=true;
  ClientSize=new Size(422,322);BackColor=Color.FromArgb(10,23,29);Opacity=detached?1:(inspect?1:.94);
  if(!Session.Replay)Region=SharpPanel();ContextMenuStrip=detached?BuildMenu():null;
  if(detached)PlaceExternal(true);else Place();
  MouseDown+=(o,e)=>{
   if(!embedded&&detached&&e.Button==MouseButtons.Left){dragging=true;dragOffset=e.Location;Cursor=Cursors.SizeAll;}
  };
  MouseMove+=(o,e)=>{
   if(dragging){var p=Control.MousePosition;Location=new Point(p.X-dragOffset.X,p.Y-dragOffset.Y);}
  };
  MouseUp+=(o,e)=>{
   if(dragging&&e.Button==MouseButtons.Left){dragging=false;Cursor=Cursors.Default;SavePosition();}
  };
  Shown+=(o,e)=>{
   if(Session.Replay){
    Session.Play(this,line=>{var rows=new List<string[]>();if(line.Length>0)foreach(var r in line.Split('|'))rows.Add(r.Split(','));Sample(rows);});
    return;
   }
   ShowTray();soundTimer.Start();
   LoadSelection();
   StartReader(cycles);timer.Start();
  };
  soundTimer.Tick+=(o,e)=>{if(!closing&&threat!=null)pulse.Tick(soundClock.ElapsedMilliseconds,threat.range,(engine!=null||reader!=null)&&health.Fresh&&data.Count>0&&age.ElapsedMilliseconds<1200,threat.angle);};
  timer.Interval=160;
  timer.Tick+=(o,e)=>{
   if(game.HasExited){health.Set(Health.Lost,"Minecraft fechado");ClearReading();Close();return;}
   if(health.Expire())ClearReading();
   if(gate.Expired(soundClock.ElapsedMilliseconds))Suspend();
   if(!Session.Replay&&watch.Tick(health.Monitored,soundClock.ElapsedMilliseconds))SignalLost();
   UpdateMicro();
   if(threat==null&&nextNotice<=soundClock.ElapsedMilliseconds&&alerts.Dispatch(soundClock.ElapsedMilliseconds))
    nextNotice=soundClock.ElapsedMilliseconds+4500;
   if(health.State==Health.Blocked)return;
   if(reopen!=null&&reopen.WaitOne(0))OpenSelector();
   if(reader!=null&&(reader.HasExited||age.ElapsedMilliseconds>30000)){
    if(cycles>0){Close();return;}
    Retry();
   }
   if(engine==null&&reader==null&&retryClock.Elapsed.TotalSeconds>=retryDelay){
    retryDelay=Math.Min(30,retryDelay*2);StartReader(cycles);
   }
   Place();if(age.ElapsedMilliseconds>1400&&data.Count!=0){health.Set(Health.Lost,"Amostra expirada");ClearReading();}
  };
  FormClosing+=(o,e)=>{ChangeRoute();closing=true;timer.Stop();SavePosition();if(selector!=null)selector.Close();if(Environment.GetEnvironmentVariable("GEOSCAN_TEST")=="1")File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"paint.txt"),"visible="+painted+" live="+signals+" pos="+Location);StopReader();};
 }
 static bool IsVisibleOnAnyScreen(Rectangle rect){
  foreach(var s in Screen.AllScreens){
   var inter=Rectangle.Intersect(s.WorkingArea,rect);
   if(inter.Width>=60&&inter.Height>=60)return true;
  }
  return false;
 }
 Point ClampToScreen(Point pt){
  var rect=new Rectangle(pt.X,pt.Y,Width,Height);
  if(IsVisibleOnAnyScreen(rect))return pt;
  var wa=Screen.FromPoint(pt).WorkingArea;
  return new Point(Math.Max(wa.Left,Math.Min(wa.Right-Width,pt.X)),Math.Max(wa.Top,Math.Min(wa.Bottom-Height,pt.Y)));
 }
 static bool LoadDetachedMode(){
  try{
   if(File.Exists(modePrefs))return File.ReadAllText(modePrefs).Trim()!="overlay";
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return true;
 }
 void SaveMode(){
  try{
   Directory.CreateDirectory(prefsDir);
   File.WriteAllText(modePrefs,detached?"external":"overlay");
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static bool LoadKeepOnTop(){
  try{
   if(File.Exists(topPrefs))return File.ReadAllText(topPrefs).Trim()!="0";
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return true;
 }
 void SaveKeepOnTop(){
  try{
   Directory.CreateDirectory(prefsDir);
   File.WriteAllText(topPrefs,keepOnTop?"1":"0");
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 bool TryLoadPosition(out Point pt){
  pt=Point.Empty;
  try{
   if(!File.Exists(posPrefs))return false;
   var parts=File.ReadAllText(posPrefs).Trim().Split(',');
   int px,py;
   if(parts.Length==2&&int.TryParse(parts[0],out px)&&int.TryParse(parts[1],out py)){
    if(IsVisibleOnAnyScreen(new Rectangle(px,py,Width,Height))){pt=new Point(px,py);return true;}
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return false;
 }
 void SavePosition(){
  if(embedded||Session.Replay||!detached||WindowState!=FormWindowState.Normal)return;
  if(!IsVisibleOnAnyScreen(new Rectangle(Location.X,Location.Y,Width,Height)))return;
  try{
   Directory.CreateDirectory(prefsDir);
   File.WriteAllText(posPrefs,Location.X+","+Location.Y);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 Point DefaultExternalPoint(){
  Box gb=new Box();
  bool hasGameRect=game.MainWindowHandle!=IntPtr.Zero&&GetWindowRect(game.MainWindowHandle,out gb)&&gb.r>gb.l&&gb.b>gb.t;
  Screen gameScreen=hasGameRect?Screen.FromRectangle(Rectangle.FromLTRB(gb.l,gb.t,gb.r,gb.b)):Screen.PrimaryScreen;
  foreach(var s in Screen.AllScreens){
   if(!s.DeviceName.Equals(gameScreen.DeviceName,StringComparison.OrdinalIgnoreCase))
    return new Point(s.WorkingArea.Left+32,s.WorkingArea.Top+32);
  }
  var wa=gameScreen.WorkingArea;
  if(hasGameRect){
   int cy=Math.Max(wa.Top+20,Math.Min(wa.Bottom-Height-20,gb.t+60));
   if(gb.r+16+Width<=wa.Right)return new Point(gb.r+16,cy);
   if(gb.l-16-Width>=wa.Left)return new Point(gb.l-16-Width,cy);
   int cx=Math.Max(wa.Left+20,Math.Min(wa.Right-Width-20,gb.r-Width-20));
   if(gb.b+16+Height<=wa.Bottom)return new Point(cx,gb.b+16);
   if(gb.t-16-Height>=wa.Top)return new Point(cx,gb.t-16-Height);
  }
  return new Point(Math.Max(wa.Left,wa.Right-Width-24),wa.Top+60);
 }
 void PlaceExternal(bool useSaved){
  Point target;
  if(explicitPos){
   target=ClampToScreen(new Point(x,y));
  }else{
   Point saved;
   if(useSaved&&TryLoadPosition(out saved))target=saved;
   else target=DefaultExternalPoint();
  }
  Location=target;
  if(IsHandleCreated){
   if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
   if(!Visible)Visible=true;
   TopMost=keepOnTop;
  }
 }
 void MoveToNextMonitor(){
  var screens=Screen.AllScreens;
  if(screens.Length<=1)return;
  var current=Screen.FromControl(this);
  int idx=Array.FindIndex(screens,s=>s.DeviceName.Equals(current.DeviceName,StringComparison.OrdinalIgnoreCase));
  var next=screens[(idx+1)%screens.Length];
  if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
  Location=new Point(next.WorkingArea.Left+32,next.WorkingArea.Top+32);
  SavePosition();
 }
 void SetDetached(bool value){
  if(detached==value)return;
  if(detached)SavePosition();
  detached=value;
  SaveMode();
  bool wantTaskbar=detached||inspect;
  bool needRecreate=ShowInTaskbar==wantTaskbar;
  ShowInTaskbar=wantTaskbar;
  TopMost=!detached||keepOnTop;
  Opacity=detached?1:(inspect?1:.94);
  if(detached){
   if(ContextMenuStrip==null)ContextMenuStrip=BuildMenu();
  }else if(ContextMenuStrip!=null){
   var m=ContextMenuStrip;ContextMenuStrip=null;m.Dispose();
  }
  if(IsHandleCreated&&needRecreate)RecreateHandle();
  if(detached)PlaceExternal(true);
  else Place();
  Invalidate();
 }
 Region SharpPanel(){
  using(var path=new GraphicsPath()){
   foreach(var b in new[]{new[]{0,0,180},new[]{398,0,270},new[]{398,298,0},new[]{0,298,90}})
    path.AddArc(b[0],b[1],24,24,b[2],90);
   path.CloseFigure();return new Region(path);
  }
 }
 void Place(){
  if(detached)return;
  var h=game.MainWindowHandle;Box b;Point pt=new Point();
  if(!GetClientRect(h,out b)||!ClientToScreen(h,ref pt))return;
  Location=new Point(pt.X+Math.Max(0,Math.Min(b.r-Width,x<0?b.r-Width+x:x)),pt.Y+Math.Max(0,Math.Min(b.b-Height,y)));
  if(IsHandleCreated){
   bool display=(GetForegroundWindow()==h||GetForegroundWindow()==Handle)&&b.r>=Width&&b.b>=Height;
   Visible=display;
   if(display)SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x53);

  }
 }
 static double N(string n){return double.Parse(n,CultureInfo.InvariantCulture);}
 void LabelAt(Graphics g,string s,float x,float y,int size,Color col,bool bold=false){
  using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(col))g.DrawString(s,f,brush,x,y);
 }
 static string[] keys={"diamond","emerald","iron","coal","copper","gold","lapis","redstone","ancient","quartz"};
 static string[] labels={"Diamante","Esmeralda","Ferro","Carvão","Cobre","Ouro","Lápis-lazúli","Redstone","Detritos","Quartzo"};
 static string[] colors={"61EAFF","00D883","BFC4CA","000000","B47747","FFE300","729EFF","FF6474","D19E93","F6F2FF"};
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  var mint=Color.FromArgb(103,239,201);var muted=Color.FromArgb(158,187,194);
  LabelAt(g,Session.Replay?"REPLAY":Session.Recording?"● REC":embedded?"R A D A R":"G E O S C A N",14,10,14,mint,true);
  if(health.State==Health.Blocked||health.State==Health.Lost||health.State==Health.Waiting){
   LabelAt(g,health.State,16,70,18,Color.Orange,true);
   LabelAt(g,health.Detail,16,105,13,Color.White);
   LabelAt(g,shortcuts.Hint('G')+"   Encerrar",16,230,12,muted);
   PaintWarden(g,false,false);return;
  }
  var a=data.Find(r=>r[0]=="angles");var p=data.Find(r=>r[0]=="player");
  bool live=a!=null&&p!=null;
  double heading=live?N(a[1])*Math.PI/180:Math.PI;
  if(Visible){painted++;if(live)signals++;}
  var dest=UsingCompass?compass.point:manualView?recovery.target:null;
  bool guide=!UsingCompass||(compass.fresh&&compass.dimension==0);
  var goal=showSites?(chosen==null?null:chosen.pos):showDrops?drops.goal:recovery.active?(guide?dest:null):trail.home;
  if(goal==null||p==null)
   LabelAt(g,live?("AZ "+a[1]+"°    /    40 m"):(p==null?(retryClock.IsRunning?"RECONECTANDO":"BUSCANDO SINAL"):"NORTE NO TOPO"),276,12,12,muted,true);
  using(var pen=new Pen(Color.FromArgb(47,74,81))){
   g.DrawLine(pen,16,39,406,39);g.DrawLine(pen,16,242,406,242);
   for(int r=21;r<=63;r+=21)g.DrawEllipse(pen,81-r,115-r,2*r,2*r);
   g.DrawLine(pen,18,115,144,115);g.DrawLine(pen,81,52,81,178);
  }
  if(!live && p!=null){
   LabelAt(g,"NORTE ↑",54,36,11,Color.Gold,true);
   using(var center=new SolidBrush(mint))g.FillEllipse(center,77,111,8,8);
  }else if(live)using(var b=new SolidBrush(mint))g.FillPolygon(b,new[]{new Point(81,107),new Point(87,121),new Point(81,118),new Point(75,121)});
  int layer=p==null?0:(int)Math.Floor(N(p[2]));
  if(p!=null) LabelAt(g,"Sua camada  Y "+layer,126,9,14,mint,true);
  if(showSites)PaintSites(g,p,heading,mint,muted);
  else if(showDrops){
   LabelAt(g,"DROPS NO CHÃO",158,46,12,mint,true);
   if(goal==null||p==null)LabelAt(g,!drops.ready||p==null?"Buscando sinal…":"Sem drops carregados",158,87,13,muted);
   else{
    LabelAt(g,drops.best.Count+" pilha(s) em 5 m",285,47,11,muted);
    var totals=new Dictionary<string,int>();
    foreach(var item in drops.best){if(!totals.ContainsKey(item.Label))totals[item.Label]=0; totals[item.Label]++;}
    int row=0;
    foreach(var it in totals){
     if(row==5)break;
     string label=it.Key.Length>22?it.Key.Substring(0,21)+"…":it.Key;
     LabelAt(g,label+"  ×"+it.Value,158,69+row*20,12,Color.White,true);row++;
    }
    LabelAt(g,"X "+goal[0]+"    Y "+goal[1]+"    Z "+goal[2],158,178,14,mint,true);
    var loc=Trail.Block(p);LabelAt(g,Trail.Offset(goal[0]-loc[0],goal[2]-loc[2]),158,205,12,muted);
   }
   LabelAt(g,shortcuts.Hint('L')+"  Voltar",14,206,11,muted);
  }else if(recovery.active){
   var b=dest;
   var c=Color.FromArgb(255,155,111);
   LabelAt(g,UsingCompass?"ÚLTIMA MORTE":"RETORNO AOS ITENS",158,49,13,c,true);
   if(b==null){
    LabelAt(g,"Sem ponto salvo",158,86,14,Color.White,true);
    LabelAt(g,shortcuts.Hint('R')+" marca o último ponto",158,122,12,muted);
   }else{
    LabelAt(g,UsingCompass?((compass.fresh?"RAM · ":"Anterior · ")+compass.World):(recovery.manual?"Manual":"Ponto provável")+"   "+recovery.stamp,158,74,12,muted);
    LabelAt(g,"X "+b[0]+"    Y "+b[1]+"    Z "+b[2],158,99,14,Color.White,true);
    if(!guide)LabelAt(g,"Confira mundo e dimensão",158,130,12,muted);
    else if(p!=null){
     var now=Trail.Block(p);int dy=b[1]-now[1];
     LabelAt(g,Trail.Offset(b[0]-now[0],b[2]-now[2]),158,126,13,c,true);
     LabelAt(g,dy==0?"Mesma camada":(dy>0?"Suba ":"Desça ")+Math.Abs(dy)+" blocos",158,150,13,Color.White);
     if(Math.Abs(b[0]-now[0])<=2&&Math.Abs(b[2]-now[2])<=2&&Math.Abs(dy)<=2)
      LabelAt(g,"VOCÊ CHEGOU AO PONTO",158,177,12,mint,true);
    }
   }
   LabelAt(g,(UsingCompass?compass.failed:recovery.failed)?"Falha ao salvar em disco":shortcuts.Hint('D')+"   Voltar ao radar",158,211,12,muted);
  }else if(showTrail){
   LabelAt(g,"HISTÓRICO",158,44,10,muted,true);
   LabelAt(g,"X",253,44,10,muted,true);
   LabelAt(g,"Y",311,44,10,muted,true);
   LabelAt(g,"Z",353,44,10,muted,true);
   if(trail.points.Count==0)LabelAt(g,"Aguardando posição",158,104,13,muted);
   for(int i=0;i<trail.points.Count;i++){
    var b=trail.points[trail.points.Count-1-i];
    int y=65+24*i;
    LabelAt(g,i==0?"Último":i==1?"Anterior":i+" atrás",158,y,12,i==0?mint:muted,true);
    for(int j=0;j<3;j++)LabelAt(g,b[j].ToString(),j==0?250:j==1?308:350,y,12,Color.White);
   }
   var gold=Color.FromArgb(255,193,91);
   if(trail.home!=null){
    LabelAt(g,"BASE",158,187,10,gold,true);
    LabelAt(g,"X "+trail.home[0]+"    Y "+trail.home[1]+"    Z "+trail.home[2],198,185,12,Color.White,true);
   }
   LabelAt(g,trail.ReturnHint(p==null?null:Trail.Block(p),shortcuts.Hint('B')),158,209,13,gold,true);
   if(p!=null)foreach(var b in trail.points){
    double dx=b[0]+.5-N(p[1]),dz=b[2]+.5-N(p[3]);
    double d=Math.Sqrt(dx*dx+dz*dz);
    if(d>40||d<1)continue;
    double t=Target.Bearing(dx,dz,heading);
    double r=14+47*Math.Sqrt(d/40);
    using(var brush=new SolidBrush(mint))g.FillEllipse(brush,78+(float)(Math.Sin(t)*r),112-(float)(Math.Cos(t)*r),6,6);
   }
  }else{
  LabelAt(g,selected==1023?"MINÉRIO":"FILTRADO",158,44,10,muted,true);
  LabelAt(g,"DIST.",242,44,10,muted,true);
  LabelAt(g,"CAMADA",282,44,10,muted,true);
  LabelAt(g,"DESNÍVEL",335,44,10,muted,true);
  int row=0;
  var dots=new List<PointF>();
  if(p!=null){
   var ores=Nearest(data,selected);
   var scan=data.Find(v=>v[0]=="sections"&&v.Length>=6);
   var counts=data.Find(v=>v[0]=="validation"&&v.Length>=4);
   string reason=scan!=null&&scan[3]=="0"?"Terreno indisponível":
    counts!=null&&counts[1]!="0"&&scan!=null&&scan[5]=="0"?"Validando blocos":"Sem sinal em 40 m";
   bool hidden=ores.Count==0&&Nearest(data).Count>0;
   var seen=new HashSet<int>();
   bool detail=false;
   foreach(var r in ores){
    int k=Array.FindIndex(keys,s=>r[0].Contains(s));if(k<0||row>=8)continue;
    seen.Add(k);
    bool focus=filter<0?row==0:k==filter;
    var c=Ink(k);
    double dx=N(r[1])+.5-N(p[1]),dz=N(r[3])+.5-N(p[3]),dist=N(r[4]);
    int ox=(int)N(r[1])-(int)Math.Floor(N(p[1])),oz=(int)N(r[3])-(int)Math.Floor(N(p[3]));
    PointF dot=new PointF();
    {
     double theta=Target.Bearing(dx,dz,heading);
     double radius=14+47*Math.Sqrt(Math.Sqrt(dx*dx+dz*dz)/40);
     for(int step=0;step<=48;step++){
      double rr=radius+(step%2==1?1:-1)*((step+1)/2)*2;
      if(rr<14||rr>61)continue;
      dot=new PointF(81+(float)(Math.Sin(theta)*rr),115-(float)(Math.Cos(theta)*rr));
      if(!dots.Exists(q=>(q.X-dot.X)*(q.X-dot.X)+(q.Y-dot.Y)*(q.Y-dot.Y)<100))break;
     }
     dots.Add(dot);
    }
    int yy=64+row++*22;
    if(focus)using(var highlight=new SolidBrush(Color.FromArgb(36,c)))g.FillRectangle(highlight,153,yy-2,255,20);
    using(var brush=new SolidBrush(c)){
     if(ox!=0||oz!=0)Dot(g,k,dot.X-4,dot.Y-4,8);
     else using(var ring=new Pen(c,2))g.DrawEllipse(ring,71,105,20,20);
     Dot(g,k,158,yy+5,7);
     for(int j=0;j<4-dist/10;j++)g.FillRectangle(brush,389+j*4,yy+11-j*2,2,4+j*2);
    }
    LabelAt(g,labels[k],169,yy,12,c,true);
    LabelAt(g,dist.ToString("0.0")+"m",242,yy,12,Color.White);
    int target=(int)N(r[2]), delta=target-layer;
    LabelAt(g,"Y "+target,282,yy,12,Color.White,true);
    LabelAt(g,delta==0?"Igual":(delta>0?"↑ ":"↓ ")+Math.Abs(delta),338,yy,13,delta==0?muted:mint,true);
    if(focus){
     detail=true;
     LabelAt(g,(filter<0?"Perto · ":"Foco · ")+labels[k],14,185,12,c,true);
     LabelAt(g,"X "+r[1]+"    Y "+r[2]+"    Z "+r[3],14,204,11,Color.White,true);
     LabelAt(g,Trail.Offset(ox,oz),14,221,11,c,true);
    }
   }
   for(int k=0;k<8&&row<8;k++){
    if(!EnabledOre(k)||seen.Contains(k))continue;
    int yy=64+row++*22;
    Dot(g,k,158,yy+5,7);
    LabelAt(g,labels[k],169,yy,12,muted);
    LabelAt(g,reason,242,yy,11,muted);
   }
   if(!detail){
    LabelAt(g,hidden?"Ocultos pelo filtro":filter<0?"Sem alvos":"Foco · "+labels[filter],14,190,12,muted,true);
    LabelAt(g,hidden?shortcuts.Hint('F')+" · Filtro":reason,14,211,11,muted);
   }
  }else LabelAt(g,"Aguardando posição\ne orientação",157,91,14,muted);
  }
  LabelAt(g,p==null?"Leitura local":"XYZ  "+String.Join("   ",Trail.Block(p)),14,251,12,muted);
  if(goal!=null&&p!=null){
   var b=goal;
   var amber=Color.FromArgb(255,193,91);
   double dx=b[0]+.5-N(p[1]),dz=b[2]+.5-N(p[3]);
   double d=Math.Sqrt(dx*dx+dz*dz);
   int dy=b[1]-layer;
   var here=Trail.Block(p);
   bool same=here[0]==b[0]&&here[2]==b[2];
   string range=same?(dy==0?"aqui":"0m"):d<1000?d.ToString("0.0")+"m":(d/1000).ToString("0.0")+"km";
   if(!showSites&&!showDrops&&!recovery.active&&same&&dy==0&&arrival.IsRunning&&arrival.ElapsedMilliseconds<6000)
    LabelAt(g,"CHEGOU À BASE",274,10,14,mint,true);
   else LabelAt(g,(showSites?"Alvo ":showDrops?"Drops ":recovery.active?"Itens ":"Base ")+range+(dy==0?"":(dy>0?" ↑":" ↓")+Math.Abs(dy)),274,11,12,amber,true);
   if(!same){
    double t=Target.Bearing(dx,dz,heading);
    float u=81+(float)(64*Math.Sin(t)),v=115-(float)(64*Math.Cos(t));
    using(var brush=new SolidBrush(amber))g.FillPolygon(brush,new[]{new PointF(u,v-6),new PointF(u+6,v),new PointF(u,v+6),new PointF(u-6,v)});
   }
  }
  PaintWarden(g,p!=null,data.Exists(v=>v[0]=="loot_ready"));
  LabelAt(g,"Ctrl+Shift   "+shortcuts.Hint('C',false)+" Baús   "+shortcuts.Hint('D',false)+" Morte   "+shortcuts.Hint('B',false)+" Base   "+shortcuts.Hint('F',false)+" Filtro",157,251,11,muted);
 }
 [STAThread] static void Main(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();
  if(!Session.Init(args,"radar"))return;
  if(Session.Replay){Application.Run(new Radar(Process.GetCurrentProcess(),40,40,0,true,true));return;}
  bool first;
  using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\GeoScan.Radar.OpenFilters.v1",out first)){
   if(!first){if(Session.Recording)MessageBox.Show("Feche a instância ativa antes de gravar.");else signal.Set();return;}
   // A previous build can still own the hotkeys during an in-place upgrade.
   using(var self=Process.GetCurrentProcess()){
    foreach(var other in Process.GetProcessesByName("GeoScan")){
     using(other){
      try{
       if(other.Id!=self.Id&&other.SessionId==self.SessionId&&!other.HasExited&&other.StartTime<self.StartTime)return;
      }catch(InvalidOperationException){}
     }
    }
   }
   RunRadar(args,signal);
  }
 }
 static void RunRadar(string[] args,System.Threading.EventWaitHandle signal){
  var games=Process.GetProcessesByName("Minecraft.Windows");
  if(games.Length!=1||!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"locator.exe"))){MessageBox.Show("Abra seu mundo local no Minecraft e mantenha locator.exe junto ao radar.");return;}
  bool? modeArg=null;
  var nums=new List<int>();
  foreach(string a in args){
   string low=a.ToLowerInvariant();
   if(low=="--overlay"||low=="-overlay"||low=="overlay"){modeArg=false;continue;}
   if(low=="--janela"||low=="--window"||low=="--external"||low=="--fora"||low=="janela"||low=="window"){modeArg=true;continue;}
   int v;
   if(int.TryParse(a,out v))nums.Add(v);
  }
  bool detachedMode=modeArg.HasValue?modeArg.Value:(Environment.GetEnvironmentVariable("GEOSCAN_TEST")=="1"?false:LoadDetachedMode());
  int left=-20,top=264,cycles=0;
  bool explicitPos=nums.Count>=2;
  if(explicitPos){left=nums[0];top=nums[1];}
  if(nums.Count>=3)cycles=nums[2];
  var radar=new Radar(games[0],left,top,cycles,detachedMode,explicitPos);
  if(nums.Count==6)radar.trail.home=new[]{nums[3],nums[4],nums[5]};
  radar.reopen=signal;
  Application.Run(radar);
 }
}













