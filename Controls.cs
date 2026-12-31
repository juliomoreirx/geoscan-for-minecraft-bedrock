using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Collections.Generic;
using System.IO;
using System.Windows.Threading;
using System.Globalization;

partial class Fauna {internal string Checkup(){return health.Summary();}}
partial class Radar {
 internal string Checkup(){
  return health.Summary()+"\r\nWarden · "+(health.Fresh&&health.Monitored?"monitorado":"sem monitoramento")+
   "\r\nSom · "+(pulse.Failed?"erro":pulse.Enabled?"ligado":"desligado")+"\r\nPerfil · "+(places==null?"temporário":AutoReason!=""?"inferido por "+AutoReason:"confirmado manualmente");
 }
}
partial class Unified {
 internal string DiagnosticReport(){
  return "GeoScan 2.5.0 · "+(Session.Portable?"Portátil · ":"")+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+
   "\r\nBedrock compatível · "+Health.Package.Split('_')[1]+
   "\r\nMotor local · "+(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GeoScanEngine.exe"))?"arquivo presente":"arquivo ausente")+
   "\r\nRadar · "+radar.Checkup()+"\r\nFauna · "+fauna.Checkup()+
   "\r\nVoz · "+(speechFailed?"indisponível":speaker==null?"desligada":"ligada")+
   "\r\nContraste do sistema · "+(SystemParameters.HighContrast?"alto":"normal");
 }
 void Diagnostics(){
  var p=new StackPanel();var w=Dialog("Diagnóstico local",p,510);
  var summary=Text("",white,14);summary.TextWrapping=TextWrapping.Wrap;p.Children.Add(summary);
  var note=Text("",mint,13);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,12,0,10);p.Children.Add(note);
  Action refresh=()=>{
   summary.Text=DiagnosticReport();
   note.Text=radar.StatusText==Health.Blocked?"Versão incompatível. O leitor aguarda um perfil validado.":
    radar.StatusText==Health.Live&&fauna.StatusText==Health.Live?"Os dois módulos estão recebendo dados.":"Aguarde o carregamento da Superfície e confira se os dois executáveis estão juntos.";
  };
  refresh();
  var buttons=new WrapPanel();p.Children.Add(buttons);
  buttons.Children.Add(ActionButton("Atualizar",refresh));
  buttons.Children.Add(ActionButton("Salvar relatório",()=>{
   try{
    var path=Preference("diagnostico-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
    Places.Write(path,summary.Text);note.Text="Salvo em "+path;
   }catch(Exception ex){note.Text=ex.Message;}
  }));
  buttons.Children.Add(ActionButton("Fechar",w.Close));
  p.Children.Add(Text("Sem coordenadas ou nomes de mundos. Nada é enviado.",muted,12));
  w.ShowDialog();
 }
 Window Dialog(string name,StackPanel content,int width=450){
  var w=new Window{Title="GeoScan   /   "+name,Owner=OwnedWindows.Cast<Window>().FirstOrDefault(t=>t.IsActive)??this,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=bg,Width=width,SizeToContent=SizeToContent.Height,FontFamily=FontFamily};
#if PREVIEW
  w.ShowInTaskbar=true;w.Owner=null;w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
#endif
  content.Margin=new Thickness(20);
  var monitor=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
  var pixels=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
  double factor=Math.Min(zoom/100.0,(monitor.WorkingArea.Width/pixels-20)/width);
  w.Width=width*factor;
  content.LayoutTransform=new System.Windows.Media.ScaleTransform(factor,factor);
  w.MaxHeight=monitor.WorkingArea.Height/pixels-10;
  var h=Text(name,mint,19);h.Margin=new Thickness(0,0,0,14);content.Children.Add(h);w.Content=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();};
  return w;
 }
 static TextBox Field(string name){
  var input=new TextBox{FontSize=15,Padding=new Thickness(8),Margin=new Thickness(0,3,0,10),Foreground=white,CaretBrush=mint,Background=surface,BorderBrush=muted};
  AutomationProperties.SetName(input,name);return input;
 }
 void Filters(bool animal){
  var panel=new StackPanel();var w=Dialog(animal?"Filtrar espécies":"Filtrar minérios",panel,510);
  string[] labels=animal?fauna.Species:radar.OreLabels;
  var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
  var checks=new List<CheckBox>();
  for(int i=0;i<labels.Length;i++){
   var box=new CheckBox{Content=labels[i],IsChecked=animal?fauna.Checked(i):(radar.selected&(1<<i))!=0,Foreground=white,FontSize=14,Margin=new Thickness(4,7,2,7)};
   checks.Add(box);grid.Children.Add(box);
  }
  panel.Children.Add(grid);
  var message=Text("",warn,12);panel.Children.Add(message);
  var buttons=new WrapPanel();panel.Children.Add(buttons);
  buttons.Children.Add(ActionButton("Todos",()=>checks.ForEach(c=>c.IsChecked=true)));
  buttons.Children.Add(ActionButton("Limpar",()=>checks.ForEach(c=>c.IsChecked=false)));
  buttons.Children.Add(ActionButton("Cancelar",w.Close));
  var save=ActionButton("Aplicar",()=>{
   var values=checks.Select(c=>c.IsChecked==true).ToArray();
   if(!animal&&!values.Any(v=>v)){message.Text="Escolha pelo menos um minério.";return;}
   try{
    if(animal)fauna.ApplySpecies(values);
    else radar.ApplyOres(values.Select((value,i)=>value?1<<i:0).Sum());
    UseAnimals(animal);w.Close();
   }catch(Exception ex){message.Text=ex.Message;}
  });
  save.IsDefault=true;save.Background=mint;save.Foreground=bg;buttons.Children.Add(save);w.ShowDialog();
 }
 void SearchAnimal(){
  var panel=new StackPanel();var w=Dialog("Buscar animal",panel);
  var input=Field("Nome da espécie");panel.Children.Add(input);
  var items=new StackPanel();panel.Children.Add(new ScrollViewer{Content=items,Height=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  Action refresh=()=>{
   items.Children.Clear();
   for(int i=-1;i<fauna.Species.Length;i++){
    int id=i;string name=i<0?"Usar filtros":fauna.Species[i];
    if(!Match(name,input.Text))continue;
    var b=ActionButton(name,()=>{fauna.FocusIndex=id;UseAnimals(true);if(right.Visibility!=Visibility.Visible)Select(2);w.Close();});
    b.IsDefault=items.Children.Count==0;items.Children.Add(b);
   }
   if(items.Children.Count==0)items.Children.Add(Text("Nenhuma espécie encontrada",muted,14));
  };
  input.TextChanged+=(s,e)=>refresh();refresh();w.Loaded+=(s,e)=>input.Focus();w.ShowDialog();
 }
 void ProfileDialog(bool import){
  int token=radar.Generation;
  var panel=new StackPanel();var w=Dialog(import?"Importar cópia da morte antiga":"Escolher perfil do mundo",panel);
  var info=Text(import?"O arquivo original será preservado.":"Confirme o mundo atual. Pontos temporários serão descartados.",muted,13);info.TextWrapping=TextWrapping.Wrap;panel.Children.Add(info);
  var input=Field("Nome do mundo");panel.Children.Add(input);
  var list=new StackPanel();foreach(string world in radar.Worlds){var name=world;list.Children.Add(ActionButton(world,()=>input.Text=name));}
  panel.Children.Add(new ScrollViewer{Content=list,MaxHeight=175,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var err=Text("",warn,13);err.TextWrapping=TextWrapping.Wrap;panel.Children.Add(err);
  var save=ActionButton(import?"Importar":"Ativar perfil",()=>{
   try{radar.Bind(input.Text,token,import);w.Close();}catch(Exception ex){err.Text=ex.Message;}
  });save.IsDefault=true;panel.Children.Add(save);w.ShowDialog();
 }
 void KeysDialog(){
  var panel=new StackPanel();var w=Dialog("Atalhos globais",panel);
  var names=new[]{"Encerrar","Histórico","Marcar ou limpar base","Alternar foco","Minérios","Última morte","Marcar ponto","Itens no chão","Som do Warden","Baús e cidade","Próximo alvo"};
  var inputs=new List<TextBox>();
  for(int i=0;i<names.Length;i++){
   var row=new DockPanel();
   var field=Field(names[i]);field.Text=radar.KeyMap[i+1].ToString();field.MaxLength=1;
   field.Width=38;field.Padding=new Thickness(4);field.Margin=new Thickness(8,2,0,2);field.CharacterCasing=CharacterCasing.Upper;
   field.GotKeyboardFocus+=(o,e)=>field.SelectAll();
   inputs.Add(field);DockPanel.SetDock(field,Dock.Right);row.Children.Add(field);
   var mods=Text(radar.KeyMap.Available(i+1)?"Ctrl + Shift +":"Ocupado",radar.KeyMap.Available(i+1)?muted:warn,13);
   DockPanel.SetDock(mods,Dock.Right);row.Children.Add(mods);row.Children.Add(Text(names[i],white,14));
   panel.Children.Add(row);
  }
  var err=Text("",warn,13);err.TextWrapping=TextWrapping.Wrap;panel.Children.Add(err);
  var buttons=new WrapPanel();panel.Children.Add(buttons);
  buttons.Children.Add(ActionButton("Padrão",()=>{for(int i=0;i<11;i++)inputs[i].Text="GHBMFDRLSCN"[i].ToString();}));
  buttons.Children.Add(ActionButton("Cancelar",w.Close));
  buttons.Children.Add(ActionButton("Salvar",()=>{
   try{radar.SaveKeys(inputs.Select(f=>f.Text.FirstOrDefault()).ToArray());w.Close();}
   catch(Exception ex){err.Text=ex.Message;}
  }));
  w.ShowDialog();
 }
 void RemoveMark(string type,int generation,string point){
  string question=type=="map"?"Apagar todo o mapa de trilhas deste perfil e dimensão?":type=="incidents"?"Apagar todos os registros da caixa-preta deste perfil?":type=="manual"?"Remover o ponto manual "+point+"?":"Remover a trilha de volta e parar sua gravação? O mapa de visitas será mantido.";
  if(MessageBox.Show(this,question,"Remover marcação · "+radar.Profile,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  try{radar.RemoveMark(generation,type,point);Tick();}
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Não foi possível remover");}
 }
 void ResumeWorld(){
  try{radar.Resume();Tick();}
  catch(Exception ex){MessageBox.Show(this,ex.Message,"GeoScan · Perfil");}
 }
 void Commands(string area=""){
  var panel=new StackPanel();var w=Dialog("Comandos e ajustes",panel,500);
  var input=Field("Procurar comando");panel.Children.Add(input);
  var groups=new WrapPanel();panel.Children.Add(groups);
  var list=new StackPanel{Margin=new Thickness(0,8,0,0)};
  panel.Children.Add(new ScrollViewer{Content=list,Height=275,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var entries=new List<Tuple<string,string,Action>>();
  Action<string,string,Action> add=(group,name,act)=>entries.Add(Tuple.Create(group,name,act));
  Action<string> go=cmd=>{if(cmd=="base"&&radar.BaseLabel=="Limpar base"&&MessageBox.Show(this,"Limpar a base do perfil atual?","GeoScan",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;radar.Command(cmd);if(left.Visibility!=Visibility.Visible)Select(1);};
  if(radar.HasBase)add("Lugares",radar.Returning?"Parar retorno à base":"Voltar à base",HomeAction);
  add("Lugares","Histórico da caminhada",()=>{go("history");UseAnimals(false);});
  add("Lugares","Converter coordenadas · Nether e Superfície",Converter);
  add("Agora",radar.Discreet?"Desligar modo sem spoiler":"Ativar modo sem spoiler",TogglePrivacy);
  if(!radar.Discreet)add("Agora","Perfis de expedição",Expeditions);
  add("Lugares","Pontos salvos · favoritos e excluir lugares",ManagePins);
  add("Lugares","Marcar lugar",ManagePins);
  add("Lugares","Caixa-preta · mortes e ameaças",Incidents);
  add("Lugares","Mapa de trilhas por camada",()=>MapDialog(null));
  add("Lugares","Iniciar trilha na entrada",()=>JourneyAction("start"));
  add("Lugares","Refazer trilha de volta",()=>JourneyAction("back"));
  add("Lugares","Parar trilha e navegação",()=>JourneyAction("stop"));
  add("Agora","Recalcular alvo mais próximo",Recalculate);
  add("Agora","Alternar alvo do HUD",()=>UseAnimals(!animals));
  add("Agora","Mostrar os dois painéis",()=>Select(0));
  add("Agora","Mostrar só Radar",()=>Select(1));
  add("Agora","Mostrar só Fauna",()=>Select(2));
  add("Agora",radar.HudOn?"Desligar micro HUD":"Ligar micro HUD",radar.SwitchHud);
  add("Lugares",radar.BaseLabel,()=>go("base"));
  add("Lugares","Histórico de mortes · escolher destino",DeathPicker);
  add("Lugares","Última morte",()=>go("death"));
  add("Lugares","Salvar ponto manual",()=>go("mark"));
  int markToken=radar.Generation;
  if(radar.HasManual){
   string location=radar.ManualLabel;
   add("Lugares","Ver ponto manual",()=>go("manual"));
   add("Lugares","Remover ponto manual · "+location,()=>RemoveMark("manual",markToken,location));
  }
  if(radar.Profile!="Temporário"){
   add("Lugares","Remover trilha de volta",()=>RemoveMark("trail",markToken,""));
   add("Lugares","Apagar mapa de trilhas",()=>RemoveMark("map",markToken,""));
   add("Lugares","Apagar caixa-preta",()=>RemoveMark("incidents",markToken,""));
  }
  if(radar.SuspendedWorld!=null)add("Lugares","Retomar mundo · "+radar.SuspendedWorld,ResumeWorld);
  add("Lugares","Escolher mundo · "+radar.Profile,()=>ProfileDialog(false));
  add("Lugares","Iniciar sessão temporária",()=>go("temp"));
  add("Lugares","Importar morte antiga",()=>ProfileDialog(true));
  if(!radar.Discreet)add("Agora","Voltar aos minérios",()=>go("normal"));
  if(!radar.Discreet)add("Agora","Alternar foco",()=>go("focus"));
  add("Buscar","Baús e Cidade Ancestral",()=>go("sites"));
  add("Buscar","Próximo baú ou alvo",()=>go("next"));
  if(!radar.Discreet)add("Buscar","Itens no chão",()=>go("drops"));
  if(!radar.Discreet)add("Buscar","Filtrar minérios",()=>Filters(false));
  if(!radar.Discreet){
   add("Buscar","Veios · escolher prioridade",()=>{
    var p=new StackPanel();var d=Dialog("Priorizar veios",p);
    var tip=Text("A seleção de filtros continua valendo. A prioridade vem primeiro, depois quantidade, distância e desnível.",muted,13);tip.TextWrapping=TextWrapping.Wrap;p.Children.Add(tip);
    for(int i=0;i<radar.OreLabels.Length;i++){
     int k=i;if((radar.selected&(1<<i))==0)continue;
     p.Children.Add(ActionButton(radar.OreLabels[k],()=>{radar.Priority=k;radar.VeinMode(true);UseAnimals(false);if(left.Visibility!=Visibility.Visible)Select(1);d.Close();}));
    }
    d.ShowDialog();
   });
   if(radar.Veins){
    var vein=radar.View().Aim;
    int token=radar.Generation;
    if(vein!=null&&vein.Key!=null)add("Agora","Marcar minerado · "+vein.Name,()=>{if(token==radar.Generation)radar.MarkVein(vein.Key);});
    add("Agora","Mostrar novamente veios minerados",radar.ResetVeins);
   }
  }
  add("Buscar","Buscar animal",SearchAnimal);
  add("Buscar","Filtrar espécies",()=>Filters(true));
  add("Ajustes","Editar atalhos",KeysDialog);
  add("Ajustes",radar.Stereo?"Desligar estéreo direcional":"Ativar estéreo direcional",()=>AudioOption(false));
  add("Ajustes",speaker==null?"Ativar voz local do Warden":"Desligar voz local do Warden",()=>AudioOption(true));
  add("Ajustes",radar.AudioLabel,()=>radar.Command("sound"));
  add("Ajustes","Diagnóstico local · Ctrl + J",Diagnostics);
  add("Ajustes","Posição do HUD e guia",Guide);
  add("Ajustes","Atalhos e acessibilidade",Accessibility);
  add("Ajustes","Encerrar GeoScan",Close);
  string filter=area;
  input.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Down&&list.Children.Count>0&&list.Children[0] is Button){e.Handled=true;list.Children[0].Focus();}
  };
  var hint=Text("Busque em todas as áreas · ↓ seleciona o primeiro resultado",muted,12);
  panel.Children.Insert(1,hint);
  Action refresh=()=>{
   foreach(Button btn in groups.Children){bool active=input.Text.Length==0&&filter==(string)btn.Content;btn.Background=active?mint:surface;btn.Foreground=active?bg:white;}
   list.Children.Clear();
   foreach(var item in entries){
    if(input.Text.Length==0?filter!=""&&item.Item1!=filter:!Match(item.Item2,input.Text))continue;
    var act=item.Item3;
    var b=ActionButton(item.Item2,()=>{w.Close();act();});b.IsDefault=list.Children.Count==0;
    list.Children.Add(b);
   }
   if(list.Children.Count==0)list.Children.Add(Text("Nenhum comando encontrado",muted,14));
  };
  foreach(string group in new[]{"Agora","Buscar","Lugares","Ajustes"}){
   string g=group;groups.Children.Add(ActionButton(g,()=>{filter=g;input.Clear();refresh();}));
  }
  input.TextChanged+=(s,e)=>refresh();refresh();w.Loaded+=(s,e)=>input.Focus();w.ShowDialog();
 }
 static bool Match(string label,string query){
  return query.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).All(word=>
   CultureInfo.CurrentCulture.CompareInfo.IndexOf(label,word,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0);
 }
 static string Preference(string key){
#if PREVIEW
  return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings",key+".txt");
#else
  return Path.Combine(Session.DataRoot,"GeoScan",key+".txt");
#endif
 }
 void Accessibility(){
  var panel=new StackPanel();var w=Dialog("Teclado e acessibilidade",panel);
  panel.Children.Add(Text("Tamanho da interface",white,14));
  var options=new WrapPanel{Margin=new Thickness(0,6,0,12)};panel.Children.Add(options);
  foreach(int n in new[]{100,125,150}){
   var b=ActionButton(n+"%",()=>{w.Close();SetZoom(n);});
   if(n==zoom){b.Background=mint;b.Foreground=bg;AutomationProperties.SetItemStatus(b,"Selecionado");}
   options.Children.Add(b);
  }
  var t=Text("F6 leva o foco ao alvo e alterna entre os painéis visíveis. Ctrl + mais ou menos ajusta a ampliação. Ctrl + 0 restaura 100%. Ctrl + 1 abre ambos os painéis. Ctrl + 2 mostra o Radar. Ctrl + 3 mostra a Fauna. Ctrl + J abre o diagnóstico. Na busca, a seta para baixo seleciona o primeiro resultado. Tab e Shift + Tab percorrem os controles. Enter abre a opção em foco. Esc fecha a caixa. Ctrl + K busca em todas as áreas. As direções e alturas são indicadas também em texto.",white,14);
  t.TextWrapping=TextWrapping.Wrap;panel.Children.Add(t);
  panel.Children.Add(ActionButton("Editar atalhos",()=>{w.Close();KeysDialog();}));
  panel.Children.Add(ActionButton("Voltar",w.Close));w.ShowDialog();
 }
 void Guide(){
  var panel=new StackPanel();var w=Dialog("Primeiros passos",panel,490);
  var step=Text("",mint,14);panel.Children.Add(step);
  var description=Text("",white,15);description.TextWrapping=TextWrapping.Wrap;description.Margin=new Thickness(0,10,0,10);panel.Children.Add(description);
  var readout=Text("",muted,14);readout.TextWrapping=TextWrapping.Wrap;panel.Children.Add(readout);
  var choose=new WrapPanel();panel.Children.Add(choose);
  choose.Children.Add(ActionButton("Escolher mundo",()=>ProfileDialog(false)));
  var position=ActionButton("",()=>{});
  position.Click+=(s,e)=>{
   try{Places.Write(Preference("hud-pos"),radar.HudBottom?"top":"bottom");radar.HudBottom=!radar.HudBottom;}
   catch(Exception ex){MessageBox.Show(w,ex.Message);}
  };
  choose.Children.Add(position);
  var buttons=new WrapPanel{Margin=new Thickness(0,16,0,0)};panel.Children.Add(buttons);
  int page=0;
  string[] pages={"O GeoScan lê posições carregadas pelo Minecraft. Não altera o mundo. Leituras e preferências ficam neste computador.","Confira o sinal dos dois painéis. Se aparecer “Sem leitura”, entre em um mundo e aguarde a posição. É possível continuar sem sinal.","Escolha o perfil do mundo ou continue em sessão temporária. O botão de posição alterna a faixa entre o topo e a parte inferior do jogo.","Pressione Ctrl + K com o GeoScan em foco e digite “base” para encontrar a rota de volta. O botão ? reabre este guia."};
  var back=ActionButton("Voltar",()=>{if(page>0)page--;});
  var next=ActionButton("Continuar",()=>{
   if(page<3){page++;return;}
   try{Places.Write(Preference("inicio-v1"),"ok");}catch(Exception ex){MessageBox.Show(w,ex.Message);}
   w.Close();
  });
  next.IsDefault=true;buttons.Children.Add(back);buttons.Children.Add(next);
  buttons.Children.Add(ActionButton("Mais tarde",w.Close));
  Action render=()=>{
   step.Text="Passo "+(page+1)+" de 4";description.Text=pages[page];
   readout.Text=page==1?"Radar · "+radar.StatusText+"    Fauna · "+fauna.StatusText+"\n"+radar.WarningText:page==2?"Perfil · "+radar.Profile:"";
   choose.Visibility=page==2?Visibility.Visible:Visibility.Collapsed;
   position.Content=radar.HudBottom?"HUD embaixo ⇅":"HUD no topo ⇅";
   back.IsEnabled=page>0;next.Content=page==3?"Concluir":"Continuar";
   AutomationProperties.SetName(next,step.Text+" · "+description.Text+" "+readout.Text+" "+next.Content);
  };
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
  timer.Tick+=(s,e)=>render();next.Click+=(s,e)=>render();back.Click+=(s,e)=>render();
  render();timer.Start();w.Loaded+=(s,e)=>next.Focus();
  try{w.ShowDialog();}finally{timer.Stop();}
 }
}