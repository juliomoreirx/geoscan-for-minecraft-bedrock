using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;

partial class Radar {
 internal DeathEntry selectedDeath {get{return session.selectedDeath;}set{session.selectedDeath=value;}}
 internal bool manualSession {get{return session.manualSession;}set{session.manualSession=value;}}
 internal string AutoReason {get{return session.AutoReason;}}
 internal string ProfileDisplay {get{return AutoReason==""?Profile:"Auto · "+Profile;}}
 internal string recognitionRoot=null;
 partial void Recognize(List<string[]> rows){
  if(Session.Replay||(recognitionRoot==null&&engine==null))return;
  session.Recognize(rows,recognitionRoot??prefsDir,health.State==Health.Live,Discreet,Resume,SetWorld);
 }
 internal string HistoryError {get{return session.HistoryError;}}
 bool unassignedSelection {get{return session.unassignedSelection;}set{session.unassignedSelection=value;}}
 internal bool NewDeath {get{return session.NewDeath;}set{session.NewDeath=value;}}
 internal DeathLog Journal(bool unassigned){return session.Journal(unassigned,recognitionRoot??prefsDir);}
 partial void StartHistory(){if(!Session.Replay)session.StartHistory();}
 internal void RecordDeath(bool changed){
  if(!Session.Replay&&health.Fresh)session.RecordDeath(changed,recognitionRoot??prefsDir);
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
