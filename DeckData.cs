using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using GeoScan.Core;

sealed class Signal : IFocusTarget {
 public string Name,Color,Shape,Note;
 public string Key {get;set;}
 public double Rank;
 public double X,Y,Z,Distance;
 public bool Historic;
 public Signal(string name,double x,double y,double z,string color,string shape="●",string note=""){
  Name=name;X=x;Y=y;Z=z;Color=color;Shape=shape;Note=note;
 }
 public string XYZ {get{return "X "+Math.Floor(X)+"    Y "+Math.Floor(Y)+"    Z "+Math.Floor(Z);}}
}
sealed class Deck {
 public string Title,State,Empty,Extra="",Reason="";
 public double X,Y,Z,Yaw,Radius;
 public bool HasPlayer,North,History,Arrived;
 public List<Signal> Rows=new List<Signal>(),Dots=new List<Signal>();
 public Signal Aim;
 public void Add(Signal s,bool row=true,bool dot=true){
  s.Distance=new Target(s.Name,s.X,s.Y,s.Z).Distance(X,Y,Z);
  if(row)Rows.Add(s);if(dot)Dots.Add(s);
 }
 public Signal Block(int[] b,string name,string note="",string color="FFC75B"){
  if(b==null)return null;
  return new Signal(name,b[0]+.5,b[1],b[2]+.5,color,"◆",note);
 }
 public string Turn(Signal s){
  var dx=s.X-X;var dz=s.Z-Z;
  if(dx*dx+dz*dz<.45)return "Mesma coluna";
  double a=Target.Bearing(dx,dz,Yaw)*180/Math.PI;
  if(North)return "Norte no topo";
  return Math.Abs(a)<5?"Em frente":Math.Abs(a)>=177?"Atrás":Math.Round(Math.Abs(a))+"° à "+(a<0?"esquerda":"direita");
 }
}
partial class Radar {
 internal FocusLock oreLock {get{return mining.Focus;}}
 internal bool Veins {get{return mining.Veins;}set{mining.Veins=value;}}
 internal int Priority {get{return mining.Priority;}set{mining.Priority=value;}}
 internal void VeinMode(bool active){
  Normal();mining.ClearFilter();Veins=active;
 }
 internal void ResetVeins(){mining.ResetVeins();}
 internal void MarkVein(string expected){
  if(!Veins||Discreet||!health.Fresh)return;
  var found=View().Aim;
  mining.MarkVein(expected,found==null?null:found.Key);
 }
 static readonly string[] symbols={"◆","⬢","■","○","▲","●","✚","★","■","◆"};
 void ShowMining(Deck v){
  MiningHit aim;
  var hits=mining.Observe(data,v.X,v.Y,v.Z,FocusLock.Now,out aim);
  foreach(var hit in hits){
   int k=hit.Kind;
   var name=Veins?labels[k]+" ≥"+hit.Count:labels[k];
   var signal=new Signal(name,hit.X,hit.Y,hit.Z,k==3?"C9CDD0":colors[k],Veins?"●":symbols[k]);
   signal.Key=hit.Key;signal.Rank=hit.Rank;
   if(hit==aim)v.Aim=signal;
   v.Add(signal);
  }
  if(Veins){
   v.Title="Veios · "+labels[Priority]+" primeiro";
   v.Empty=oreLock.Waiting?"Veio sem sinal · reconferindo":"Sem veios observados no filtro";
   v.Extra="≥ mínimo observado · até 64 veios · "+mining.Hidden+" ocultos";
  }else{
   if(filter>=0)v.Title="Foco · "+labels[filter];
   if(v.Aim!=null)v.Extra="Alvo fixado · Ctrl + K para recalcular";
   if(oreLock.Waiting)v.Empty="Alvo sem sinal · reconferindo";
   else if(Nearest(data,mining.Mask).Count==0&&Nearest(data).Count>0)v.Empty="Sem sinal no filtro";
  }
 }
 internal void StartPanel(System.Windows.Window host=null){
  AttachHost(host);ShowTray();soundTimer.Start();LoadSelection();
  if(Session.Replay){replay=Session.Play(line=>{var rows=new List<string[]>();if(line.Length>0)foreach(var r in line.Split('|'))rows.Add(r.Split(','));Sample(rows);});return;}
  StartReader();timer.Start();
 }
 internal ShortcutMap KeyMap {get{return shortcuts;}}
 internal void SaveKeys(char[] values){
  var next=new ShortcutMap(values);var old=shortcuts;
  UnregisterHotKeys();
  try{
   shortcuts=next;RegisterHotKeys();
   for(int i=1;i<=11;i++)if(!next.Available(i))throw new InvalidOperationException("Ctrl+Shift+"+next[i]+" já está em uso.");
   Places.Write(Path.Combine(prefsDir,"atalhos.txt"),next.Serialize());
  }catch{
   UnregisterHotKeys();shortcuts=old;RegisterHotKeys();throw;
  }
 }
 internal string[] OreLabels {get{return labels;}}
 internal void ApplyOres(int mask,System.Windows.Window owner=null){SelectOres(mask);SaveSelection(owner);Normal();}
 internal void Normal(){selectedDeath=null;NewDeath=false;if(route.Goal!=null)route.Stop();returnHome=showTrail=showSites=showDrops=recovery.active=manualView=false;}
 internal string BaseLabel {get{return trail.home==null?"Marcar base":"Limpar base";}}
 internal string AudioLabel {get{return pulse.Failed?"Erro no som do Warden · reconfigurar":pulse.Enabled?"Silenciar Warden":"Ativar som do Warden";}}
 internal bool HasManual {get{return recovery.target!=null;}}
 internal void Command(string cmd){
  switch(cmd){
   case "normal":Veins=false;Normal();break;
   case "history":Normal();showTrail=true;break;
   case "base":ToggleHomeNow();break;
   case "home":Normal();returnHome=trail.home!=null;break;
   case "endHome":returnHome=false;break;
   case "death":Normal();recovery.active=true;break;
   case "manual":Normal();manualView=recovery.active=true;break;
   case "mark":MarkRecovery();break;
   case "sites":Normal();showSites=true;break;
   case "next":NextSite();break;
   case "drops":Normal();showDrops=true;break;
   case "sound":ToggleSound();break;
   case "focus":Normal();NextFilter();break;
   case "temp":SetWorld(null);manualSession=true;break;
  }
 }
 internal int Generation {get{return generation;}}
 internal string[] Worlds {get{return Places.List(prefsDir);}}
 internal void Bind(string name,int token,bool import){
  if(import){
   string legacy;
   int dim=ReadLegacyDeathDimension(out legacy);
   new Places(prefsDir,name,dim).Import(legacy);return;
  }
  if(token!=generation||health.State!=Health.Live||!health.Fresh)throw new InvalidOperationException("Confirme o mundo novamente com leitura ao vivo.");
  var next=new Places(prefsDir,name,0);next.Create();SetWorld(next);manualSession=false;
 }
 internal Deck View(){
  if(health.Expire())ClearReading();
  var v=new Deck{Title=Discreet?"Exploração":"Minérios",State=health.State,Radius=40,Empty="Sem sinal em 40 m",Reason=health.Detail};
  var p=data.Find(r=>r[0]=="player");if(p==null)return v;
  var a=data.Find(r=>r[0]=="angles");
  v.HasPlayer=true;v.X=N(p[1]);v.Y=N(p[2]);v.Z=N(p[3]);v.North=a==null;v.Yaw=a==null?Math.PI:N(a[1])*Math.PI/180;
  var here=Trail.Block(p);
  if(showSites){
   v.Title="Baús e cidade";v.Radius=160;v.Empty="Nenhum baú carregado";
   v.Extra=chestCount+" baús  ·  "+(core==null?"Cidade sem confirmação":"Ardósia reforçada");
   foreach(var s in targets.OrderBy(t=>t==chosen?0:1)){
    var item=v.Block(s.pos,s.type=="trapped_chest"?"Baú armadilha":s.chest?"Baú":"Ardósia reforçada",
     sites.Exists(q=>q.type=="mob_spawner"&&q.Near(s,6))?"Gerador próximo":"");
    v.Add(item);if(s==chosen)v.Aim=item;
   }
   if(shrieker!=null)v.Extra+="   ·   Gritador "+shrieker.range.ToString("0")+" m";
   if(sensor!=null)v.Extra+="   ·   Sensor "+sensor.range.ToString("0")+" m";
  }else if(showDrops){
   v.Title="Itens no chão";v.Empty=drops.ready?"Sem itens carregados":"Aguardando índice de itens";
   if(drops.goal!=null){
    v.Aim=v.Block(drops.goal,"Grupo de itens",drops.best.Count+" pilhas em 5 m");v.Add(v.Aim);
    v.Extra=String.Join("   ",drops.best.GroupBy(i=>i.Label).Select(g=>g.Key+" ×"+g.Count()));
   }
  }else if(recovery.active&&selectedDeath!=null){
   v.Title="Resgate · histórico";
   v.Aim=v.Block(selectedDeath.At,selectedDeath.Label,DeathHint);v.Add(v.Aim);
   v.Extra=here.SequenceEqual(selectedDeath.At)?"Chegou ao ponto · itens não confirmados":(NewDeath?"Nova morte · mantido o destino · ":"")+DeathHint;
  }else if(recovery.active){
   v.Title=UsingCompass?"Última morte":"Retorno aos itens";v.Empty="Sem ponto salvo";
   var dest=UsingCompass?compass.point:manualView?recovery.target:null;
   if(dest!=null){
    var item=v.Block(dest,v.Title,UsingCompass?compass.World:recovery.stamp);
    if(UsingCompass&&(!compass.fresh||compass.dimension!=0)){
     v.Empty="Posição anterior · confirme o mundo";v.Extra=item.XYZ;
    }else{
     v.Add(item);v.Aim=item;
     var step=RescueStep(here);
     if(step!=null){v.Aim=v.Block(step,"Resgate · trilha");v.Add(v.Aim);}
     v.Extra=here.SequenceEqual(dest)?"Chegou ao ponto · confira os itens":(step==null?"Direção direta":"Via trilha")+" · tempo dos itens indeterminado";
    }
   }
   if(UsingCompass?compass.failed:recovery.failed)v.Extra="Falha ao salvar em disco";
  }else{
   if(Returning){
    v.Title="Voltar à base";
    var h=v.Block(trail.home,"Base",trail.ReturnHint(here));
    v.Add(h);v.Aim=h;
    var horizontal=Math.Sqrt(Math.Pow(h.X-v.X,2)+Math.Pow(h.Z-v.Z,2));
    v.Radius=Math.Max(40,Math.Ceiling(horizontal/20)*20);
    v.Arrived=here.SequenceEqual(trail.home);
    v.Extra=v.Arrived?"Você chegou à base":"Em linha reta · "+trail.ReturnHint(here);
   }else if(route.Goal!=null&&!showTrail){
    v.Title=route.Cursor>=0?"Trilha de volta":"Lugar marcado";v.Aim=v.Block(route.Goal,route.Label);v.Add(v.Aim);
    for(int i=route.Cursor-1;i>=0&&i>=route.Cursor-6;i--)v.Add(v.Block(route.Path[i],"Passo "+(i+1),"","96B7C6"),true,true);
   }else if(showTrail){
    v.History=true;v.Title="Histórico";v.Empty=trail.points.Count==0?"Nenhum ponto registrado":"Última posição registrada";v.Extra="Últimas posições · até 5 pontos da caminhada";
    int i=0;foreach(var b in trail.points.AsEnumerable().Reverse()){
     var s=v.Block(b,++i==1?"Recente":"Ponto "+i,"","59F3C5");s.Note=s.XYZ;v.Add(s);
    }
   }else if(Discreet){
    v.Empty="Sem spoiler · navegação e alertas";
   }else ShowMining(v);
   if(!Returning&&!showTrail&&trail.home!=null&&route.Goal==null){
    var h=v.Block(trail.home,"Base",trail.ReturnHint(here));
    v.Add(h,false,true);
    v.Extra=here.SequenceEqual(trail.home)?"Você chegou à base":"Base  ·  "+h.XYZ+"   ·   "+v.Turn(h)+"   ·   "+h.Distance.ToString("0.0")+" m";
   }
  }
  if(!Returning&&!showTrail&&!recovery.active&&!String.IsNullOrEmpty(route.Message))v.Extra=route.Message;
  if(selectedDeath==null&&recovery.active&&FlightStatus.StartsWith("Falha"))v.Extra=FlightStatus;
  if(HistoryError!="")v.Extra="Histórico não salvo · "+HistoryError;
  if(health.CoverageGap&&!Discreet&&!recovery.active&&!Returning&&!showTrail&&route.Goal==null){
   v.Empty="Terreno ainda incompleto ao redor";v.Extra="Leitura parcial · pode haver blocos não vistos";
  }
  if(SuspendedWorld!=null)v.Extra="Mundo "+SuspendedWorld+" suspenso · confirme para retomar";
  if(threat!=null)v.Dots.Add(new Signal("Warden",v.X+threat.dx,v.Y+threat.dy,v.Z+threat.dz,"FF6B6B","⚠"));
  return v;
 }
}
partial class Fauna {
 internal FocusLock animalLock {get{return state.Focus;}}
 internal string[] Species {get{return names;}}
 internal bool Checked(int i){return state.Checked(i);}
 internal int FocusIndex {get{return state.FocusIndex;}set{state.FocusIndex=value;}}
 internal void ApplySpecies(bool[] values){
  Directory.CreateDirectory(Path.GetDirectoryName(pref));
  Places.Write(pref+".v1",state.Serialize(values));
  for(int i=0;i<values.Length;i++)state.SetChecked(i,values[i]);
  FocusIndex=-1;
 }
 internal Deck View(){
  if(health.Expire()){state.Timeout(sinceStart.ElapsedMilliseconds);}
  var v=new Deck{Title=FocusIndex<0?"Fauna":"Busca · "+names[FocusIndex],State=health.State,Radius=96,Reason=health.Detail,
   Empty=FocusIndex>=0?"Procurando "+names[FocusIndex]+"…":!state.AnySelected?"Selecione as espécies":"Sem animais à vista"};
  if(frame==""||health.State!=Health.Live){animalLock.Reset();return v;}
  v.HasPlayer=true;v.X=state.X;v.Y=state.Y;v.Z=state.Z;v.Yaw=state.Yaw*Math.PI/180;
  var view=state.Observe(FocusLock.Now);
  var signals=new Dictionary<FaunaState.Spot,Signal>();
  foreach(var pt in view.Dots){
   int id=pt.Kind;
   var signal=new Signal(names[id],pt.X,pt.Y,pt.Z,paletteHex[id%paletteHex.Length]){Key=pt.Key};
   signals.Add(pt,signal);
   v.Add(signal,false);
  }
  if(view.Aim!=null)v.Aim=signals[view.Aim];
  foreach(var group in view.Groups){
   var s=signals[group.First()];s.Name+=" ×"+group.Count();v.Rows.Add(s);
  }
  if(v.Aim!=null)v.Extra="Alvo fixado · Ctrl + K para recalcular";
  if(view.Waiting){v.Empty="Animal sem sinal · reconferindo";return v;}
  var past=view.Past;
  if(past!=null){
   v.Aim=new Signal(names[FocusIndex],past.X,past.Y,past.Z,"FFC75B","○","Posição antiga"){Historic=true};
   v.Add(v.Aim);v.Extra="Última posição há "+(int)(DateTime.UtcNow-past.Seen).TotalSeconds+" s · pode ter mudado";
  }
  return v;
 }
}
