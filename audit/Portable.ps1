$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try{
 $dir=New-Item -ItemType Directory ("build/portable-test-"+[guid]::NewGuid())
 Expand-Archive dist/GeoScan-2.5.0-Portatil.zip $dir.FullName
 foreach($file in 'GeoScan.exe','GeoScanEngine.exe','LEIA-ME.md'){
  if((Get-FileHash "dist/GeoScan250/$file").Hash -ne (Get-FileHash "$dir/$file").Hash){throw $file}
 }
 if(!(Test-Path "$dir/GeoScan.portable") -or (Test-Path "$dir/Dados")){throw 'Portable data'}
 $check=New-Item -ItemType Directory "$dir/check"
 Set-Content "$check/GeoScan.portable" "Isolated portable check"
 $repo=(Resolve-Path .).Path
 @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <UseWindowsForms>true</UseWindowsForms>
    <PlatformTarget>x64</PlatformTarget>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$repo\GeoScan.csproj" />
  </ItemGroup>
</Project>
"@ | Set-Content "$check/PortableCheck.csproj" -Encoding utf8
 @'
using System;
using System.IO;
using System.Reflection;
class PortableTest{
 static int Main(){
  var here=AppDomain.CurrentDomain.BaseDirectory;
  var asm=Assembly.LoadFrom(Path.Combine(here,"GeoScan.dll"));
  var flags=BindingFlags.Static|BindingFlags.NonPublic;
  string root=(string)asm.GetType("Session").GetProperty("DataRoot",flags).GetValue(null,null);
  if(root!=Path.Combine(here,"Dados"))return 1;
  var pref=(string)asm.GetType("Unified").GetMethod("Preference",flags).Invoke(null,new object[]{"teste"});
  if(pref!=Path.Combine(root,"GeoScan","teste.txt"))return 2;
  Directory.CreateDirectory(Path.GetDirectoryName(pref));File.WriteAllText(pref,"teste");
  Console.WriteLine("PASS portable ZIP, SHA256, isolated settings and write (.NET "+Environment.Version+")");
  return 0;
 }
}
'@ | Set-Content "$check/Program.cs" -Encoding utf8
 $out="$check/out"
 dotnet build "$check/PortableCheck.csproj" -c Release -o $out
 if($LASTEXITCODE){throw 'compile'}
 Set-Content "$out/GeoScan.portable" "Isolated portable check"
 & "$out/PortableCheck.exe"
 if($LASTEXITCODE){throw "Portable $LASTEXITCODE"}
}finally{Pop-Location}
