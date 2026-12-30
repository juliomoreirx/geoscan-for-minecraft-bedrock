using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

static class Expedition {
 internal static decimal ConvertAxis(string input,bool toNether){
  decimal n;
  if(!decimal.TryParse(input.Trim().Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||Math.Abs(n)>30000000)
   throw new FormatException("Insira X e Z em blocos, sem separador de milhar.");
  var dest=toNether?n/8:n*8;
  if(Math.Abs(dest)>30000000)throw new FormatException("Destino fora dos limites.");
  return dest;
 }
 internal static string Encode(int mask,bool[] animals){
  return "EXP1|"+mask+"|"+String.Concat(animals.Select(b=>b?"1":"0"));
 }
 internal static int Decode(string raw,int count,out bool[] animals){
  var fields=raw.Split('|');int mask;
  if(fields.Length!=3||fields[0]!="EXP1"||!int.TryParse(fields[1],out mask)||mask<1||mask>1023||
    fields[2].Length!=count||fields[2].Any(c=>c!='0'&&c!='1'))
   throw new InvalidDataException("Perfil de expedição inválido ou incompatível.");
  animals=fields[2].Select(c=>c=='1').ToArray();return mask;
 }
}
partial class Fauna {
 internal void TemporarySpecies(bool[] values){
  for(int i=0;i<values.Length;i++)list.SetItemChecked(i,values[i]);
  FocusIndex=-1;
 }
}
partial class Unified {
 void Converter(){
  var panel=new StackPanel();var w=Dialog("Conversor de coordenadas",panel);
  var x=Field("Coordenada X");var z=Field("Coordenada Z");
  foreach(var f in new[]{x,z}){
   panel.Children.Add(Text(f==x?"X de origem":"Z de origem",muted,13));panel.Children.Add(f);
  }
  var output=Text("",mint,15);output.TextWrapping=TextWrapping.Wrap;
  x.TextChanged+=delegate{output.Text="";};z.TextChanged+=delegate{output.Text="";};
  Action<bool> convert=toNether=>{
   try{
    decimal a=Expedition.ConvertAxis(x.Text,toNether),b=Expedition.ConvertAxis(z.Text,toNether);
    output.Text=(toNether?"Nether":"Superfície")+" · cálculo\nX "+a+"    Z "+b+"\nBloco   X "+Math.Floor(a)+"    Z "+Math.Floor(b);
   }catch(FormatException ex){output.Text=ex.Message;}
  };
  var buttons=new WrapPanel();panel.Children.Add(buttons);
  buttons.Children.Add(ActionButton("Superfície → Nether",()=>convert(true)));
  buttons.Children.Add(ActionButton("Nether → Superfície",()=>convert(false)));
  panel.Children.Add(output);
  var tip=Text("Escala 8 para 1. O bloco é arredondado para baixo, inclusive em negativos. Y é independente. Portal e segurança desconhecidos.",muted,13);
  tip.TextWrapping=TextWrapping.Wrap;panel.Children.Add(tip);w.ShowDialog();
 }
 void Expeditions(){
  var panel=new StackPanel();var w=Dialog("Perfis de expedição",panel);
  var tip=Text("Guarde a seleção de minérios e espécies. Aplicar altera os filtros da sessão, preservando o mundo, a base e a trilha.",muted,13);
  tip.TextWrapping=TextWrapping.Wrap;panel.Children.Add(tip);
  var name=Field("Nome da expedição");panel.Children.Add(name);
  var msg=Text("",warn,13);msg.TextWrapping=TextWrapping.Wrap;
  string dir=Path.Combine(Path.GetDirectoryName(Preference("exp")),"expedicoes");
  var entries=new StackPanel();
  Action refresh=null;refresh=()=>{
   entries.Children.Clear();
   if(!Directory.Exists(dir))return;
   foreach(var path in Directory.GetFiles(dir,"*.exp").OrderBy(s=>s)){
    string file=path;
    var line=new DockPanel();string key=Path.GetFileNameWithoutExtension(file);
    var remove=ActionButton("Remover",()=>{
     if(MessageBox.Show(w,"Excluir o perfil de filtros "+key+"? Os filtros ativos serão mantidos.","Remover expedição",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     try{File.Delete(file);refresh();msg.Text="Perfil removido.";name.Focus();}catch(Exception ex){msg.Text=ex.Message;}
    });
    AutomationProperties.SetName(remove,"Remover expedição "+key);
    DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);entries.Children.Add(line);
    line.Children.Add(ActionButton("Aplicar · "+Path.GetFileNameWithoutExtension(file),()=>{
     try{
      bool[] values;int mask=Expedition.Decode(File.ReadAllText(file),fauna.Species.Length,out values);
      radar.SelectOres(mask);fauna.TemporarySpecies(values);w.Close();
     }catch(Exception ex){msg.Text=ex.Message;}
    }));
   }
  };
  panel.Children.Add(ActionButton("Salvar seleção atual",()=>{
   try{
    string key=name.Text.Trim();
    if(key.Length<1||key.Length>36||key.Any(c=>!char.IsLetterOrDigit(c)&&c!=' '&&c!='-'))throw new FormatException("Use até 36 letras, números, espaços ou hífens.");
    var file=Path.Combine(dir,key+".exp");
    if(File.Exists(file))throw new IOException("Esse nome já existe. Escolha outro.");
    Places.Write(file,Expedition.Encode(radar.selected,Enumerable.Range(0,fauna.Species.Length).Select(fauna.Checked).ToArray()));
    refresh();msg.Text="Perfil salvo.";name.Clear();
   }catch(Exception ex){msg.Text=ex.Message;}
  }));
  panel.Children.Add(msg);panel.Children.Add(new ScrollViewer{Content=entries,MaxHeight=220,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  try{refresh();}catch(IOException ex){msg.Text=ex.Message;}catch(UnauthorizedAccessException ex){msg.Text=ex.Message;}
  w.ShowDialog();
 }
}
