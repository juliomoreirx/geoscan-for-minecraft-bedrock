using GeoScan.Core;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;

sealed class RouteDb:IDisposable,ITrailStore {
 const string Lib="winsqlite3.dll";
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_open16(string name,out IntPtr db);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int n,out IntPtr stmt,IntPtr tail);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_bind_text16(IntPtr stmt,int i,string text,int n,IntPtr destructor);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_int(IntPtr stmt,int i);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int i);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
 IntPtr db;
 internal const int MaxVisits=8192,MaxIncidents=32;
 internal RouteDb(Places world){
  if(world==null)throw new InvalidOperationException("Escolha o perfil do mundo em Lugares.");
  world.Create();
  try{
   if(sqlite3_open16(Path.Combine(Path.GetDirectoryName(world.Home),"lugares.sqlite"),out db)!=0)throw new IOException("Não foi possível abrir os lugares.");
   Run("PRAGMA max_page_count=1024");
   Run("CREATE TABLE IF NOT EXISTS incidents(id INTEGER PRIMARY KEY,stamp INTEGER,x INTEGER,y INTEGER,z INTEGER,cut INTEGER,wx INTEGER,wy INTEGER,wz INTEGER,event INTEGER)");
   Run("CREATE TABLE IF NOT EXISTS visits(id INTEGER PRIMARY KEY,x INTEGER,y INTEGER,z INTEGER,stamp INTEGER,cut INTEGER)");
   Run("CREATE TABLE IF NOT EXISTS pins(id INTEGER PRIMARY KEY, x INTEGER,y INTEGER,z INTEGER,name TEXT UNIQUE,fav INTEGER DEFAULT 0)");
   Run("CREATE TABLE IF NOT EXISTS steps(id INTEGER PRIMARY KEY,x INTEGER,y INTEGER,z INTEGER)");
  }catch{Dispose();throw;}
 }
 public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
 void Run(string sql,Action<IntPtr> read=null,string text=null){
  IntPtr s;
  if(sqlite3_prepare16_v2(db,sql,-1,out s,IntPtr.Zero)!=0)throw new IOException("Falha ao abrir a tabela de lugares.");
  try{
   if(text!=null&&sqlite3_bind_text16(s,1,text,-1,new IntPtr(-1))!=0)throw new IOException("Nome inválido.");
   int rc;while((rc=sqlite3_step(s))==100)if(read!=null)read(s);
   if(rc!=101)throw new IOException(rc==19?"Esse nome já existe.":"Falha de leitura ou gravação nos lugares.");
  }finally{sqlite3_finalize(s);}
 }
 static int[] Point(IntPtr s){
  var a=new[]{sqlite3_column_int(s,1),sqlite3_column_int(s,2),sqlite3_column_int(s,3)};
  if(Math.Abs((long)a[0])>300000||Math.Abs((long)a[2])>300000||a[1]<-64||a[1]>319)throw new InvalidDataException("Posição inválida.");
  return a;
 }
 static string Label(string text){
  var clean=(text??"").Trim().Normalize();
  if(clean.Length<1||clean.Length>40||clean.Any(Char.IsControl))throw new ArgumentException("Digite um nome de 1 a 40 caracteres.");
  return clean;
 }
 internal List<Pin> List(){
  var items=new List<Pin>();
  Run("SELECT id,x,y,z,name,fav FROM pins ORDER BY fav DESC,name COLLATE NOCASE LIMIT 128",s=>items.Add(new Pin{Id=sqlite3_column_int(s,0),At=Point(s),Name=Label(Marshal.PtrToStringUni(sqlite3_column_text16(s,4))),Favorite=sqlite3_column_int(s,5)!=0}));
  return items;
 }
 internal void Add(string name,int[] p){
  if(List().Count>=128)throw new InvalidOperationException("Limite de 128 lugares por perfil e dimensão.");
  Run("INSERT INTO pins(x,y,z,name) VALUES("+String.Join(",",p)+",?)",null,Label(name));
 }
 internal void Rename(int id,string name){Run("UPDATE pins SET name=? WHERE id="+id,null,Label(name));}
 internal void Star(int id){Run("UPDATE pins SET fav=1-fav WHERE id="+id);}
 internal void Remove(int id){Run("DELETE FROM pins WHERE id="+id);}
 public List<int[]> Read(){
  var result=new List<int[]>();Run("SELECT id,x,y,z FROM steps ORDER BY id LIMIT 2048",s=>result.Add(Point(s)));return result;
 }
 internal void Save(int index,int[] p){
  Run("INSERT OR REPLACE INTO steps VALUES("+index+","+String.Join(",",p)+")");
 }
 internal List<long> Events(){
  var result=new List<long>();
  Run("SELECT DISTINCT event FROM incidents ORDER BY event DESC LIMIT 32",s=>result.Add(long.Parse(Marshal.PtrToStringUni(sqlite3_column_text16(s,0)))));
  return result;
 }
 internal void Capture(List<Visit> points){
  Run("BEGIN IMMEDIATE");
  try{
   // Make room by dropping the oldest events.
   Run("DELETE FROM incidents WHERE event IN (SELECT DISTINCT event FROM incidents ORDER BY event DESC LIMIT -1 OFFSET "+(MaxIncidents-1)+")");
   foreach(var v in points){
    string xyz=v.Danger==null?"NULL,NULL,NULL":String.Join(",",v.Danger);
    Run("INSERT INTO incidents(stamp,x,y,z,cut,wx,wy,wz,event) VALUES("+v.Time+","+String.Join(",",v.At)+","+(v.Break?1:0)+","+xyz+","+points.Last().Time+")");
   }
   Run("COMMIT");
  }catch{Run("ROLLBACK");throw;}
 }
 internal List<Visit> Incident(long key){
  var result=new List<Visit>();
  Run("SELECT id,x,y,z,stamp,cut,wx,wy,wz FROM incidents WHERE event="+key+" ORDER BY id LIMIT 601",s=>{
   long t=long.Parse(Marshal.PtrToStringUni(sqlite3_column_text16(s,4)));
   int[] danger=sqlite3_column_text16(s,6)==IntPtr.Zero?null:new[]{sqlite3_column_int(s,6),sqlite3_column_int(s,7),sqlite3_column_int(s,8)};
   result.Add(new Visit{At=Point(s),Time=t,Break=sqlite3_column_int(s,5)!=0,Danger=danger});
  });
  return result;
 }
 internal List<Visit> Map(){
  var result=new List<Visit>();
  Run("SELECT id,x,y,z,stamp,cut FROM visits ORDER BY id LIMIT 8192",s=>result.Add(new Visit{At=Point(s),Time=sqlite3_column_int(s,4)*1000L,Break=sqlite3_column_int(s,5)!=0}));
  if(result.Count==0)foreach(var at in Read())result.Add(new Visit{At=at});
  return result;
 }
 internal void VisitPoint(int[] p,bool cut){
  int n=0;Run("SELECT count(*) FROM visits",s=>n=sqlite3_column_int(s,0));
  if(n>=MaxVisits)Run("DELETE FROM visits WHERE id IN (SELECT id FROM visits ORDER BY id LIMIT "+(n-MaxVisits+1)+")");
  Run("INSERT INTO visits(x,y,z,stamp,cut) VALUES("+String.Join(",",p)+",strftime('%s','now'),"+(cut?1:0)+")");
 }
 internal void ClearSteps(){Run("DELETE FROM steps");}
 internal void ClearMap(){Run("DELETE FROM visits");}
 internal void ClearIncidents(){Run("DELETE FROM incidents");}
 // One transaction per step: a single disk sync, and map and trail stay consistent.
 public void Step(int index,int[] p,bool cut){
  Run("BEGIN IMMEDIATE");
  try{VisitPoint(p,cut);Save(index,p);Run("COMMIT");}catch{Run("ROLLBACK");throw;}
 }
 public void Start(int[] p){
  Run("BEGIN IMMEDIATE");
  try{VisitPoint(p,true);Run("DELETE FROM steps");Save(0,p);Run("COMMIT");}catch{Run("ROLLBACK");throw;}
 }
}
