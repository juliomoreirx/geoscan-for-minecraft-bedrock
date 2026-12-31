using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using Forms=System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("GeoScan")]
[assembly:System.Reflection.AssemblyProduct("GeoScan")]
[assembly:System.Reflection.AssemblyDescription("Radar e navegação de expedições")]
[assembly:System.Reflection.AssemblyVersion("2.5.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("2.5.0.0")]

partial class Radar {
 internal static Radar Embed(Process game){
  var r=new Radar(game,0,0,0,true,true);
  r.embedded=true;r.TopMost=false;r.ShowInTaskbar=false;r.TopLevel=false;
  return r;
 }
 internal string StatusText {get{return health.State;}}
 internal bool HudOn {get{return micro!=null;}}
 internal void SwitchHud(){
  if(micro==null){micro=new MicroHud();UpdateMicro();}
  else{micro.Close();micro=null;}
 }

 internal string WarningText {get{
  if(!health.Monitored)return "Warden não monitorado";
  if(threat==null)return "Warden  ·  sem detecção";
  return "WARDEN   "+threat.range.ToString("0.0")+" m   ·   "+threat.Direction+"   Y "+threat.y;
 }}
 internal int WarningLevel {get{return threat==null?(health.Monitored?0:2):threat.Level;}}
 internal string Profile {get{return places==null?"Temporário":places.Name;}}
}
partial class Fauna {
 internal string StatusText {get{return health.State;}}
 internal void ShowAnimal(MicroHud hud){
  if(frame==""||health.State!=Health.Live||(DateTime.UtcNow-last).TotalMilliseconds>Health.TimeoutMs){
   hud.Display("FAUNA","Sem leitura atual",2);return;
  }
  var view=View();var target=view.Aim;
  if(target==null||target.Historic){hud.Display("Fauna",target==null?view.Empty:"Sem sinal atual",0);return;}
  Radar.ShowDirection(hud,target.Name,target.Distance,target.X-view.X,target.Z-view.Z,target.Y,view.Y,view.Yaw*180/Math.PI);
 }
}
partial class Unified : Window {
 internal static Brush Ink(string hex){
  if(SystemParameters.HighContrast){
   if(hex=="061216"||hex=="0A171D"||hex=="12262C")return SystemColors.WindowBrush;
   if(hex=="59F3C5")return SystemColors.WindowTextBrush;
   return SystemColors.WindowTextBrush;
  }
  if(cache==null)return (Brush)new BrushConverter().ConvertFromString("#"+hex);
  Brush b;if(!cache.TryGetValue(hex,out b)){b=(Brush)new BrushConverter().ConvertFromString("#"+hex);b.Freeze();cache.Add(hex,b);}return b;
 }
 internal static readonly Brush bg=Ink("0A171D"),surface=Ink("12262C"),mint=Ink("59F3C5"),muted=Ink("96B7C6"),white=Ink("F4FBF9"),warn=Ink("FFC75B");
 readonly Radar radar;
 readonly Fauna fauna;
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
 readonly Button[] tabs=new Button[3];
 readonly Button hud,source,profileButton;
 int previousAlert=-1;
 readonly TextBlock status,warning;
 readonly Border left,right;

 bool ending,animals;
 static TextBlock Text(string s,Brush color,int size){
  return new TextBlock{Text=s,Foreground=color,FontSize=size,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold};
 }
 static Button ActionButton(string text,Action action){
  var b=new Button{Content=text,Background=surface,Foreground=white,BorderThickness=new Thickness(0),Padding=new Thickness(10,5,10,5),Margin=new Thickness(2),FontSize=13,FontWeight=FontWeights.SemiBold,Cursor=System.Windows.Input.Cursors.Hand};
  var wrap=new FrameworkElementFactory(typeof(Border));
  wrap.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
  wrap.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
  wrap.SetValue(Border.BorderThicknessProperty,new Thickness(2));
  wrap.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
  b.BorderBrush=SystemParameters.HighContrast?white:Brushes.Transparent;
  wrap.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
  var content=new FrameworkElementFactory(typeof(ContentPresenter));
  content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
  var fit=new FrameworkElementFactory(typeof(Viewbox));fit.SetValue(Viewbox.StretchDirectionProperty,StretchDirection.DownOnly);fit.AppendChild(content);wrap.AppendChild(fit);b.Template=new ControlTemplate(typeof(Button)){VisualTree=wrap};
  Action style=()=>b.BorderBrush=b.IsKeyboardFocused?(SystemParameters.HighContrast?SystemColors.HighlightBrush:warn):b.IsMouseOver?mint:SystemParameters.HighContrast?white:Brushes.Transparent;
  b.IsKeyboardFocusedChanged+=delegate{style();};
  b.MouseEnter+=delegate{style();};b.MouseLeave+=delegate{style();};
  b.Click+=(o,e)=>action();
  return b;
 }
 readonly DeckView mines=new DeckView(), wildlife=new DeckView();
 readonly StackPanel panels;
 readonly System.Windows.Controls.Primitives.UniformGrid tools;
 void Select(int index){ArrangeMode(index,WorkWidth());}
 void ArrangeMode(int index,double available){
  panelMode=index;SyncActions();
  left.Visibility=index==2?Visibility.Collapsed:Visibility.Visible;
  right.Visibility=index==1?Visibility.Collapsed:Visibility.Visible;
  for(int i=0;i<3;i++){
   AutomationProperties.SetItemStatus(tabs[i],i==index?"Selecionado":"");
   AutomationProperties.SetAcceleratorKey(tabs[i],"Ctrl+"+(i+1));
   tabs[i].Background=i==index?mint:surface;tabs[i].Foreground=i==index?bg:white;
  }
  if(index!=0)UseAnimals(index==2);
  double factor=EffectiveScale(zoom,available);
  bool stacked=index==0&&available<982*factor;
  panels.Orientation=stacked?Orientation.Vertical:Orientation.Horizontal;
  tools.Rows=stacked||index==2?2:1;
  Width=(index==0&&!stacked?982:530)*factor;
  var root=Content as FrameworkElement;
  if(root!=null)root.LayoutTransform=factor==1?Transform.Identity:new ScaleTransform(factor,factor);
  if(IsLoaded){
   var screen=Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   double dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
   Left=Math.Max(screen.WorkingArea.Left/dpi,Math.Min(Left,screen.WorkingArea.Right/dpi-Width));
  }
 }
 readonly Button privacyFilter,homeAction,speciesButton,searchButton,resetButton;
 int panelMode,zoom=100;
 bool focusFauna;
 static int ReadZoom(){
  try{int n;return int.TryParse(File.ReadAllText(Preference("zoom")),out n)&&(n==125||n==150)?n:100;}
  catch(IOException){return 100;}catch(UnauthorizedAccessException){return 100;}
 }
 double WorkWidth(){
  if(!IsLoaded)return SystemParameters.WorkArea.Width;
  var area=Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
  return area.Width/PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
 }
 internal static double EffectiveScale(int requested,double available){return Math.Min(requested/100.0,Math.Max(.5,available/530));}
 void SetZoom(int percent){
  zoom=percent;Select(panelMode);
  try{Places.Write(Preference("zoom"),zoom.ToString());}
  catch(IOException){status.ToolTip="Zoom aplicado apenas nesta sessão.";}
  catch(UnauthorizedAccessException){status.ToolTip="Zoom aplicado apenas nesta sessão.";}
 }
 void JumpTarget(){
  Tick();
  if(panelMode==2||panelMode==0&&focusFauna){wildlife.FocusTarget();focusFauna=false;}
  else{mines.FocusTarget();focusFauna=true;}
 }
 void SyncActions(){
  privacyFilter.Visibility=panelMode==2||radar.Discreet?Visibility.Collapsed:Visibility.Visible;
  speciesButton.Visibility=searchButton.Visibility=panelMode==1?Visibility.Collapsed:Visibility.Visible;
  resetButton.Visibility=panelMode==1&&radar.Discreet?Visibility.Collapsed:Visibility.Visible;
  source.Visibility=panelMode==0?Visibility.Visible:Visibility.Collapsed;
 }
 void Recalculate(){
  if(panelMode!=2)radar.oreLock.Reset();
  if(panelMode!=1)fauna.animalLock.Reset();
  Tick();
 }
 void HomeAction(){
  if(radar.Returning){radar.Command("endHome");Tick();return;}
  if(!radar.HasBase){
   if(radar.StatusText!=Health.Live){MessageBox.Show(this,"Aguarde a leitura ao vivo para marcar a base.","GeoScan");return;}
   if(radar.Profile=="Temporário"&&MessageBox.Show(this,"A base temporária dura até perder o sinal. Para salvá-la, escolha um mundo em Lugares. Marcar só nesta sessão?","GeoScan",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(!radar.HasBase)radar.Command("base");
  }
  if(!radar.HasBase)return;
  radar.Command("home");UseAnimals(false);if(left.Visibility!=Visibility.Visible)Select(1);Tick();
 }
 bool ReadPrivacy(){
  try{return File.Exists(Preference("privado"))&&File.ReadAllText(Preference("privado"))!="0";}
  catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}
 }
 void SetPrivacy(bool on){
  radar.Privacy(on);
  if(source!=null){SyncActions();UseAnimals(animals);Tick();}
 }
 void TogglePrivacy(){
  bool next=!radar.Discreet;
  try{Places.Write(Preference("privado"),next?"1":"0");SetPrivacy(next);}
  catch(Exception ex){MessageBox.Show(this,ex.Message,"GeoScan");}
 }
 void UseAnimals(bool value){
  animals=value;
  radar.OtherTarget=animals?(Action<MicroHud>)(h=>{if(!radar.PriorityRoute()||!radar.DrawRoute(h))fauna.ShowAnimal(h);}):null;
  source.Content=animals?"Alvo · Fauna ⇄":radar.Discreet?"Navegação ⇄":"Alvo · Minério ⇄";
 }
 void Tick(){
  string home=radar.Returning?"Parar retorno":radar.HasBase?"Voltar à base":"Marcar base";
  if((string)homeAction.Content!=home){
   homeAction.Content=home;System.Windows.Automation.AutomationProperties.SetName(homeAction,home);
  }
  mines.Show(radar.View());wildlife.Show(fauna.View());
  hud.Content=radar.HudOn?"HUD ligado":"Ligar HUD";
  hud.Foreground=radar.HudOn?mint:white;
  status.Text="Radar · "+radar.StatusText+"     Fauna · "+fauna.StatusText;
  var suspendedWorld=radar.SuspendedWorld;
  var tip=suspendedWorld!=null?"Retomar "+suspendedWorld:radar.ProfileDisplay;
  if((string)profileButton.ToolTip!=tip){
   profileButton.ToolTip=tip;
   var label=radar.ProfileDisplay;
   var shown=suspendedWorld!=null?tip:label=="Temporário"?"Escolher mundo":label;
   profileButton.Content=shown.Length>18?shown.Substring(0,17)+"…":shown;
   profileButton.Foreground=suspendedWorld!=null?warn:white;
   AutomationProperties.SetName(profileButton,suspendedWorld!=null?"Retomar o mundo "+suspendedWorld:"Escolher mundo. Perfil atual "+label);
  }
  RefreshAlert();
 }
 void RefreshAlert(){
  warning.Text=radar.WarningText+(speechFailed?" · voz indisponível":"");VoiceTick();warning.Foreground=radar.WarningLevel==3?Ink("FF6B6B"):radar.WarningLevel==2?warn:radar.WarningLevel==1?Ink("6CB8FF"):muted;
  int level=warning.Text.StartsWith("WARDEN")?radar.WarningLevel:0;
  if(level!=previousAlert&&IsLoaded&&AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)){
   var peer=UIElementAutomationPeer.CreatePeerForElement(warning);
   if(peer!=null)peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
  }
  previousAlert=level;
 }
 static string LayoutPath(string name){
  var dir=Path.Combine(Session.DataRoot,"GeoScan","janela");
  return Path.Combine(dir,name+".txt");
 }
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out System.Drawing.Rectangle rect);
 internal static int Fit(int offset,int pixels,double dips,double scale){
  return Math.Max(0,Math.Min(offset,pixels-(int)Math.Ceiling(dips*scale)));
 }
 static string ScreenId(Forms.Screen s){return s.DeviceName.Replace("\\","").Replace(".","");}
 void SaveLayout(){
#if !PREVIEW
  try{
   var screen=Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   string key=ScreenId(screen);
   if(WindowState==WindowState.Minimized)return;
   System.Drawing.Rectangle bounds;
   if(!GetWindowRect(new System.Windows.Interop.WindowInteropHelper(this).Handle,out bounds))return;
   int x=bounds.Left-screen.WorkingArea.Left,y=bounds.Top-screen.WorkingArea.Top;
   Places.Write(LayoutPath(key),x+","+y);
   Places.Write(LayoutPath("ultimo"),key);
  }catch(IOException){}catch(UnauthorizedAccessException){}
#endif
 }
 void RestoreLayout(){
  try{
   if(!File.Exists(LayoutPath("ultimo")))return;
   string key=File.ReadAllText(LayoutPath("ultimo"));
   var screen=Array.Find(Forms.Screen.AllScreens,s=>ScreenId(s)==key);
   if(screen==null)return;
   var fields=File.ReadAllText(LayoutPath(key)).Split(',');
   int x,y;
   if(fields.Length!=2||!int.TryParse(fields[0],out x)||!int.TryParse(fields[1],out y))return;
   var area=screen.WorkingArea;
   var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
   // Place in physical pixels first, then use the destination window's scale.
   SetWindowPos(hwnd,IntPtr.Zero,area.Left,area.Top,0,0,0x15);
   Dispatcher.BeginInvoke(new Action(()=>{
    if(!IsLoaded)return;
    double scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
    Select(panelMode);
    MaxHeight=area.Height/scale;
    SetWindowPos(hwnd,IntPtr.Zero,area.Left+Fit(x,area.Width,Width,scale),area.Top+Fit(y,area.Height,ActualHeight,scale),0,0,0x15);
   }),DispatcherPriority.Loaded);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 Unified(Process game){
  ShowActivated=false;
  radar=Radar.Embed(game);
  fauna=new Fauna{embedded=true,TopLevel=false,ShowInTaskbar=false};
  Title=Session.Portable?"GeoScan 2.5.0 · Portátil":"GeoScan 2.5.0";WindowStartupLocation=WindowStartupLocation.CenterScreen;
  ResizeMode=ResizeMode.CanMinimize;SizeToContent=SizeToContent.Height;
  Background=Ink("061216");FontFamily=new FontFamily("Segoe UI");
  var root=new StackPanel{Margin=new Thickness(10)};
  var header=new DockPanel{Margin=new Thickness(7,4,7,10)};
  var nav=new StackPanel{Orientation=Orientation.Horizontal};
  string[] names={"Ambos","Radar","Fauna"};
  for(int i=0;i<3;i++){int id=i;tabs[i]=ActionButton(names[i],()=>Select(id));nav.Children.Add(tabs[i]);}
  var menu=ActionButton("Menu  Ctrl+K",()=>Commands());
  menu.Margin=new Thickness(10,2,2,2);
  AutomationProperties.SetAcceleratorKey(menu,"Ctrl+K");nav.Children.Add(menu);
  DockPanel.SetDock(nav,Dock.Right);header.Children.Add(nav);
  var brand=new StackPanel{Orientation=Orientation.Horizontal};
  using(var stream=typeof(Unified).Assembly.GetManifestResourceStream("GeoScan.ico")){
   if(stream!=null){
    var icons=new System.Windows.Media.Imaging.IconBitmapDecoder(stream,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
    Icon=icons.Frames[icons.Frames.Count-1];
    brand.Children.Add(new Image{Source=Icon,Width=27,Height=27,Margin=new Thickness(0,0,9,0)});
   }
  }
  brand.Children.Add(Text("GeoScan",white,21));brand.Children.Add(Text("   2.5.0",mint,12));
  header.Children.Add(brand);
  panels=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  left=mines.Card;right=wildlife.Card;
  panels.Children.Add(left);panels.Children.Add(right);root.Children.Add(panels);
  var bottom=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new Thickness(5,3,5,0)};
  tools=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new Thickness(5,3,5,0)};
  privacyFilter=ActionButton("Minérios",()=>Filters(false));tools.Children.Add(privacyFilter);
  SetPrivacy(ReadPrivacy());
  speciesButton=ActionButton("Espécies",()=>Filters(true));tools.Children.Add(speciesButton);
  searchButton=ActionButton("Buscar",SearchAnimal);tools.Children.Add(searchButton);
  resetButton=ActionButton("Recalcular",Recalculate);tools.Children.Add(resetButton);
  resetButton.ToolTip="Escolher novamente o alvo mais próximo";
  AutomationProperties.SetName(resetButton,"Recalcular alvo mais próximo");
  homeAction=ActionButton("",HomeAction);tools.Children.Add(homeAction);
  tools.Children.Add(ActionButton("Mortes",DeathPicker));
  tools.Children.Add(ActionButton("Lugares",()=>Commands("Lugares")));

  var links=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new Thickness(5,4,5,0)};
  foreach(var link in new[]{ActionButton("Guia rápido",Guide),ActionButton("Diagnóstico",Diagnostics),ActionButton("Acessibilidade",Accessibility)}){
   link.Background=bg;link.Foreground=muted;links.Children.Add(link);
  }
  root.Children.Add(tools);
  var utility=bottom;
  profileButton=ActionButton("",()=>{if(radar.SuspendedWorld!=null)ResumeWorld();else ProfileDialog(false);});utility.Children.Add(profileButton);


  radar.RouteHud=radar.DrawRoute;
  radar.UiFilters=()=>Filters(false);
  radar.UiCommands=()=>Commands();
  try{radar.HudBottom=File.Exists(Preference("hud-pos"))&&File.ReadAllText(Preference("hud-pos")).Trim()=="bottom";}catch(IOException){}catch(UnauthorizedAccessException){}
  PreviewKeyDown+=(o,e)=>{
   if(e.Key==Key.F6&&Keyboard.Modifiers==ModifierKeys.None){JumpTarget();e.Handled=true;return;}
   if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(e.Key==Key.OemPlus||e.Key==Key.Add){SetZoom(Math.Min(150,zoom+25));e.Handled=true;return;}
   if(e.Key==Key.OemMinus||e.Key==Key.Subtract){SetZoom(Math.Max(100,zoom-25));e.Handled=true;return;}
   if(e.Key==Key.D0){SetZoom(100);e.Handled=true;return;}
   if(e.Key==Key.J)Diagnostics();
   else if(e.Key==Key.K)Commands();
   else if(e.Key==Key.D1||e.Key==Key.D2||e.Key==Key.D3)Select((int)e.Key-(int)Key.D1);
   else return;
   e.Handled=true;
  };

  source=ActionButton("",()=>UseAnimals(!animals));bottom.Children.Add(source);
  hud=ActionButton("",radar.SwitchHud);bottom.Children.Add(hud);
  Button pin=null;pin=ActionButton("Fixar",()=>{Topmost=!Topmost;pin.Content=Topmost?"Soltar":"Fixar";});bottom.Children.Add(pin);
  root.Children.Add(bottom);root.Children.Add(links);
  var info=new DockPanel{Margin=new Thickness(10,4,10,4)};
  warning=Text("",muted,13);AutomationProperties.SetLiveSetting(warning,AutomationLiveSetting.Assertive);DockPanel.SetDock(warning,Dock.Right);info.Children.Add(warning);
  status=Text("",muted,12);info.Children.Add(status);
  var shell=new DockPanel();DockPanel.SetDock(header,Dock.Top);shell.Children.Add(header);
  var strip=Box(info,surface,3);strip.Margin=new Thickness(12,0,12,0);DockPanel.SetDock(strip,Dock.Top);shell.Children.Add(strip);
  radar.Stereo=OptedIn("estereo");
  radar.AlertChanged=RefreshAlert;
  shell.Children.Add(new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false});
  MaxHeight=SystemParameters.WorkArea.Height;
  DpiChanged+=delegate{
   Dispatcher.BeginInvoke(new Action(()=>{
    if(!IsLoaded)return;
    var area=Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
    var dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
    MaxHeight=area.Height/dpi;Select(panelMode);
   }));
  };
  Content=shell;zoom=ReadZoom();UseAnimals(false);Select(WorkWidth()<982*zoom/100.0?1:0);Tick();
  Loaded+=(o,e)=>{Select(panelMode);if(OptedIn("voz"))StartVoice();radar.StartPanel();fauna.StartPanel();RestoreLayout();timer.Start();
   if(!File.Exists(Preference("inicio-v1")))Dispatcher.BeginInvoke(new Action(Guide));
#if PREVIEW
   radar.SwitchHud();
#endif
  };
  timer.Tick+=(o,e)=>Tick();
  radar.FormClosed+=(o,e)=>{if(!ending){ending=true;Dispatcher.BeginInvoke(new Action(Close));}};
  Closing+=(o,e)=>{
   if(!ending&&MessageBox.Show(this,"Encerrar o GeoScan? O Minecraft continuará aberto.","GeoScan",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}
   StopVoice();SaveLayout();ending=true;timer.Stop();if(!radar.IsDisposed)radar.Close();fauna.Close();
  };
 }
 [STAThread]static void Main(){
  AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
  using(var mutex=new System.Threading.Mutex(false,"Local\\GeoScanUnified")){
   try{if(!mutex.WaitOne(0)){MessageBox.Show("O GeoScan já está aberto. Para trocar de versão, encerre apenas o painel anterior e abra esta versão novamente.","GeoScan 2.5.0");return;}}catch(System.Threading.AbandonedMutexException){}
   if(!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GeoScanEngine.exe"))){
    MessageBox.Show("Extraia o ZIP inteiro e mantenha GeoScanEngine.exe junto do GeoScan.");return;
   }
   if(Process.GetProcessesByName("GeoScanFauna").Length>0||Process.GetProcessesByName("GeoScan").Length>1){
    MessageBox.Show("Encerre os painéis antigos antes de abrir a janela unificada.");return;
   }
   Environment.SetEnvironmentVariable("GEOSCAN_LEGACY",null);
   Forms.Application.EnableVisualStyles();
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   app.Startup+=delegate{WaitForGame(app);};
   app.Run();
  }
 }
 static Process FindGame(){
  var games=Process.GetProcessesByName("Minecraft.Windows");
  return games.Length==1?games[0]:null;
 }
 static void Open(Application app,Process game){
  var panel=new Unified(game);
  // Game closed: go back to waiting. Panel closed by the player: exit.
  panel.Closed+=delegate{if(game.HasExited)WaitForGame(app);else app.Shutdown();};
  panel.Show();
 }
 static void WaitForGame(Application app){
  var game=FindGame();if(game!=null){Open(app,game);return;}
  var box=new StackPanel{Margin=new Thickness(22)};
  box.Children.Add(Text("Aguardando o Minecraft",mint,19));
  var note=Text("Abra o jogo. O painel aparece sozinho. O Warden não está sendo monitorado.",white,13);
  note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,10,0,14);box.Children.Add(note);
  var waiting=new Window{Title="GeoScan",Content=box,Width=360,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.CanMinimize,
   Background=bg,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowActivated=false};
  box.Children.Add(ActionButton("Sair",waiting.Close));
  bool found=false;
  var poll=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  poll.Tick+=delegate{
   var next=FindGame();if(next==null)return;
   found=true;poll.Stop();waiting.Close();Open(app,next);
  };
  waiting.Closed+=delegate{poll.Stop();if(!found)app.Shutdown();};
  waiting.Show();poll.Start();
 }
}
