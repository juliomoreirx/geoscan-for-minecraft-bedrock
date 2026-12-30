using System;
using System.IO;
using System.Windows.Forms;

sealed class ShortcutMap {
 const string defaults=" GHBMFDRLSCN";
 readonly char[] keys=defaults.ToCharArray();
 readonly bool[] unavailable=new bool[12];
 public string Error;
 public ShortcutMap(string path){
  try{
   if(!File.Exists(path))return;
   foreach(var line in File.ReadAllLines(path)){
    var a=line.Trim().ToUpperInvariant();
    if(a==""||a.StartsWith("#"))continue;
    int id=defaults.IndexOf(a[0]);
    if(id<=0||a.Length!=3||a[1]!='='||a[2]<'A'||a[2]>'Z')throw new FormatException();
    keys[id]=a[2];
   }
   for(int i=1;i<12;i++)if(Array.IndexOf(keys,keys[i])!=i)throw new FormatException();
  }catch(Exception){keys=defaults.ToCharArray();Error="Arquivo de atalhos inválido. Usando padrões.";}
 }
 public ShortcutMap(char[] values){
  if(values.Length!=11)throw new ArgumentException("São necessárias 11 letras.");
  for(int i=1;i<12;i++){
   char key=Char.ToUpperInvariant(values[i-1]);
   if(key<'A'||key>'Z'||Array.IndexOf(keys,key,1,i-1)>=0)throw new ArgumentException("Escolha letras diferentes de A a Z.");
   keys[i]=key;
  }
 }
 public string Serialize(){
  var lines=new string[11];for(int i=1;i<=11;i++)lines[i-1]=defaults[i]+"="+keys[i];
  return String.Join(Environment.NewLine,lines);
 }
 public bool Available(int i){return !unavailable[i];}
 public char this[int id]{get{return keys[id];}}
 public void Registered(int id,bool ok){unavailable[id]=!ok;}
 public string Hint(char original,bool full=true){
  int id=defaults.IndexOf(original);
  if(unavailable[id])return full?"via menu":"–";
  return (full?"Ctrl+Shift+":"")+keys[id];
 }
}

partial class Radar {
 ShortcutMap shortcuts=new ShortcutMap(Path.Combine(prefsDir,"atalhos.txt"));
 bool askingExit;
 void AskExit(){
  if(askingExit)return;
  askingExit=true;
  try{
   if(MessageBox.Show("Encerrar o GeoScan? O Minecraft continuará aberto.","GeoScan",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes&&!IsDisposed)Close();
  }finally{askingExit=false;}
 }
}
