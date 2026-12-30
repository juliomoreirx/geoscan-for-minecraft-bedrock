using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using GeoScan.Core;

sealed class MicroHud : Window {
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr hwnd,int index,int value);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
 readonly TextBlock title=new TextBlock{FontWeight=FontWeights.Bold,FontSize=14,VerticalAlignment=VerticalAlignment.Center};
 readonly TextBlock details=new TextBlock{FontSize=14,VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White};
 readonly Border card;
 static SolidColorBrush Brush(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
 static readonly Brush mint=Brush("59F3C5"),warn=Brush("FFC75B"),danger=Brush("FF6B6B");
 public MicroHud(){
  Title="GeoScan · Micro HUD";
  WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
  Topmost=true;ShowActivated=false;ShowInTaskbar=false;Focusable=false;
  Background=Brushes.Transparent;Width=420;Height=44;
  var panel=new StackPanel{Orientation=Orientation.Horizontal};
  title.Margin=new Thickness(0,0,14,0);
  details.HorizontalAlignment=HorizontalAlignment.Right;
  panel.Children.Add(title);panel.Children.Add(details);
  card=new Border{CornerRadius=new CornerRadius(12),Background=Brush("0A171D"),BorderBrush=Brush("4A7482"),BorderThickness=new Thickness(1),Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(12,2,12,2),Child=panel}};
  Content=card;
  SourceInitialized+=(o,e)=>{
   var h=new WindowInteropHelper(this).Handle;
   SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080800A0);
  };
 }
 public void Place(int center,int y,int available=0){
  if(!IsVisible)Show();
  var h=new WindowInteropHelper(this).Handle;
  double scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
  if(available>0)Width=Math.Min(420,(available-8)/scale);
  SetWindowPos(h,new IntPtr(-1),center-(int)(Width*scale/2),y,0,0,0x11);
 }
 public void Display(string name,string hint,int level){
  System.Windows.Automation.AutomationProperties.SetName(card,name+" · "+hint);
  title.Text=name;details.Text=hint;title.Foreground=level==3?danger:level==2?warn:mint;
 }
 internal void Snapshot(string path){
  var size=new Size(Width,Height);card.Measure(size);card.Arrange(new Rect(size));card.UpdateLayout();
  var b=new System.Windows.Media.Imaging.RenderTargetBitmap(630,66,144,144,PixelFormats.Pbgra32);
  b.Render(card);
  var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
  enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b));
  using(var f=System.IO.File.Create(path))enc.Save(f);
 }
}
partial class Radar {
 internal Action<MicroHud> OtherTarget=null;
 internal Func<MicroHud,bool> RouteHud=null;
 internal bool HudBottom=false;
 MicroHud micro;
 void UpdateMicro(){
  if(micro==null)return;
  Box b;var h=game.MainWindowHandle;
  if(h==IntPtr.Zero||GetForegroundWindow()!=h||!GetWindowRect(h,out b)||b.r-b.l<430){
   if(micro.IsVisible)micro.Hide();return;
  }
  if(OtherTarget!=null&&health.Monitored&&threat==null)OtherTarget(micro);
  else ShowTarget(micro);
  micro.Place((b.l+b.r)/2,HudBottom?Math.Max(b.t+54,b.b-145):b.t+54,b.r-b.l);
#if PREVIEW
  if(health.Monitored&&micro.IsVisible){
   var hw=new WindowInteropHelper(micro).Handle;
   Box hb;
   if(GetWindowRect(hw,out hb)&&hb.l>=b.l&&hb.r<=b.r&&hb.t>=b.t&&hb.b<=b.b&&GetForegroundWindow()==h){
    var screen=System.Windows.Forms.Screen.FromHandle(h).Bounds;
    bool full=b.l<=screen.Left&&b.t<=screen.Top&&b.r>=screen.Right&&b.b>=screen.Bottom;
    string tag=(OtherTarget==null?"mineral":"fauna")+(full?"-full":"-window");
    var path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,tag);
    if(!System.IO.File.Exists(path+".png")){
     micro.Snapshot(path+".png");
     System.IO.File.WriteAllText(path+".txt","Game "+(b.r-b.l)+"x"+(b.b-b.t)+" Screen "+screen.Width+"x"+screen.Height+" HUD "+(hb.r-hb.l)+"x"+(hb.b-hb.t)+" foreground="+(GetForegroundWindow()==h));
    }
   }
  }
#endif
 }
 internal static void ShowDirection(MicroHud hud,string name,double distance,double dx,double dz,double y,double py,double yaw){
  double dy=Math.Floor(y)-Math.Floor(py);
  double turn=Target.Bearing(dx,dz,yaw*Math.PI/180)*180/Math.PI;
  string direction=dx*dx+dz*dz<.25?"Vertical":Math.Abs(turn)<5?"Frente":(turn>0?"↱ ":"↰ ")+Math.Round(Math.Abs(turn))+"°";
  hud.Display(name,distance.ToString("0.0")+" m     "+direction+"     Y "+Math.Floor(y)+"   "+(dy==0?"=":dy>0?"↑ "+dy:"↓ "+(-dy)),0);
 }
 internal void ShowTarget(MicroHud hud){
  if(!health.Monitored){hud.Display(health.State,"Warden não monitorado",2);return;}
  if(threat!=null){
   hud.Display("WARDEN",threat.range.ToString("0.0")+" m    "+threat.Direction+"    Y "+threat.y,threat.Level);return;
  }
  var pos=data.Find(v=>v[0]=="player");var yaw=data.Find(v=>v[0]=="angles");
  if(pos==null||yaw==null){hud.Display("Aguardando","Sem orientação",2);return;}
  if(RouteHud!=null&&RouteHud(hud))return;
  if(Discreet){hud.Display("Exploração","Sem spoiler   ·   Y "+Math.Floor(N(pos[2])),0);return;}
  var ores=Nearest(data,filter<0?selected:1<<filter);
  if(ores.Count==0){hud.Display("GEOSCAN","Sem sinal no filtro   ·   Y "+Math.Floor(N(pos[2])),0);return;}
  var ore=ores[0];int k=Array.FindIndex(keys,key=>ore[0].Contains(key));
  double dx=N(ore[1])+.5-N(pos[1]),dz=N(ore[3])+.5-N(pos[3]);
  ShowDirection(hud,"◆  "+labels[k],N(ore[4]),dx,dz,N(ore[2]),N(pos[2]),N(yaw[1]));
 }
}
