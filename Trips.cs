using GeoScan.Core;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

partial class Stash {
 internal FlightLog Flight;
 internal long LastReading;
 internal System.Collections.Generic.List<Visit> Rescue;
 internal Journey Route;
 internal DeathEntry Selected;
 internal bool Unassigned;
}
partial class Radar {
 partial void CaptureRoute(Stash s){
  s.Flight=flight;s.LastReading=lastReading;s.Rescue=rescuePath;s.Route=route.Snapshot();
  s.Selected=selectedDeath;s.Unassigned=unassignedSelection;
 }
 partial void RestoreRoute(Stash s){
  flight=s.Flight;lastReading=s.LastReading;rescuePath=s.Rescue;route.Restore(s.Route);
  selectedDeath=s.Selected;unassignedSelection=s.Unassigned;
  if(route.Recording||route.Cursor>=0)store=new RouteDb(places);
 }
 readonly Journey route=new Journey();
 RouteDb store;
 internal bool HasBase {get{return trail.home!=null;}}
 System.Collections.Generic.List<Visit> rescuePath;
 internal static int[] StepTowardDeath(System.Collections.Generic.List<Visit> path,int[] here,int[] target){
  if(path==null||target==null||here.SequenceEqual(target))return null;
  int i=path.Count-1;
  while(i>=0&&!path[i].At.SequenceEqual(target))i--;
  for(;i>0&&!path[i].Break&&Visit.Connected(path[i-1].At,path[i].At);i--){
   if(path[i-1].At.SequenceEqual(here))return path[i].At;
  }
  return null;
 }
 internal static System.Collections.Generic.List<Visit> RescuePath(System.Collections.Generic.List<Visit> snapshot,System.Collections.Generic.List<Visit> map){
  var result=new System.Collections.Generic.List<Visit>();
  if(snapshot.Count<2)return result;
  var end=snapshot.Last();
  var tip=snapshot[snapshot.Count-2];
  if(end.Time-tip.Time>750||!Visit.Connected(tip.At,end.At))return result;
  if(map!=null&&map.Count>0&&Visit.Connected(map.Last().At,end.At)){
   int start=map.FindLastIndex(p=>p.Break);
   result.AddRange(map.Skip(Math.Max(0,start)));
  }else result.AddRange(snapshot.Take(snapshot.Count-1));
  if(!result.Last().At.SequenceEqual(end.At))result.Add(new Visit{At=end.At,Time=end.Time});
  return result;
 }
 int[] RescueStep(int[] pos){
  if(!UsingCompass||!compass.fresh||compass.dimension!=0)return null;
  return StepTowardDeath(rescuePath,pos,compass.point);
 }
 internal bool PriorityRoute(){return recovery.active||Returning||showTrail||route.Goal!=null;}
 FlightLog flight=new FlightLog();
 long lastReading;
 internal string FlightStatus="";
 partial void ChangeRoute(){ResetHistory();ResetVeins();rescuePath=null;flight=new FlightLog();lastReading=0;FlightStatus="";route.Stop();if(store!=null){store.Dispose();store=null;}}
 partial void MoveRoute(int[] pos,bool death){
  RecordDeath(death);
  if(death)rescuePath=null;
  if(places!=null&&health.Fresh&&!Session.Replay){
   long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
   if(death&&compass.fresh&&compass.dimension==0){
    try{
     if(store==null)store=new RouteDb(places);
     var snapshot=flight.Freeze(lastReading==0?now:lastReading,compass.point);
     rescuePath=RescuePath(snapshot,route.Recording?store.Map():null);
     store.Capture(snapshot);
     FlightStatus="Registro salvo · caixa-preta";
    }catch(Exception ex){FlightStatus="Falha na caixa-preta · "+ex.Message;}
   }
   flight.Observe(pos,threat==null?null:new[]{threat.x,threat.y,threat.z},now);
   lastReading=now;
  }
  if(!route.Recording&&route.Goal==null)return;
  try{route.Record(store,pos,death);}catch(Exception ex){route.Stop("Trilha pausada · "+ex.Message);}
 }
 internal bool DrawRoute(MicroHud hud){
  if(showSites||showDrops)return false;
  if(recovery.active){
   var dest=selectedDeath!=null?selectedDeath.At:UsingCompass?compass.point:manualView?recovery.target:null;
   if(dest==null||selectedDeath==null&&UsingCompass&&(!compass.fresh||compass.dimension!=0)){
    hud.Display("Resgate","Sem destino confirmado",2);return true;
   }
   var pos=Here();var step=selectedDeath==null?RescueStep(pos):null;
   var goal=step??dest;
   var player=data.Find(r=>r[0]=="player");var angle=data.Find(r=>r[0]=="angles");
   double x=goal[0]+.5-N(player[1]),z=goal[2]+.5-N(player[3]),y=goal[1]-N(player[2]);
   if(pos.SequenceEqual(dest))hud.Display("Resgate","Chegou ao ponto · confira os itens",0);
   else ShowDirection(hud,selectedDeath!=null?(selectedDeath.Kind=="recovered"?"Recuperado":"Histórico"):step!=null?"Via trilha":UsingCompass?"Morte":"Manual",Math.Sqrt(x*x+y*y+z*z),x,z,goal[1],N(player[2]),N(angle[1]));
   return true;
  }
  if(showTrail){hud.Display("Histórico",trail.points.Count+" posições recentes",0);return true;}
  int[] b=Returning?trail.home:route.Goal;
  if(b==null&&!Discreet){
   var v=View();var nearest=v.Aim;
   if(nearest==null){hud.Display(Veins?"Veios":"Radar",v.Empty,0);return true;}
   ShowDirection(hud,nearest.Name,nearest.Distance,nearest.X-v.X,nearest.Z-v.Z,nearest.Y,v.Y,v.Yaw*180/Math.PI);
   return true;
  }
  if(b==null)return false;
  var p=data.Find(r=>r[0]=="player");var a=data.Find(r=>r[0]=="angles");
  if(p==null||a==null)return false;
  var dx=b[0]+.5-N(p[1]);var dy=b[1]-N(p[2]);var dz=b[2]+.5-N(p[3]);
  string label=Returning?"Base":route.Label;
  if(label.Length>15)label=label.Substring(0,14)+"…";
  if(Trail.Block(p).SequenceEqual(b))hud.Display(label,"Você chegou",0);
  else ShowDirection(hud,label,Math.Sqrt(dx*dx+dy*dy+dz*dz),dx,dz,b[1],N(p[2]),N(a[1]));
  return true;
 }
 internal RouteDb Storage(int token){
  if(token!=generation||places==null||health.State!=Health.Live||!health.Fresh)
   throw new InvalidOperationException("Confirme o perfil do mundo com leitura ao vivo.");
  return store??(store=new RouteDb(places));
 }
 internal int[] Here(){return Trail.Block(data.Find(r=>r[0]=="player"));}
 internal void RemovePin(int token,Pin p){
  var db=Storage(token);
  if(!db.List().Any(x=>x.Id==p.Id&&x.Name==p.Name&&x.At.SequenceEqual(p.At)))throw new InvalidOperationException("O lugar mudou. Abra a lista novamente.");
  db.Remove(p.Id);
  if(route.PinId==p.Id)route.Stop();
 }
 internal string ManualLabel {get{return HasManual?"X "+recovery.target[0]+"   Y "+recovery.target[1]+"   Z "+recovery.target[2]:"";}}
 internal void RemoveMark(int token,string type,string expected){
  if(token!=generation||!health.Fresh||health.State!=Health.Live)throw new InvalidOperationException("Confirme o mundo e o sinal antes de remover.");
  if(type=="map"){
   Storage(token).ClearMap();
  }else if(type=="incidents"){
   Storage(token).ClearIncidents();
  }else if(type=="trail"){
   Storage(token).ClearSteps();
   if(route.Recording||route.Cursor>=0)route.Stop();
  }else if(type=="manual"&&HasManual&&ManualLabel==expected){
   if(places!=null)Places.Write(places.Manual,"");
   recovery.target=null;recovery.stamp=null;recovery.manual=recovery.failed=false;
   if(manualView){manualView=false;recovery.active=false;}
  }else throw new InvalidOperationException("O ponto mudou. Abra Lugares novamente.");
 }
 internal void Travel(string action,int token,Pin pin=null){
  if(action=="stop"){route.Stop();Normal();return;}
  var db=Storage(token);
  switch(action){
   case "start":route.Start(db,Here());break;
   case "back":route.Back(db,Here());break;
   case "pin":route.Navigate(pin);break;
  }
  selectedDeath=null;returnHome=showTrail=showSites=showDrops=recovery.active=manualView=false;
 }
}
partial class Unified {
 void JourneyAction(string action,Pin pin=null){
  try{
   int token=radar.Generation;
   if(action=="start"&&radar.Storage(token).Read().Count!=0&&MessageBox.Show(this,"Substituir a trilha gravada neste perfil?","GeoScan",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   radar.Travel(action,token,pin);if(left.Visibility!=Visibility.Visible)Select(1);UseAnimals(false);
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"GeoScan");}
 }
 void Incidents(){
  int token=radar.Generation;
  try{
   var db=radar.Storage(token);
   var entries=db.Events();
   if(entries.Count==0){MessageBox.Show(this,"Sem morte nova confirmada neste perfil. A posição inicial da bússola não gera um evento.","GeoScan");return;}
   var panel=new StackPanel();var w=Dialog("Caixa-preta · "+radar.Profile,panel);
   var tip=Text("Até 60 s antes da confirmação. O círculo vermelho indica observação de Warden. A última posição branca é a morte. Repetições na mesma coordenada podem ser indistinguíveis.",muted,13);
   tip.TextWrapping=TextWrapping.Wrap;panel.Children.Add(tip);
   foreach(long key in entries){
    var stamp=DateTimeOffset.FromUnixTimeMilliseconds(key).LocalDateTime;
    panel.Children.Add(ActionButton(stamp.ToString("dd/MM/yyyy HH:mm:ss"),()=>{
     w.Close();try{MapDialog(radar.Storage(token).Incident(key));}catch(Exception ex){MessageBox.Show(this,ex.Message);}
    }));
   }
   w.ShowDialog();
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"GeoScan");}
 }
 void MapDialog(System.Collections.Generic.List<Visit> history){
  int token=radar.Generation;
  var panel=new StackPanel();var w=Dialog(history==null?"Mapa de trilhas · "+radar.Profile:"Caixa-preta · "+radar.Profile,panel,520);
  var layers=new ComboBox{FontSize=15,Margin=new Thickness(0,6,0,10)};
  AutomationProperties.SetName(layers,"Filtrar camada Y");
  var board=new Canvas{Width=450,Height=260,Background=surface,ClipToBounds=true};
  var desc=Text("",white,13);desc.TextWrapping=TextWrapping.Wrap;
  panel.Children.Add(Text("Norte ↑     Leste →     ·     Trajeto registrado",muted,13));
  panel.Children.Add(layers);panel.Children.Add(board);panel.Children.Add(desc);
  var readout=Text("",muted,13);panel.Children.Add(readout);
  try{
   var points=history??radar.Storage(token).Map();
   if(points.Count==0){MessageBox.Show(this,"Escolha Iniciar trilha na entrada para registrar seu caminho.","GeoScan");return;}
   var ys=points.Select(p=>p.At[1]).Distinct().OrderByDescending(y=>y).ToArray();
   layers.Items.Add("Todas as camadas");foreach(int y in ys)layers.Items.Add("Y "+y);
   layers.SelectionChanged+=delegate{
    if(layers.SelectedIndex<0)return;
    var visible=Visit.Layer(points,layers.SelectedIndex==0?(int?)null:ys[layers.SelectedIndex-1]);
    board.Children.Clear();readout.Text="";
    int minX=visible.Min(p=>p.At[0]),minZ=visible.Min(p=>p.At[2]);
    double dx=visible.Max(p=>p.At[0])-minX,dz=visible.Max(p=>p.At[2])-minZ;
    double scale=Math.Min(430/Math.Max(1,dx),240/Math.Max(1,dz));
    double x0=225-dx*scale/2,z0=130-dz*scale/2;
    var drawing=new System.Windows.Media.DrawingVisual();
    var pen=new System.Windows.Media.Pen(mint,2);var previous=new Point();
    using(var dc=drawing.RenderOpen()){
     foreach(var v in visible){
      var pt=new Point(x0+(v.At[0]-minX)*scale,z0+(v.At[2]-minZ)*scale);
      if(!v.Break)dc.DrawLine(pen,previous,pt);
      dc.DrawEllipse(v==visible.Last()?white:v.Break?warn:mint,null,pt,v.Break||v==visible.Last()?5:2,v.Break||v==visible.Last()?5:2);
      if(v.Danger!=null)dc.DrawEllipse(null,new System.Windows.Media.Pen(Ink("FF6B6B"),2),pt,8,8);
      previous=pt;
     }
    }
    var image=new System.Windows.Media.Imaging.RenderTargetBitmap(900,520,192,192,System.Windows.Media.PixelFormats.Pbgra32);
    image.Render(drawing);
    board.Children.Add(new Image{Source=image,Width=450,Height=260});
    desc.Text=visible.Count+" pontos · início amarelo · fim branco · linhas contínuas só entre blocos vizinhos.\nPrimeiro "+String.Join(", ",visible.First().At)+"   /   Último "+String.Join(", ",visible.Last().At);
    AutomationProperties.SetName(board,desc.Text);
    var slider=new Slider{Minimum=0,Maximum=visible.Count-1,TickFrequency=1,IsSnapToTickEnabled=true};
    AutomationProperties.SetName(slider,"Percorrer pontos da trilha");
    Action show=()=>{
     var v=visible[(int)slider.Value];
     readout.Text=(v.Time>0?new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(v.Time).ToLocalTime().ToString("dd/MM HH:mm:ss"):"Sem horário")+"   ·   XYZ "+String.Join(" ",v.At)+(v.Danger==null?"":"   ·   Warden "+String.Join(" ",v.Danger));
     if(board.Children.Count>1)board.Children.RemoveAt(1);
     var dot=new System.Windows.Shapes.Ellipse{Width=14,Height=14,Stroke=white,StrokeThickness=2};
     Canvas.SetLeft(dot,x0+(v.At[0]-minX)*scale-7);Canvas.SetTop(dot,z0+(v.At[2]-minZ)*scale-7);board.Children.Add(dot);
    };
    if(panel.Children[panel.Children.Count-1] is Slider)panel.Children.RemoveAt(panel.Children.Count-1);
    panel.Children.Add(slider);slider.ValueChanged+=delegate{show();};show();
   };
   layers.SelectedIndex=0;
   var guard=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
   guard.Tick+=delegate{if(token!=radar.Generation)w.Close();};
   w.Closed+=delegate{guard.Stop();};guard.Start();w.ShowDialog();
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"GeoScan");}
 }
 void ManagePins(){
  if(radar.Profile=="Temporário"){ProfileDialog(false);if(radar.Profile=="Temporário")return;}
  int token=radar.Generation;
  var panel=new StackPanel();var w=Dialog("Lugares · "+radar.Profile,panel,540);
  var field=Field("Nome do lugar");field.MaxLength=40;
  panel.Children.Add(Text("Digite um nome para salvar ou renomear um ponto",muted,13));panel.Children.Add(field);
  var err=Text("",warn,13);err.TextWrapping=TextWrapping.Wrap;
  var entries=new StackPanel();
  Action refresh=null;
  Action<Action> invoke=action=>{
   try{err.Text="";radar.Storage(token);action();if(w.IsVisible)refresh();}
   catch(Exception ex){err.Text=ex.Message;}
  };
  refresh=()=>{
   entries.Children.Clear();
   foreach(var point in radar.Storage(token).List()){
    var p=point;var line=new StackPanel{Margin=new Thickness(0,8,0,2)};
    var title=Text(p.Name,white,14);title.TextWrapping=TextWrapping.Wrap;title.ToolTip=p.Name;
    var buttons=new WrapPanel();
    var star=ActionButton(p.Favorite?"★":"☆",()=>invoke(()=>radar.Storage(token).Star(p.Id)));star.Foreground=warn;
    AutomationProperties.SetName(star,(p.Favorite?"Desfavoritar ":"Favoritar ")+p.Name);
    buttons.Children.Add(star);
    buttons.Children.Add(ActionButton("Ir",()=>invoke(()=>{w.Close();JourneyAction("pin",p);})));
    buttons.Children.Add(ActionButton("Renomear",()=>invoke(()=>radar.Storage(token).Rename(p.Id,field.Text))));
    buttons.Children.Add(ActionButton("Excluir",()=>{
     if(MessageBox.Show(w,"Excluir "+p.Name+"?","GeoScan",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
      invoke(()=>radar.RemovePin(token,p));
    }));
    foreach(Button action in buttons.Children)if(action!=star)AutomationProperties.SetName(action,action.Content+" · "+p.Name+" · "+String.Join(", ",p.At));
    line.Children.Add(title);line.Children.Add(buttons);
    entries.Children.Add(line);entries.Children.Add(Text("X "+p.At[0]+"    Y "+p.At[1]+"    Z "+p.At[2],muted,12));
   }
   if(entries.Children.Count==0)entries.Children.Add(Text("Nenhum lugar salvo neste perfil.",muted,14));
  };
  var add=ActionButton("Salvar posição atual",()=>invoke(()=>{radar.Storage(token).Add(field.Text,radar.Here());field.Clear();}));
  add.IsDefault=true;panel.Children.Add(add);panel.Children.Add(err);
  panel.Children.Add(new ScrollViewer{Content=entries,Height=290,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  panel.Children.Add(ActionButton("Fechar",w.Close));
  try{refresh();}catch(Exception ex){err.Text=ex.Message;}
  w.Loaded+=(s,e)=>field.Focus();w.ShowDialog();
 }
}
