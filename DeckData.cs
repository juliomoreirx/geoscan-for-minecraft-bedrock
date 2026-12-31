using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using GeoScan.Core;

// Hold identity only. Never use a previous observation for direction or distance.
sealed class FocusLock {
 string filter,held;
 long missing=-1;
 internal void Reset(){held=null;missing=-1;}
 internal bool Waiting {get{return missing>=0;}}
 internal Signal Pick(string current,List<Signal> options,long now){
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
sealed class Signal {
 public string Name,Color,Shape,Note,Key;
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
 internal readonly FocusLock oreLock=new FocusLock();
 internal bool Veins;
 internal int Priority;
 readonly HashSet<string> mined=new HashSet<string>();
 internal void VeinMode(bool active){
  Normal();filter=-1;Veins=active;
 }
 internal void ResetVeins(){mined.Clear();oreLock.Reset();}
 static string VeinAnchor(string[] r){return String.Join(",",r.Skip(1).Take(4));}
 internal void MarkVein(string expected){
  if(!Veins||Discreet||!health.Fresh)return;
  var found=View().Aim;
  if(found!=null&&found.Key==expected&&mined.Count<4096){mined.Add(expected);oreLock.Reset();}
 }
 internal void ShowVeins(Deck v){
  v.Title="Veios · "+labels[Priority]+" primeiro";
  v.Empty="Sem veios observados no filtro";
  var mask=filter<0?selected:1<<filter;
  var eligible=new List<Signal>();
  foreach(var r in data){
   if(r[0]!="vein"||mined.Contains(VeinAnchor(r)))continue;
   int i=int.Parse(r[1]);if((mask&(1<<i))==0)continue;
   var hit=new Signal(labels[i]+" ≥"+r[8],N(r[5])+.5,N(r[6]),N(r[7])+.5,i==3?"C9CDD0":colors[i]);
   hit.Key=VeinAnchor(r);
   hit.Distance=new Target(hit.Name,hit.X,hit.Y,hit.Z).Distance(v.X,v.Y,v.Z);
   if(hit.Distance>40)continue;
   hit.Rank=(i==Priority?1000000:0)+Math.Min(40,N(r[8]))*2-hit.Distance-2*Math.Abs(hit.Y-v.Y);
   eligible.Add(hit);
  }
  var ordered=eligible.OrderByDescending(o=>o.Rank).ToList();
  v.Aim=oreLock.Pick("vein/"+mask+"/"+Priority,ordered,FocusLock.Now);
  foreach(var hit in ordered.OrderByDescending(o=>o==v.Aim))v.Add(hit);
  if(oreLock.Waiting)v.Empty="Veio sem sinal · reconferindo";
  v.Extra="≥ mínimo observado · até 64 veios · "+mined.Count+" ocultos";
 }
 internal void StartPanel(){
  var handle=Handle;ShowTray();soundTimer.Start();LoadSelection();StartReader(0);timer.Start();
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
 internal void ApplyOres(int mask){SelectOres(mask);SaveSelection();Normal();}
 internal void Normal(){CancelResume();selectedDeath=null;NewDeath=false;if(route.Goal!=null)route.Stop();returnHome=showTrail=showSites=showDrops=recovery.active=manualView=false;}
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
   case "temp":CancelResume();SetWorld(null);manualSession=true;break;
  }
 }
 internal int Generation {get{return generation;}}
 internal string[] Worlds {get{return Places.List(prefsDir);}}
 internal void Bind(string name,int token,bool import){
  if(import){
   var legacy=Path.Combine(prefsDir,"ultima-morte.csv");
   var fields=File.ReadAllText(legacy).Trim().Split(',');int dim;
   if(fields.Length!=5||!int.TryParse(fields[4],out dim))throw new InvalidDataException("Morte antiga inválida.");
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
   }else if(Veins){
    ShowVeins(v);
   }else{
    string[] symbols={"◆","⬢","■","○","▲","●","✚","★","■","◆"};
    var mask=filter<0?selected:1<<filter;
    var result=Nearest(data,mask);
    var choices=new List<Signal>();
    foreach(var r in data.Where(row=>row[0]=="focus"||row[0].StartsWith("minecraft:"))){
     int j=r[0]=="focus"?2:1;
     int k=j==2?int.Parse(r[1]):Array.FindIndex(keys,key=>r[0].Contains(key));
     if(k<0||(mask&(1<<k))==0)continue;
     var hit=new Signal(labels[k],N(r[j])+.5,N(r[j+1]),N(r[j+2])+.5,k==3?"C9CDD0":colors[k],symbols[k]);
     hit.Key=k+"/"+r[j]+"/"+r[j+1]+"/"+r[j+2];
     hit.Distance=new Target(hit.Name,hit.X,hit.Y,hit.Z).Distance(v.X,v.Y,v.Z);
     if(hit.Distance<=40.01)choices.Add(hit);
    }
    var ordered=choices.OrderBy(h=>h.Distance).ToList();
    v.Aim=oreLock.Pick("ore/"+mask,ordered,FocusLock.Now);
    foreach(var hit in ordered.OrderByDescending(h=>h==v.Aim).GroupBy(h=>h.Name).Select(g=>g.First()))v.Add(hit);
    if(filter>=0)v.Title="Foco · "+labels[filter];
    if(v.Aim!=null)v.Extra="Alvo fixado · Ctrl + K para recalcular";
    if(oreLock.Waiting)v.Empty="Alvo sem sinal · reconferindo";
    else if(result.Count==0&&Nearest(data).Count>0)v.Empty="Sem sinal no filtro";
   }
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
 partial void ForgetAnimal(){animalLock.Reset();}
 internal readonly FocusLock animalLock=new FocusLock();
 internal void StartPanel(){var handle=Handle;StartReader();}
 internal string[] Species {get{return names;}}
 internal bool Checked(int i){return list.GetItemChecked(i);}
 internal int FocusIndex {get{return search.SelectedIndex-1;}set{search.SelectedIndex=value+1;}}
 internal void ApplySpecies(bool[] values){
  Places.Write(pref+".v1",FilterConfig.Write(ids.Where((id,i)=>values[i])));
  for(int i=0;i<values.Length;i++)list.SetItemChecked(i,values[i]);
  FocusIndex=-1;
 }
 internal Deck View(){
  if(health.Expire()){gate.Lost(sinceStart.ElapsedMilliseconds);frame="";}
  var v=new Deck{Title=FocusIndex<0?"Fauna":"Busca · "+names[FocusIndex],State=health.State,Radius=96,Reason=health.Detail,
   Empty=FocusIndex>=0?"Procurando "+names[FocusIndex]+"…":list.CheckedItems.Count==0?"Selecione as espécies":"Sem animais à vista"};
  if(frame==""||health.State!=Health.Live){animalLock.Reset();return v;}
  var records=frame.Split('|');var p=records[0].Split(',');
  v.HasPlayer=true;v.X=N(p[0]);v.Y=N(p[1]);v.Z=N(p[2]);v.Yaw=N(p[3])*Math.PI/180;
  foreach(string row in records.Skip(1)){
   var a=row.Split(',');int id=Array.IndexOf(ids,a[0]);
   if(id<0||(FocusIndex>=0?id!=FocusIndex:!Checked(id)))continue;
   var c=palette[id%palette.Length];
   v.Add(new Signal(names[id],N(a[1]),N(a[2]),N(a[3]),c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2")){Key=a[0]+"/"+a[4]},false);
  }
  var ordered=v.Dots.OrderBy(t=>t.Distance).ToList();
  string mode=FocusIndex>=0?"search/"+FocusIndex:"list/"+String.Join(",",list.CheckedIndices.Cast<int>());
  v.Aim=animalLock.Pick(mode,ordered,FocusLock.Now);
  foreach(var group in ordered.OrderByDescending(t=>t==v.Aim).GroupBy(t=>t.Name)){
   var s=group.First();s.Name+=" ×"+group.Count();v.Rows.Add(s);
  }
  if(v.Aim!=null)v.Extra="Alvo fixado · Ctrl + K para recalcular";
  if(animalLock.Waiting){v.Empty="Animal sem sinal · reconferindo";return v;}
  Spot past;
  if(v.Aim==null&&FocusIndex>=0&&memory.TryGetValue(FocusIndex,out past)){
   v.Aim=new Signal(names[FocusIndex],past.X,past.Y,past.Z,"FFC75B","○","Posição antiga"){Historic=true};
   v.Add(v.Aim);v.Extra="Última posição há "+(int)(DateTime.UtcNow-past.Seen).TotalSeconds+" s · pode ter mudado";
  }
  return v;
 }
}
