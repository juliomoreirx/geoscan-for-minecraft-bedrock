using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;

partial class Radar {
 internal bool Stereo {get{return pulse.Stereo;}set{pulse.Stereo=value;}}
 internal int AudibleLevel {
  get{return pulse.Enabled&&soundTimer.IsEnabled&&health.Fresh&&health.Monitored&&threat!=null&&threat.range<=32&&!Session.Replay?threat.Level:0;}
 }
}
partial class Unified {
 object speaker;
 bool speechFailed;
 int spoken;
 readonly Stopwatch repeat=new Stopwatch();
 static bool OptedIn(string name){
  try{return File.Exists(Preference(name))&&File.ReadAllText(Preference(name))=="1";}
  catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static void Speak(object voice,string text){
  // SVSFlagsAsync (1) | SVSFPurgeBeforeSpeak (2) = 3
  voice.GetType().InvokeMember("Speak",BindingFlags.InvokeMethod,null,voice,new object[]{text,3});
 }
 void StartVoice(){
  try{
   var type=Type.GetTypeFromProgID("SAPI.SpVoice");
   if(type==null)throw new InvalidOperationException();
   speaker=Activator.CreateInstance(type);
   type.InvokeMember("Volume",BindingFlags.SetProperty,null,speaker,new object[]{45});
   speechFailed=false;
  }catch(Exception){StopVoice();speechFailed=true;}
 }
 void StopVoice(){
  var old=speaker;speaker=null;spoken=0;
  if(old!=null){
   try{Speak(old,"");}catch(Exception){speechFailed=true;}
   try{if(Marshal.IsComObject(old))Marshal.FinalReleaseComObject(old);}catch(Exception){}
  }
 }
 void VoiceTick(){
  if(speaker==null)return;
  int level=radar.AudibleLevel;
  try{
   if(level==0){if(spoken!=0)Speak(speaker,"");spoken=0;return;}
   if(spoken>=level||(repeat.IsRunning&&repeat.ElapsedMilliseconds<6000))return;
   spoken=level;repeat.Restart();
   Speak(speaker,level==3?"Warden perto":"Warden");
  }catch(Exception){StopVoice();speechFailed=true;}
 }
 void AudioOption(bool voice){
  try{
   if(voice){
    if(speaker==null){
     StartVoice();
     if(speaker==null)throw new InvalidOperationException("Voz local indisponível. O aviso visual continua ativo.");
     try{Places.Write(Preference("voz"),"1");}catch{StopVoice();throw;}
    }else{StopVoice();Places.Write(Preference("voz"),"0");}
   }else{
    Places.Write(Preference("estereo"),radar.Stereo?"0":"1");radar.Stereo=!radar.Stereo;
   }
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"Áudio do Warden");}
 }
}
