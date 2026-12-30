using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

sealed class Places {
 readonly string root,folder;
 public Places InDimension(int dim){return new Places(folder,Name,dim);}
 public readonly string Name;
 public readonly int Dimension;
 public static string Normalize(string name){
  name=(name??"").Trim().Normalize();
  if(!Regex.IsMatch(name,@"^[\p{L}\p{N}][\p{L}\p{N} _-]{0,47}$"))
   throw new ArgumentException("Use de 1 a 48 letras, números, espaços, hífens ou sublinhados.");
  return name.ToUpperInvariant();
 }
 public Places(string folder,string world,int dimension){
  if(dimension<0||dimension>2)throw new ArgumentException("Dimensão inválida");
  this.folder=folder;Name=Normalize(world);Dimension=dimension;
  root=Path.Combine(folder,"mundos","m-"+Name,new[]{"overworld","nether","end"}[dimension]);
 }
 public static string[] List(string folder){
  var result=new List<string>();var dir=Path.Combine(folder,"mundos");
  if(Directory.Exists(dir))foreach(string path in Directory.GetDirectories(dir,"m-*")){
   var name=Path.GetFileName(path).Substring(2);
   try{if(name==Normalize(name))result.Add(name);}catch(ArgumentException){}
  }
  result.Sort();return result.ToArray();
 }
 public string Home {get{return Path.Combine(root,"base.txt");}}
 public string Manual {get{return Path.Combine(root,"manual.txt");}}
 public string Death {get{return Path.Combine(root,"ultima-morte.csv");}}
 public void Create(){Directory.CreateDirectory(root);}
 public static void Write(string file,string content){
  if(file==null)return;
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(temp,content,new UTF8Encoding(false));
   if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public void SaveHome(int[] point){
  Write(Home,point==null?"":String.Join(",",point));
 }
 public int[] ReadHome(){
  if(!File.Exists(Home))return null;
  string data=File.ReadAllText(Home);if(data=="")return null;
  string[] fields=data.Split(',');var pos=new int[3];
  if(fields.Length!=3)throw new InvalidDataException("Base danificada.");
  for(int i=0;i<3;i++)if(!int.TryParse(fields[i],out pos[i])||Math.Abs((long)pos[i])>300000)
   throw new InvalidDataException("Coordenada de base inválida.");
  if(pos[1]<-64||pos[1]>319)throw new InvalidDataException("Altura inválida.");
  return pos;
 }
 public void Import(string legacy){
  if(File.Exists(Death))throw new IOException("Já há um registro de morte neste perfil.");
  string line=File.ReadAllText(legacy).Trim();
  var v=line.Split(',');int n;
  if(v.Length!=5||v[0]!="death"||v[4]!=Dimension.ToString())throw new InvalidDataException("Arquivo ou dimensão incompatível.");
  for(int i=1;i<4;i++)if(!int.TryParse(v[i],out n)||Math.Abs((long)n)>(i==2?2048:30000000))
   throw new InvalidDataException("Coordenada inválida.");
  Write(Death,line);
 }
}
