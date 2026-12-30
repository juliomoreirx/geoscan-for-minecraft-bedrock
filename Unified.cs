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
[assembly:System.Reflection.AssemblyVersion("2.1.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("2.1.0.0")]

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
  var records=frame.Split('|');var p=records[0].Split(',');
  double x=N(p[0]),y=N(p[1]),z=N(p[2]),yaw=N(p[3]);
  double best=double.MaxValue;Spot target=null;
  int focus=search.SelectedIndex-1;
  for(int i=1;i<records.Length;i++){
   var a=records[i].Split(',');int id=Array.IndexOf(ids,a[0]);
   if(id<0||(focus>=0?id!=focus:!list.GetItemChecked(id)))continue;
   var pt=new Spot{Kind=id,X=N(a[1]),Y=N(a[2]),Z=N(a[3])};
   var d=pt.Distance(x,y,z);if(d<best){best=d;target=pt;}
  }
  if(target==null){hud.Display(focus<0?"Fauna":names[focus],"Sem sinal no filtro",0);return;}
  Radar.ShowDirection(hud,"●  "+names[target.Kind],best,target.X-x,target.Z-z,target.Y,y,yaw);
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
  wrap.AppendChild(content);b.Template=new ControlTemplate(typeof(Button)){VisualTree=wrap};
  Action style=()=>b.BorderBrush=b.IsKeyboardFocused?(SystemParameters.HighContrast?SystemColors.HighlightBrush:warn):b.IsMouseOver?mint:SystemParameters.HighContrast?white:Brushes.Transparent;
  b.IsKeyboardFocusedChanged+=delegate{style();};
  b.MouseEnter+=delegate{style();};b.MouseLeave+=delegate{style();};
  b.Click+=(o,e)=>action();
  return b;
 }
 readonly DeckView mines=new DeckView(), wildlife=new DeckView();
 void Select(int index){
  left.Visibility=index==2?Visibility.Collapsed:Visibility.Visible;
  right.Visibility=index==1?Visibility.Collapsed:Visibility.Visible;
  for(int i=0;i<3;i++){
   tabs[i].Background=i==index?mint:surface;tabs[i].Foreground=i==index?bg:white;
  }
  if(index!=0)UseAnimals(index==2);
  if(index==0&&IsLoaded){
   var current=Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
   if(current.WorkingArea.Width<982*scale){
    Select(animals?2:1);return;
   }
  }
  Width=index==0?982:530;
  if(IsLoaded){
   var screen=Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   double dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
   Left=Math.Max(screen.WorkingArea.Left/dpi,Math.Min(Left,screen.WorkingArea.Right/dpi-Width));
  }
 }
 readonly Button privacyFilter,homeAction;
 void HomeAction(){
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
  radar.Privacy(on);privacyFilter.Visibility=on?Visibility.Collapsed:Visibility.Visible;
  if(source!=null){UseAnimals(animals);Tick();}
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
  string home=radar.HasBase?"Voltar à base":"Marcar base";
  if((string)homeAction.Content!=home){
   homeAction.Content=home;System.Windows.Automation.AutomationProperties.SetName(homeAction,home);
  }
  mines.Show(radar.View());wildlife.Show(fauna.View());
  hud.Content=radar.HudOn?"HUD ligado":"Ligar HUD";
  hud.Foreground=radar.HudOn?mint:white;
  status.Text="Radar · "+radar.StatusText+"     Fauna · "+fauna.StatusText;
  if((string)profileButton.ToolTip!=radar.Profile){
   profileButton.ToolTip=radar.Profile;
   var label=radar.Profile;
   profileButton.Content=label=="Temporário"?"Escolher mundo":label.Length>15?label.Substring(0,14)+"…":label;
   AutomationProperties.SetName(profileButton,"Escolher mundo. Perfil atual "+label);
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
    if(Width*scale>area.Width)Select(1);
    MaxHeight=area.Height/scale;
    SetWindowPos(hwnd,IntPtr.Zero,area.Left+Fit(x,area.Width,Width,scale),area.Top+Fit(y,area.Height,ActualHeight,scale),0,0,0x15);
   }),DispatcherPriority.Loaded);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 Unified(Process game){
  ShowActivated=false;
  radar=Radar.Embed(game);
  fauna=new Fauna{embedded=true,TopLevel=false,ShowInTaskbar=false};
  Title=Session.Portable?"GeoScan 2.1 · Portátil":"GeoScan 2.1";WindowStartupLocation=WindowStartupLocation.CenterScreen;
  ResizeMode=ResizeMode.CanMinimize;SizeToContent=SizeToContent.Height;
  Background=Ink("061216");FontFamily=new FontFamily("Segoe UI");
  var root=new StackPanel{Margin=new Thickness(10)};
  var header=new DockPanel{Margin=new Thickness(7,4,7,10)};
  var nav=new StackPanel{Orientation=Orientation.Horizontal};
  string[] names={"Ambos","Radar","Fauna"};
  for(int i=0;i<3;i++){int id=i;tabs[i]=ActionButton(names[i],()=>Select(id));nav.Children.Add(tabs[i]);}
  DockPanel.SetDock(nav,Dock.Right);header.Children.Add(nav);
  var brand=new StackPanel{Orientation=Orientation.Horizontal};
  using(var stream=typeof(Unified).Assembly.GetManifestResourceStream("GeoScan.ico")){
   if(stream!=null){
    var icons=new System.Windows.Media.Imaging.IconBitmapDecoder(stream,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
    Icon=icons.Frames[icons.Frames.Count-1];
    brand.Children.Add(new Image{Source=Icon,Width=27,Height=27,Margin=new Thickness(0,0,9,0)});
   }
  }
  brand.Children.Add(Text("GeoScan",white,21));brand.Children.Add(Text("   2.1",mint,12));
  header.Children.Add(brand);
  var panels=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  left=mines.Card;right=wildlife.Card;
  panels.Children.Add(left);panels.Children.Add(right);root.Children.Add(panels);
  var bottom=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,4,0,4)};
  var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
  privacyFilter=ActionButton("Minérios",()=>Filters(false));tools.Children.Add(privacyFilter);
  SetPrivacy(ReadPrivacy());
  tools.Children.Add(ActionButton("Espécies",()=>Filters(true)));
  tools.Children.Add(ActionButton("Buscar",SearchAnimal));
  homeAction=ActionButton("",HomeAction);tools.Children.Add(homeAction);
  tools.Children.Add(ActionButton("Lugares",()=>Commands("Lugares")));
  tools.Children.Add(ActionButton("Menu  Ctrl+K",()=>Commands()));
  var help=ActionButton("?",Guide);System.Windows.Automation.AutomationProperties.SetName(help,"Guia rápido");tools.Children.Add(help);
  root.Children.Add(tools);
  var utility=bottom;
  profileButton=ActionButton("",()=>ProfileDialog(false));utility.Children.Add(profileButton);
  utility.Children.Add(ActionButton("Diagnóstico",Diagnostics));
  utility.Children.Add(ActionButton("Acessibilidade",Accessibility));

  radar.RouteHud=radar.DrawRoute;
  radar.UiFilters=()=>Filters(false);
  radar.UiCommands=()=>Commands();
  try{radar.HudBottom=File.Exists(Preference("hud-pos"))&&File.ReadAllText(Preference("hud-pos")).Trim()=="bottom";}catch(IOException){}catch(UnauthorizedAccessException){}
  PreviewKeyDown+=(o,e)=>{if(e.Key==Key.J&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Diagnostics();}else if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Commands();}};

  source=ActionButton("",()=>UseAnimals(!animals));bottom.Children.Add(source);
  hud=ActionButton("",radar.SwitchHud);bottom.Children.Add(hud);
  Button pin=null;pin=ActionButton("Fixar",()=>{Topmost=!Topmost;pin.Content=Topmost?"Soltar":"Fixar";});bottom.Children.Add(pin);
  root.Children.Add(bottom);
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
    MaxHeight=area.Height/dpi;if(Width*dpi>area.Width)Select(animals?2:1);
   }));
  };
  Content=shell;UseAnimals(false);Select(SystemParameters.WorkArea.Width<982?1:0);Tick();
  Loaded+=(o,e)=>{if(OptedIn("voz"))StartVoice();radar.StartPanel();fauna.StartPanel();RestoreLayout();timer.Start();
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
   try{if(!mutex.WaitOne(0))return;}catch(System.Threading.AbandonedMutexException){}
   if(!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GeoScanEngine.exe"))){
    MessageBox.Show("Extraia o ZIP inteiro e mantenha GeoScanEngine.exe junto do GeoScan.");return;
   }
   var games=Process.GetProcessesByName("Minecraft.Windows");
   if(games.Length!=1){MessageBox.Show("Abra o Minecraft antes do GeoScan.");return;}
   if(Process.GetProcessesByName("GeoScanFauna").Length>0||Process.GetProcessesByName("GeoScan").Length>1){
    MessageBox.Show("Encerre os painéis antigos antes de abrir a janela unificada.");return;
   }
   Environment.SetEnvironmentVariable("GEOSCAN_LEGACY",null);
   Forms.Application.EnableVisualStyles();
   new Application().Run(new Unified(games[0]));
  }
 }
}
