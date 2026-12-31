using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

// A short gap keeps the world profile; a long one suspends it.
sealed class LossGate {
 public const int GraceMs=4000;
 long since=-1;
 public void Lost(long now){if(since<0)since=now;}
 public bool Expired(long now){return since>=0&&now-since>=GraceMs;}
 public void Clear(){since=-1;}
}
// Fires once each time Warden monitoring stays down after having worked.
sealed class LossWatch {
 public const int DelayMs=1500;
 bool armed;
 long since=-1;
 public bool Tick(bool monitored,long now){
  if(monitored){armed=true;since=-1;return false;}
  if(!armed)return false;
  if(since<0)since=now;
  if(now-since<DelayMs)return false;
  armed=false;return true;
 }
}

sealed class Health {
 public const int TimeoutMs=1400;
 public const string Waiting="Aguardando",Live="Ao vivo",Partial="Degradado",Lost="Sem leitura",Blocked="Incompatível";
 public string State=Waiting,Detail="Aguardando posição e terreno";
 public bool Monitored;
 public bool CoverageGap;
 readonly Stopwatch since=Stopwatch.StartNew();
 public static readonly string Package=ReadProfile();
 static string ReadProfile(){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Bedrock.profile"))
   using(var r=new StreamReader(s))return r.ReadToEnd().Trim();
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetPackageFullName(IntPtr process,ref uint len,StringBuilder name);
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint rights,bool inherit,int pid);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr process);
 public bool Compatible(string package){
  if(package==Package&&Package.Length>0)return true;
  Set(Blocked,"Versão não validada. Esperada "+Package.Split('_')[1]);return false;
 }
 public bool Check(Process game){
  if(game==null||game.HasExited){Set(Lost,"Minecraft fechado");return false;}
  var handle=OpenProcess(0x1000,false,game.Id);
  try{
   uint count=256;var name=new StringBuilder(256);
   if(handle==IntPtr.Zero||GetPackageFullName(handle,ref count,name)!=0){
    Set(Blocked,"Não foi possível validar o pacote do jogo");return false;
   }
   return Compatible(name.ToString());
  }finally{if(handle!=IntPtr.Zero)CloseHandle(handle);}
 }
 public void Set(string state,string detail){
  State=state;Detail=detail;Monitored=false;
 }
 int queueMs;
 internal string Summary(){
  return (Fresh?State+" · "+Detail+" · idade até "+(since.ElapsedMilliseconds+queueMs)+" ms":
    State==Live||State==Partial?"Sinal vencido":State+" · "+Detail);
 }
 public bool Fresh {get{return (State==Live||State==Partial)&&since.ElapsedMilliseconds+queueMs<TimeoutMs;}}
 public bool Expire(){
  if((State==Live||State==Partial)&&!Fresh){
   Set(Lost,"Amostra expirada");return true;
  }
  return false;
 }
 static bool In(string s,double min,double max){
  double n;
  return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&n>=min&&n<=max;
 }
 static bool XYZ(string[] a,int i){
  return a.Length>=i+3&&In(a[i],-300000,300000)&&In(a[i+1],-64,319.9999)&&In(a[i+2],-300000,300000);
 }
 public bool Accept(string line,bool radar,int age=0){
  if(State==Blocked)return false;
  if(age<0||age>=TimeoutMs){Set(Lost,"Amostra expirada");return false;}
  if(String.IsNullOrEmpty(line)){Set(Lost,"Sem posição válida no mundo superior");return false;}
  if(!Session.Valid(line,radar)){Set(Lost,"Formato de leitura inválido");return false;}
  var rows=line.Split('|');
  bool gap=false;
  int veins=0,focus=0;
  int players=0,angles=0,deaths=0,sections=0,validations=0;bool terrain=false,index=false,valid=true;
  for(int i=0;i<rows.Length;i++){
   var v=rows[i].Split(',');
   if(!radar){valid&=i==0?XYZ(v,0)&&In(v[3],-360,360):XYZ(v,1);continue;}
   switch(v[0]){
    case "player":players++;valid&=XYZ(v,1);break;
    case "angles":angles++;valid&=In(v[1],-360,360)&&In(v[2],-91,91);break;
    case "sections":{
     int total,decoded,confirmed;
     valid&=++sections==1&&int.TryParse(v[1],out total)&&int.TryParse(v[3],out decoded)
        &&int.TryParse(v[5],out confirmed)&&decoded<=total;
     terrain=In(v[3],1,1000000);break;
    }
    case "coverage":{
     int have,wanted;
     valid&=v.Length==3&&int.TryParse(v[1],out have)&&int.TryParse(v[2],out wanted)&&have>=0&&have<=wanted;
     if(valid)gap=int.Parse(v[1])<int.Parse(v[2]);break;
    }
    case "validation":valid&=++validations==1;break;
    case "death":
     valid&=++deaths==1&&(v[1]=="none"||(In(v[1],-30000000,30000000)&&In(v[2],-2048,2048)&&In(v[3],-30000000,30000000)));
     break;
    case "loot_ready":valid&=!index;index=true;break;
    case "focus":valid&=++focus<=512&&XYZ(v,2);break;
    case "vein":valid&=++veins<=64&&XYZ(v,2)&&XYZ(v,5)&&In(v[8],1,300000);break;
    case "warden":valid&=XYZ(v,1);break;
    case "drop":valid&=XYZ(v,2);break;
    case "site":valid&=XYZ(v,2)&&In(v[5],0,166.01);break;
    default:if(v[0].StartsWith("minecraft:"))valid&=XYZ(v,1)&&In(v[4],0,40.01)&&In(v[6],-40.01,40.01);break;
   }
  }
  if(!valid||(radar&&(players!=1||angles>1))){Set(Lost,"Amostra inválida ou contraditória");return false;}
  queueMs=age;since.Restart();CoverageGap=gap;
  if(radar&&(!terrain||!index||angles==0))
   Set(Partial,!terrain?"Terreno não validado":!index?"Índice de entidades indisponível":"Orientação indisponível");
  else Set(Live,"Mundo superior");
  Monitored=radar&&terrain&&index&&angles==1&&!Session.Replay;
  return true;
 }
}
