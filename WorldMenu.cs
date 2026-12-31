using GeoScan.Core;
using System;
using System.IO;

partial class Radar {
 readonly RadarSession session=new RadarSession();
 Places places {get{return session.places;}}
 int generation {get{return session.generation;}}
 internal string SuspendedWorld {get{return session.SuspendedWorld;}}
 void Suspend(){
  session.Suspend(SetWorld);
  if(AlertChanged!=null)AlertChanged();
 }
 internal void Discontinuity(){Suspend();}
 internal void Resume(){
  if(SuspendedWorld==null)return;
  session.Resume(health.State==Health.Live&&health.Fresh,SetWorld);
  ReopenRoute();
  if(AlertChanged!=null)AlertChanged();
 }
 partial void ReopenRoute();
 partial void ChangeRoute();
 partial void StartHistory();
 partial void Recognize(System.Collections.Generic.List<string[]> rows);
 partial void MoveRoute(int[] pos,bool death);
 void ClearDestination(){session.ClearDestination();}
 void SetWorld(Places world){
  session.SetWorld(world,()=>ChangeRoute(),()=>StartHistory());
  away=showTrail=showDrops=showSites=false;
  drops=new Drops();arrival.Reset();chosen=null;
 }
 bool ReadDeath(string[] row){return session.ReadDeath(row);}
 internal int ReadLegacyDeathDimension(out string legacy){
  legacy=Path.Combine(prefsDir,"ultima-morte.csv");
  var fields=File.ReadAllText(legacy).Trim().Split(',');
  int dim;
  if(fields.Length!=5||!int.TryParse(fields[4],out dim)||dim<0||dim>2)throw new InvalidDataException("Morte antiga inválida.");
  return dim;
 }
}
