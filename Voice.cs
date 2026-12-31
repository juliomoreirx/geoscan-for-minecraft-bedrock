using System;
using System.IO;
using System.Diagnostics;
using System.Speech.Synthesis;
using System.Windows;

partial class Radar {
 internal bool Stereo {get{return pulse.Stereo;}set{pulse.Stereo=value;}}
 internal int AudibleLevel {
  get{return pulse.Enabled&&soundTimer.IsEnabled&&health.Fresh&&health.Monitored&&threat!=null&&threat.range<=32&&!Session.Replay?threat.Level:0;}
 }
}
partial class Unified {
 SpeechSynthesizer speaker;
 bool speechFailed;
 int spoken;
 readonly Stopwatch repeat=new Stopwatch();
 static bool OptedIn(string name){
  try{return File.Exists(Preference(name))&&File.ReadAllText(Preference(name))=="1";}
  catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 void StartVoice(){
  try{
   speaker=new SpeechSynthesizer();
   speaker.SetOutputToDefaultAudioDevice();speaker.Volume=45;
   speechFailed=false;
  }catch(Exception){StopVoice();speechFailed=true;}
 }
 void StopVoice(){
  var old=speaker;speaker=null;spoken=0;
  if(old!=null)try{old.SpeakAsyncCancelAll();old.Dispose();}catch(Exception){speechFailed=true;}
 }
 void VoiceTick(){
  if(speaker==null)return;
  int level=radar.AudibleLevel;
  try{
   if(level==0){if(spoken!=0)speaker.SpeakAsyncCancelAll();spoken=0;return;}
   if(spoken>=level||(repeat.IsRunning&&repeat.ElapsedMilliseconds<6000))return;
   spoken=level;repeat.Restart();speaker.SpeakAsyncCancelAll();
   speaker.SpeakAsync(level==3?"Warden perto":"Warden");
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
