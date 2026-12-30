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
 internal string HistoryError="";
 bool unassignedSelection;
 internal bool NewDeath;
 int[] recorded;
 internal DeathLog Journal(bool unassigned){
  if(unassigned)return new DeathLog(Path.Combine(prefsDir,"sem-perfil","overworld"));
  if(places==null)throw new InvalidOperationException("Selecione o perfil do mundo.");
  return new DeathLog(Path.GetDirectoryName(places.Home));
 }
 partial void ClearDestination(){selectedDeath=null;NewDeath=false;}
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
   heading.Text=other?"Sem perfil · confirme o mundo antes de seguir":radar.Profile;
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
