using System;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Collections.Generic;

static class Session {
 static readonly bool portable=File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GeoScan.portable"));
 internal static string DataRoot{
  get{return portable?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Dados"):Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);}
 }
 internal static bool Portable {get{return portable;}}
 public static bool Replay {get;private set;}
 public static bool Recording {get{return output!=null;}}
 static string module,dimension="unknown",file;
 static StreamWriter output;
 static Stopwatch clock=new Stopwatch();
 const string Number=@"-?\d{1,7}(?:\.\d{1,6})?";
 static readonly Regex allowed=new Regex(@"^(?:player,N,N,N|angles,N,N|focus,[0-9],-?\d{1,7},-?\d{1,4},-?\d{1,7}|vein,[0-9],-?\d{1,7},-?\d{1,4},-?\d{1,7},-?\d{1,7},-?\d{1,4},-?\d{1,7},\d{1,6}|warden,N,N,N|death,(?:none|-?\d{1,8},-?\d{1,4},-?\d{1,8},[012])|loot_ready|drop,[a-z0-9_]{1,64},N,N,N|site,[a-z_]{1,40},-?\d{1,8},-?\d{1,4},-?\d{1,8},N|sections,\d+,decoded,\d+,confirmed,\d+|validation,\d+,repeated,\d+,stable,\d+|coverage,\d{1,4},\d{1,4}|minecraft:[a-z0-9_]{1,64},-?\d{1,8},-?\d{1,4},-?\d{1,8},N,dy,N)$".Replace("N",Number).Replace(@"\d","[0-9]"));
 static readonly Regex fauna=new Regex(@"^N,N,N,N(?:\|[a-z_]{1,30},N,N,N,\d{1,10})*$".Replace("N",Number).Replace(@"\d","[0-9]"));
 public static bool Valid(string payload,bool radar){
  if(payload==null||payload.Length>1048576||payload.IndexOfAny(new[]{'\n','\r'})>=0)return false;
  if(payload=="")return true;
  if(!radar)return fauna.IsMatch(payload);
  foreach(string record in payload.Split('|'))if(!allowed.IsMatch(record))return false;
  return true;
 }
 public static bool Init(string[] args,string app){
  module=app;
  for(int i=0;i<args.Length;i++){
   if(args[i]!="--record"&&args[i]!="--replay")continue;
   try{
    Replay=args[i]=="--replay";
    if(++i>=args.Length)throw new IOException("Informe um caminho .gsrec.");
    file=Path.GetFullPath(args[i]);
    if(!file.EndsWith(".gsrec",StringComparison.OrdinalIgnoreCase))throw new IOException("Use a extensão .gsrec.");
    if(Replay){using(var r=File.OpenText(file))Header(r.ReadLine());}
    else{
     if(i+1<args.Length&&Regex.IsMatch(args[i+1],"^(overworld|nether|end)$"))dimension=args[i+1];
     output=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read));
     output.WriteLine("GSR1\t"+module+"\t"+dimension+"\t"+DateTime.UtcNow.ToString("O"));
     output.AutoFlush=true;clock.Start();
     AppDomain.CurrentDomain.ProcessExit+=(s,e)=>{if(output!=null)output.Dispose();};
    }
    return true;
   }catch(Exception ex){WpfDialogs.Notice(ex.Message,"GeoScan · Sessão");return false;}
  }
  return true;
 }
 static void Header(string line){
  var v=(line??"").Split('\t');DateTime date;
  if(v.Length!=4||v[0]!="GSR1"||v[1]!=module||!Regex.IsMatch(v[2],"^(unknown|overworld|nether|end)$")||!DateTime.TryParseExact(v[3],"O",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out date))throw new InvalidDataException("Sessão incompatível.");
  dimension=v[2];if(dimension!="overworld"&&dimension!="unknown")throw new InvalidDataException("Dimensão não suportada nesta versão.");
 }
 public static void Record(string payload){
  if(!Recording)return;
  try{
   if(!Valid(payload,module=="radar"))throw new InvalidDataException("Quadro desconhecido.");
   output.WriteLine(clock.ElapsedMilliseconds+"\t"+payload);
  }catch(Exception ex){output=null;WpfDialogs.Notice(ex.Message,"Gravação interrompida");}
 }
 internal static string ReadFrame(string line,bool radar,ref long due){
  int tab=line.IndexOf('\t');long stamp;
  if(tab<1||!long.TryParse(line.Substring(0,tab),NumberStyles.None,CultureInfo.InvariantCulture,out stamp)||stamp<due)
   throw new InvalidDataException("Tempo inválido.");
  string value=line.Substring(tab+1);
  if(value.Length>0&&!new Health().Accept(value,radar))throw new InvalidDataException("Quadro inválido.");
  due=stamp;return value;
 }
 public static void Play(Form window,Action<string> apply){
  var timer=new Timer{Interval=15};
  StreamReader input=null;long due=0;string payload=null;
  Action stop=()=>{timer.Stop();if(input!=null)input.Dispose();};
  window.FormClosed+=(s,e)=>{stop();timer.Dispose();};
  Action next=()=>{
   var line=input.ReadLine();
   if(line==null){stop();window.Text+=" · Fim";payload=null;return;}
   payload=ReadFrame(line,module=="radar",ref due);
  };
  try{
   input=File.OpenText(file);Header(input.ReadLine());window.Text+=" · Replay · "+dimension;
   timer.Tick+=(s,e)=>{
    try{int batch=0;while(payload!=null&&clock.ElapsedMilliseconds>=due&&batch++<32){apply(payload);next();}}
    catch(Exception err){stop();apply("");WpfDialogs.Notice(err.Message,"Replay interrompido",win32Owner:window!=null&&window.IsHandleCreated&&window.Visible?window.Handle:IntPtr.Zero,topmost:window!=null&&window.TopMost);}
   };
   clock.Restart();timer.Start();next();
  }catch(Exception ex){stop();WpfDialogs.Notice(ex.Message,"Replay indisponível",win32Owner:window!=null&&window.IsHandleCreated&&window.Visible?window.Handle:IntPtr.Zero,topmost:window!=null&&window.TopMost);}
 }
}

