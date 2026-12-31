using System;
using System.IO;
using System.Linq;
using System.Threading;

partial class Fauna {
 static void CheckAnimal(bool ok,string description){
  if(!ok)throw new Exception("Fauna: "+description);
 }
 internal static void CharacterizeFauna(){
  if(!Session.Portable)throw new Exception("Use an isolated portable folder");
  string path;
  const string legacy="pig\nunknown\npig";
  const string saved="GeoScan.Filters/1\ncow\nbee";
  using(var f=new Fauna()){
   path=f.pref;
   CheckAnimal(!File.Exists(path)&&!File.Exists(path+".v1")&&Enumerable.Range(0,25).All(f.Checked),"defaults");
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   File.WriteAllText(path,legacy);
  }
  using(var f=new Fauna()){
   CheckAnimal(f.Checked(2)&&!f.Checked(0),"legacy");
   f.FocusIndex=1;
   f.ApplySpecies(Enumerable.Range(0,25).Select(i=>i==0||i==7).ToArray());
   CheckAnimal(f.FocusIndex==-1&&File.ReadAllText(path+".v1")==saved&&File.ReadAllText(path)==legacy,"saved order");
  }
  using(var f=new Fauna()){
   CheckAnimal(f.Checked(0)&&f.Checked(7)&&!f.Checked(2),"v1 precedence");
   f.Receive("0,20,0,0|cow,12,20,0,7|pig,1,20,0,4|cow,20,20,0,8");
   var v=f.View();
   CheckAnimal(v.Aim.Key=="cow/7"&&v.Rows.Single().Name=="Vaca ×2"&&v.Dots.Count==2,"filtered group");
   f.Receive("0,20,0,0|cow,2,20,0,8|cow,15,20,0,7|pig,1,20,0,4");
   CheckAnimal(f.View().Aim.X==15,"individual lock");
   f.FocusIndex=2;
   CheckAnimal(f.View().Aim.Key=="pig/4","search overrides list");
   f.TemporarySpecies(new bool[25]);
   CheckAnimal(f.FocusIndex==-1&&f.View().Aim==null&&File.ReadAllText(path+".v1")==saved,"temporary");
   f.ApplySpecies(new bool[25]);
  }
  using(var f=new Fauna()){
   CheckAnimal(!Enumerable.Range(0,25).Any(f.Checked),"empty selection survives");
   f.CheckMemory();
  }
  File.WriteAllText(path+".v1","GeoScan.Filters/99\npig");
  using(var f=new Fauna())CheckAnimal(Enumerable.Range(0,25).All(f.Checked),"unsupported version");
  Console.WriteLine("PASS fauna preferences, individual search, identity, memory, short and long loss");
 }
 void CheckMemory(){
  const string empty="0,20,0,0",far=empty+"|cow,40,20,0,1";
  FocusIndex=0;
  Receive(far);
  // Age the sighting without ten minutes of wall-clock waiting.
  state.sightings["cow/1"].Seen=DateTime.UtcNow.AddSeconds(-599);
  Receive(empty);
  CheckAnimal(View().Aim.Historic,"distant memory at 599s");
  state.sightings["cow/1"].Seen=DateTime.UtcNow.AddMinutes(-10);
  Receive(empty);
  CheckAnimal(View().Aim==null,"expired at 600s");
  Receive(empty+"|cow,8,20,0,1");
  state.sightings["cow/1"].Seen=DateTime.UtcNow.AddSeconds(-2);
  Receive(empty);
  CheckAnimal(View().Aim==null,"near target expires");
  Receive(far);Receive("");
  CheckAnimal(!View().HasPlayer&&View().Aim==null,"no stale guidance");
  Receive(empty);
  CheckAnimal(View().Aim.Historic,"short loss preserves memory");
  Receive(far);Receive("");
  Thread.Sleep(4100);
  Receive(empty);
  CheckAnimal(View().Aim==null,"long loss clears memory");
  Receive(far);Forget();Receive(empty);
  CheckAnimal(View().Aim==null,"world boundary");
 }
}
