using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;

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
partial class Radar {
 internal DeathEntry selectedDeath;
 internal bool manualSession;
 Places suspendedWorld;
 DeathEntry suspendedTarget;
 bool suspendedHome,suspendedOther;
 string suspendedReason;
 ulong signalToken;
 readonly System.Diagnostics.Stopwatch gap=new System.Diagnostics.Stopwatch();
 partial void SuspendNavigation(){
  if(places==null||Session.Replay)return;
  suspendedWorld=places;suspendedTarget=selectedDeath;suspendedHome=returnHome;
  suspendedOther=unassignedSelection;suspendedReason=AutoReason;gap.Restart();
 }
 partial void ResumeNavigation(){
  if(places==null||suspendedWorld==null)return;
  var previous=suspendedWorld;suspendedWorld=null;
  if(previous.Home!=places.Home||gap.ElapsedMilliseconds>60000)return;
  try{
   if(suspendedTarget!=null&&Journal(suspendedOther).Load().Any(x=>x.Encode()==suspendedTarget.Encode())){
    selectedDeath=suspendedTarget;unassignedSelection=suspendedOther;recovery.active=true;
   }else if(suspendedHome&&trail.home!=null)returnHome=true;
  }catch(Exception ex){HistoryError=ex.Message;}
 }
 internal void CheckContinuity(ulong token){
  bool resume=token!=0&&signalToken==token&&places==null&&suspendedWorld!=null&&gap.ElapsedMilliseconds<5000;
  signalToken=token;
  if(!resume)return;
  try{SetWorld(suspendedWorld);AutoReason=suspendedReason;}
  catch(Exception ex){suspendedWorld=null;HistoryError=ex.Message;}
 }
 internal void CancelResume(){suspendedWorld=null;suspendedTarget=null;}
 internal string AutoReason="";
 internal string ProfileDisplay {get{return AutoReason==""?Profile:"Auto · "+Profile;}}
 internal string recognitionRoot=null;
 string previousDeath;
 int consistent;
 long nextLearn,nextCheck;
 string candidate;
 partial void ResetRecognition(){
  if(places!=null)manualSession=false;
  AutoReason="";previousDeath=candidate=null;consistent=0;nextLearn=nextCheck=0;
 }
 static string Landmarks(Places w){return Path.Combine(Path.GetDirectoryName(w.Home),"referencias-v1.txt");}
 static string[] KeysFor(List<string[]> rows){
  return rows.Where(r=>r.Length==9&&r[0]=="vein").Select(r=>String.Join(",",r.Skip(1).Take(4))).Distinct().Take(64).ToArray();
 }
 static bool TerrainMatch(string file,string[] keys){
  if(keys.Length<6||!File.Exists(file))return false;
  var matches=keys.Intersect(File.ReadLines(file).Take(4096)).ToArray();
  if(matches.Length<6)return false;
  return matches.Select(k=>k.Split(',')).Select(k=>(int.Parse(k[1])>>4)+","+(int.Parse(k[3])>>4)).Distinct().Count()>=3;
 }
 partial void Recognize(List<string[]> rows){
  if(Session.Replay||manualSession||(recognitionRoot==null&&engine==null))return;
  if(engine!=null)CheckContinuity(engine.Continuity);
  var death=rows.Find(r=>r.Length==5&&r[0]=="death"&&r[4]=="0");
  string current=death==null?null:String.Join("|",death.Skip(1).Take(3));
  bool stable=current!=null&&current==previousDeath;previousDeath=current;
  long now=DateTime.UtcNow.Ticks;
  try{
   if(places!=null){
    if(now<nextLearn||Discreet||health.State!=Health.Live)return;
    nextLearn=now+TimeSpan.TicksPerSecond*5;
    var marks=KeysFor(rows);if(marks.Length<6)return;
    var path=Landmarks(places);
    var old=File.Exists(path)?File.ReadLines(path).Take(4096).ToArray():new string[0];
    if(marks.Except(old).Any())Places.Write(path,String.Join(Environment.NewLine,marks.Concat(old).Distinct().Take(4096)));
    return;
   }
   if(health.State!=Health.Live){candidate=null;consistent=0;return;}
   if(now<nextCheck)return;
   if(current!=null&&!stable)return;
   nextCheck=now+TimeSpan.TicksPerMillisecond*500;
   var root=recognitionRoot??prefsDir;
   var keys=Discreet?new string[0]:KeysFor(rows);
   var hits=new List<Places>();string reason="";
   foreach(string name in Places.List(root)){
    var w=new Places(root,name,0);
    var last=new DeathLog(Path.GetDirectoryName(w.Home)).Latest;
    bool same=stable&&last!=null&&(last.Kind=="observed"||last.Kind=="event")&&String.Join("|",last.At)==current;
    bool terrain=TerrainMatch(Landmarks(w),keys);
    if(terrain||same){hits.Add(w);reason=terrain?"terreno":"última morte";}
   }
   if(hits.Count!=1){candidate=null;consistent=0;return;}
   string match=hits[0].Name;
   consistent=candidate==match?consistent+1:1;candidate=match;
   if(consistent<2&&reason=="terreno")return;
   SetWorld(hits[0]);AutoReason=reason;
   if(stable)ReadDeath(death);
  }catch(Exception ex){candidate=null;consistent=0;HistoryError="Perfil automático indisponível · "+ex.Message;}
 }
 internal string HistoryError="";
 bool unassignedSelection;
 internal bool NewDeath;
 int[] recorded;
 internal DeathLog Journal(bool unassigned){
  if(unassigned)return new DeathLog(Path.Combine(recognitionRoot??prefsDir,"sem-perfil","overworld"));
  if(places==null)throw new InvalidOperationException("Selecione o perfil do mundo.");
  return new DeathLog(Path.GetDirectoryName(places.Home));
 }
 partial void ClearDestination(){CancelResume();selectedDeath=null;NewDeath=false;}
 partial void StartHistory(){
  if(places==null||Session.Replay||compass.point==null||compass.dimension!=0)return;
  try{
   var log=Journal(false);
   if(log.Empty)log.Add(compass.point,new DateTimeOffset(File.GetLastWriteTimeUtc(places.Death)).ToUnixTimeMilliseconds(),"legacy");
  }catch(Exception ex){HistoryError=ex.Message;}
 }
 internal void ResetHistory(){
  recorded=null;selectedDeath=null;NewDeath=false;HistoryError="";
 }
 internal void RecordDeath(bool changed){
  if(Session.Replay||!health.Fresh||!compass.fresh||compass.dimension!=0||compass.point==null)return;
  if(!changed&&recorded!=null&&recorded.SequenceEqual(compass.point))return;
  recorded=(int[])compass.point.Clone();
  if(changed&&selectedDeath!=null)NewDeath=true;
  try{
   Journal(places==null).Add(recorded,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),changed?"event":"observed");
   HistoryError="";
  }catch(Exception ex){HistoryError=ex.Message;}
 }
 internal void RemoveDeath(DeathEntry item,int token,bool other){
  if(token!=generation)throw new InvalidOperationException("O perfil mudou. Abra Mortes novamente.");
  Journal(other).Remove(item);
  if(selectedDeath!=null&&other==unassignedSelection&&selectedDeath.Encode()==item.Encode())Normal();
 }
 internal void ChooseDeath(DeathEntry entry,int token,bool unassigned){
  if(token!=generation||!health.Fresh||health.State!=Health.Live)throw new InvalidOperationException("Leitura ou perfil mudou. Abra Mortes novamente.");
  if(!Journal(unassigned).Load().Any(r=>r.Encode()==entry.Encode()))throw new InvalidOperationException("Escolha um registro do histórico atual.");
  Normal();selectedDeath=entry;unassignedSelection=unassigned;NewDeath=false;recovery.active=true;
 }
 internal string DeathHint {get{
  if(selectedDeath==null)return "";
  return (unassignedSelection?"Sem perfil · ":"")+selectedDeath.Label+" · "+selectedDeath.When;
 }}
}
partial class Unified {
 void DeathPicker(){
  int token=radar.Generation;
  var panel=new StackPanel();var w=Dialog("Histórico de mortes",panel,550);
  var note=Text("Superfície · Horários de observação. A presença dos itens é desconhecida. Um ponto recuperado pode não ser a penúltima morte.",muted,13);
  note.TextWrapping=TextWrapping.Wrap;panel.Children.Add(note);
  var buttons=new WrapPanel{Margin=new Thickness(0,10,0,8)};panel.Children.Add(buttons);
  var heading=Text("",mint,14);panel.Children.Add(heading);
  var list=new StackPanel();var scroll=new ScrollViewer{Content=list,MaxHeight=330,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  panel.Children.Add(scroll);
  var error=Text("",warn,13);error.TextWrapping=TextWrapping.Wrap;panel.Children.Add(error);
  bool other=radar.Profile=="Temporário";int page=0;
  Action refresh=null;refresh=()=>{
   list.Children.Clear();scroll.ScrollToTop();error.Text=radar.HistoryError;
   heading.Text=other?"Sem perfil · confirme o mundo antes de seguir":radar.ProfileDisplay;
   try{
    var entries=radar.Journal(other).Load();
    page=Math.Min(page,Math.Max(0,(entries.Count-1)/12));
    if(entries.Count==0){list.Children.Add(Text("Nenhuma posição registrada nesta lista.",muted,14));return;}
    foreach(var item in entries.Skip(page*12).Take(12)){
     var entry=item;
     var label=entry.XYZ+"\n"+entry.Label+"   ·   "+entry.When;
     var b=ActionButton(label,()=>{
      if(other&&MessageBox.Show(w,"O mundo deste registro é desconhecido. Você confirma que o ponto pertence ao mundo atual?","Confirmar destino",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
      try{
       radar.ChooseDeath(entry,token,other);UseAnimals(false);
       if(left.Visibility!=Visibility.Visible)Select(1);
       Tick();w.Close();
      }catch(Exception ex){error.Text=ex.Message;}
     });
     b.HorizontalContentAlignment=HorizontalAlignment.Left;
     AutomationProperties.SetName(b,"Ir para "+label);
     if(entry.Kind=="recovered")b.Foreground=warn;
     var line=new DockPanel();
     var remove=ActionButton("Remover",()=>{
      if(MessageBox.Show(w,"Remover do histórico? A bússola do jogo não muda.\n"+label,"Remover registro",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
      try{radar.RemoveDeath(entry,token,other);refresh();Tick();scroll.Focus();}
      catch(Exception ex){error.Text=ex.Message;}
     });
     AutomationProperties.SetName(remove,"Remover do histórico "+label);
     DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);line.Children.Add(b);list.Children.Add(line);
    }
    heading.Text+="   ·   "+(page*12+1)+"–"+Math.Min(entries.Count,(page+1)*12)+" de "+entries.Count;
   }catch(Exception ex){error.Text=ex.Message;}
  };
  buttons.Children.Add(ActionButton(other?"Escolher mundo":radar.Profile,()=>{
   if(radar.Profile=="Temporário"){w.Close();ProfileDialog(false);if(radar.Profile!="Temporário")DeathPicker();return;}
   other=false;page=0;refresh();
  }));
  buttons.Children.Add(ActionButton("Sem perfil",()=>{other=true;page=0;refresh();}));
  var bottom=new WrapPanel{Margin=new Thickness(0,10,0,0)};panel.Children.Add(bottom);
  bottom.Children.Add(ActionButton("Recentes",()=>{page=Math.Max(0,page-1);refresh();}));
  bottom.Children.Add(ActionButton("Anteriores",()=>{if(list.Children.Count==12){try{if(radar.Journal(other).Load().Count>(page+1)*12)page++;}catch(Exception ex){error.Text=ex.Message;return;}refresh();}}));
  if(radar.selectedDeath!=null)bottom.Children.Add(ActionButton("Parar resgate",()=>{radar.Normal();w.Close();}));
  bottom.Children.Add(ActionButton("Fechar",w.Close));
  var guard=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
  guard.Tick+=delegate{if(token!=radar.Generation)w.Close();};
  w.Closed+=delegate{guard.Stop();};refresh();guard.Start();w.ShowDialog();
 }
}
