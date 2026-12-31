$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try{
 $dir=New-Item -ItemType Directory ("build/portable-test-"+[guid]::NewGuid())
 Expand-Archive dist/GeoScan-2.4.3-Portatil.zip $dir.FullName
 foreach($file in 'GeoScan.exe','GeoScanEngine.exe','LEIA-ME.md'){
  if((Get-FileHash "dist/GeoScan243/$file").Hash -ne (Get-FileHash "$dir/$file").Hash){throw $file}
 }
 if(!(Test-Path "$dir/GeoScan.portable") -or (Test-Path "$dir/Dados")){throw 'Portable data'}
 @'
using System;
using System.IO;
using System.Reflection;
class PortableTest{
 static int Main(){
  var here=AppDomain.CurrentDomain.BaseDirectory;
  var asm=Assembly.LoadFrom(Path.Combine(here,"GeoScan.exe"));
  var flags=BindingFlags.Static|BindingFlags.NonPublic;
  string root=(string)asm.GetType("Session").GetProperty("DataRoot",flags).GetValue(null,null);
  if(root!=Path.Combine(here,"Dados"))return 1;
  var pref=(string)asm.GetType("Unified").GetMethod("Preference",flags).Invoke(null,new object[]{"teste"});
  if(pref!=Path.Combine(root,"GeoScan","teste.txt"))return 2;
  Directory.CreateDirectory(Path.GetDirectoryName(pref));File.WriteAllText(pref,"teste");
  Console.WriteLine("PASS portable ZIP, SHA256, isolated settings and write");
  return 0;
 }
}
'@ | Set-Content "$dir\Test.cs"
 & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo "/out:$dir\Test.exe" "$dir\Test.cs"
 if($LASTEXITCODE){throw 'compile'}
 & "$dir\Test.exe"
 if($LASTEXITCODE){throw "Portable $LASTEXITCODE"}
}finally{Pop-Location}

