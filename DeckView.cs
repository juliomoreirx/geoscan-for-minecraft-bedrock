using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Linq;
using GeoScan.Core;

sealed class ScopeView:FrameworkElement {
 internal Deck Data;
 protected override void OnRender(DrawingContext g){
  if(Data==null)return;
  var v=Data;
  var pen=new Pen(Unified.Ink("4A7482"),1);
  Point center=new Point(94,94);
  foreach(int r in new[]{28,56,84})g.DrawEllipse(null,pen,center,r,r);
  g.DrawLine(pen,new Point(10,94),new Point(178,94));g.DrawLine(pen,new Point(94,10),new Point(94,178));
  for(int n=0;n<36;n++){
   double a=n*Math.PI/18;
   g.DrawLine(pen,new Point(94+84*Math.Cos(a),94+84*Math.Sin(a)),new Point(94+88*Math.Cos(a),94+88*Math.Sin(a)));
  }
  if(!v.HasPlayer)return;
  foreach(var item in v.Dots){
   double dx=item.X-v.X,dz=item.Z-v.Z;
   double t=Target.Bearing(dx,dz,v.Yaw);
   double dist=Math.Sqrt(dx*dx+dz*dz);
   double r=80*Math.Min(1,Math.Sqrt(dist/v.Radius));
   var point=new Point(94+r*Math.Sin(t),94-r*Math.Cos(t));
   var color=Unified.Ink(item.Color);
   if(item==v.Aim){
    g.DrawEllipse(null,new Pen(color,1),point,9,9);
    g.PushTransform(new RotateTransform(t*180/Math.PI,94,94));
    g.DrawGeometry(color,null,Geometry.Parse("M94,0 L88,11 L94,8 L100,11 Z"));g.Pop();
   }
   var glyph=new FormattedText(item.Shape,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Symbol"),15,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);
   g.DrawText(glyph,new Point(point.X-glyph.Width/2,point.Y-glyph.Height/2));
  }
  g.DrawGeometry(Unified.mint,null,Geometry.Parse("M94,85 L87,102 L94,98 L101,102 Z"));
 }
}
partial class Unified {
 static readonly System.Collections.Generic.Dictionary<string,Brush> cache=new System.Collections.Generic.Dictionary<string,Brush>();
 static Border Box(UIElement content,Brush fill,int pad){
  return new Border{Child=content,Background=fill,Padding=new Thickness(pad),CornerRadius=new CornerRadius(12)};
 }
 internal static void RenderTest(Deck data,string name){
  var view=new DeckView();view.Show(data);var card=view.Card;
  var size=new Size(468,410);
  card.Measure(size);card.Arrange(new Rect(size));card.UpdateLayout();
  foreach(int dpi in new[]{96,144}){
   var b=new System.Windows.Media.Imaging.RenderTargetBitmap((int)(size.Width*dpi/96),(int)(size.Height*dpi/96),dpi,dpi,PixelFormats.Pbgra32);
   b.Render(card);var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
   enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b));
   using(var f=System.IO.File.Create("build/deck-"+name+dpi+".png"))enc.Save(f);
  }
 }
 sealed class DeckView {
  internal readonly Border Card;
  readonly TextBlock title=Text("",white,19),layer=Text("",mint,13),details=Text("",muted,12),target=Text("",mint,16),direction=Text("",white,14),extra=Text("",muted,12),coords=Text("",muted,12),scale=Text("",muted,11);
  readonly ScopeView scope=new ScopeView{Width=188,Height=188};
  readonly Grid columns;
  readonly StackPanel rows=new StackPanel();
  string previous="";
  internal void FocusTarget(){target.Focus();target.BringIntoView();}
  internal string Description {get{return AutomationProperties.GetName(target);}}
  internal DeckView(){
   target.Focusable=true;System.Windows.Input.KeyboardNavigation.SetIsTabStop(target,true);
   target.GotKeyboardFocus+=delegate{target.Background=mint;target.Foreground=bg;};
   target.LostKeyboardFocus+=delegate{target.Background=null;target.Foreground=mint;};
   var panel=new StackPanel();Card=Box(panel,bg,15);Card.Width=459;Card.Margin=new Thickness(4);
   var header=new DockPanel();DockPanel.SetDock(layer,Dock.Right);header.Children.Add(layer);header.Children.Add(title);panel.Children.Add(header);
   var body=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,10)};
   var plot=new StackPanel();plot.Children.Add(scope);scale.HorizontalAlignment=HorizontalAlignment.Center;plot.Children.Add(scale);body.Children.Add(plot);
   var list=new StackPanel{Width=232,Margin=new Thickness(9,0,0,0)};
   columns=Row("Alvo","Dist.","Camada",muted,11);list.Children.Add(columns);
   list.Children.Add(new ScrollViewer{Content=rows,Height=185,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
   body.Children.Add(list);panel.Children.Add(body);
   var info=new StackPanel();
   var first=new DockPanel();DockPanel.SetDock(direction,Dock.Right);first.Children.Add(direction);first.Children.Add(target);
   info.Children.Add(first);coords.Margin=new Thickness(0,5,0,0);info.Children.Add(coords);
   foreach(var t in new[]{title,target,coords,extra,details})t.TextTrimming=TextTrimming.CharacterEllipsis;
   panel.Children.Add(Box(info,surface,12));
   extra.Margin=new Thickness(0,10,0,3);panel.Children.Add(extra);panel.Children.Add(details);
  }
  static Grid Row(string label,string d,string y,Brush hue,int size){
   var grid=new Grid{Height=23};
   foreach(int w in new[]{103,61,50})grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w)});
   int n=0;
   foreach(var s in new[]{label,d,y}){
    var t=Text(s,n==0?hue:n==1?white:muted,size);t.TextTrimming=TextTrimming.CharacterEllipsis;t.ToolTip=s;
    Grid.SetColumn(t,n++);grid.Children.Add(t);
   }
   return grid;
  }
  internal void Show(Deck v){
   string key=(v.Aim==null?"":v.Aim.Name+v.Aim.Note)+v.Title+v.State+v.Empty+v.Extra+v.Reason+"|"+v.X+"|"+v.Y+"|"+v.Z+"|"+v.Yaw+"|"+v.North+"|"+String.Join(";",v.Dots.Select(s=>s.Name+" "+s.X+" "+s.Y+" "+s.Z));
   if(key==previous)return;previous=key;
   columns.Visibility=v.HasPlayer?Visibility.Visible:Visibility.Collapsed;layer.Foreground=mint;
   title.Text=v.Title;layer.Text=v.HasPlayer?"Sua camada   Y "+Math.Floor(v.Y):v.State;
   scope.Data=v;scope.InvalidateVisual();rows.Children.Clear();
   scale.Text=(v.North?"NORTE ↑":"FRENTE ↑")+"    /    "+v.Radius+" m";
   foreach(var s in v.Rows){
    var row=Row(s.Shape+"  "+s.Name,s.Distance.ToString("0.0")+" m","Y "+Math.Floor(s.Y),Ink(s.Color),12);
    if(v.History){
     foreach(TextBlock field in row.Children)field.ToolTip=s.XYZ;
     AutomationProperties.SetName((TextBlock)row.Children[0],s.Name+" · "+s.XYZ);
    }
    rows.Children.Add(row);
   }
   if(!v.HasPlayer){
    rows.Children.Clear();
    var help=Text(v.State==Health.Blocked?"Verifique a versão do jogo":v.State==Health.Waiting?"Carregue o mundo":"Aguardando nova leitura",white,15);
    help.TextWrapping=TextWrapping.Wrap;help.Margin=new Thickness(0,24,5,8);rows.Children.Add(help);
    var body=Text(v.State==Health.Blocked?"A leitura foi suspensa por segurança.":"A direção fica pausada até o jogo fornecer uma posição válida na Superfície.",muted,13);
    body.TextWrapping=TextWrapping.Wrap;body.Margin=new Thickness(0,0,6,0);rows.Children.Add(body);
    scale.Text="SEM SINAL";layer.Foreground=warn;
   }else if(v.Rows.Count==0){
    var empty=Text(v.HasPlayer?v.Empty:v.State==Health.Blocked?"Versão não validada":v.State==Health.Waiting?"Aguardando o mundo":"Sem leitura recente",v.State==Health.Blocked?warn:muted,14);
    empty.TextWrapping=TextWrapping.Wrap;empty.Margin=new Thickness(0,25,4,6);rows.Children.Add(empty);
   }
   var aim=v.Aim;
   target.Text=v.Arrived?"Você chegou à base":aim==null?v.HasPlayer?v.Empty:"Estado da leitura":aim.Name+"  ·  "+aim.Distance.ToString("0.0")+" m";
   if(!target.IsKeyboardFocused)target.Foreground=aim==null?muted:Ink(aim.Color);
   target.ToolTip=target.Text;
   direction.Text=aim==null||v.Arrived?"":v.Turn(aim);
   if(aim!=null){
    double dy=Math.Floor(aim.Y)-Math.Floor(v.Y);
    coords.Text=aim.XYZ+"      "+(dy==0?"Mesma camada":dy>0?"↑ Suba "+dy:"↓ Desça "+(-dy));
   }else if(v.History&&v.Rows.Count>0)coords.Text=v.Rows[0].XYZ;
   else coords.Text=v.HasPlayer?"Aguardando um alvo":v.Reason;
   extra.Text=v.Extra!=""?v.Extra:aim!=null&&!String.IsNullOrEmpty(aim.Note)?aim.Note:v.State==Health.Partial?v.Reason:v.HasPlayer?v.Dots.Count+(v.Dots.Count==1?" sinal no radar":" sinais no radar"):"Aguardando o jogo";
   if(v.Arrived)extra.Text="Parar retorno mantém sua base salva.";
   if(!v.HasPlayer)extra.Text="Ctrl + J   ·   Ver diagnóstico local";
   extra.ToolTip=extra.Text;
   details.Text=v.HasPlayer?"XYZ   "+Math.Floor(v.X)+"    "+Math.Floor(v.Y)+"    "+Math.Floor(v.Z)+"      ·      "+(v.North?"Norte no topo":"Azimute "+(v.Yaw*180/Math.PI).ToString("0.0")+"°"):"";
   coords.ToolTip=coords.Text;
   AutomationProperties.SetName(target,v.Title+" · "+layer.Text+" · "+target.Text+" · "+direction.Text+" · "+coords.Text+(aim!=null&&aim.Historic?" · posição antiga":""));
   AutomationProperties.SetName(Card,v.Title+" · "+layer.Text+" · "+target.Text+" · "+direction.Text+" · "+coords.Text);
   AutomationProperties.SetName(scope,v.Title+" "+target.Text+" "+direction.Text+" "+coords.Text);
  }
 }
}
