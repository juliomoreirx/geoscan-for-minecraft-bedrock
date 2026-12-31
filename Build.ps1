$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 $profile=(Get-Content Bedrock.profile -Raw).Trim()
 if($profile -notmatch '^Microsoft\.MinecraftUWP_[0-9.]+_x64__8wekyb3d8bbwe$'){throw "Perfil inválido"}
 New-Item -ItemType Directory -Force build|Out-Null
 clang++ "-DGEOSCAN_PACKAGE=$profile" -O3 -std=c++20 -static Engine.cpp -o build/GeoScanEngine.exe
 if($LASTEXITCODE){throw "Engine"}
 foreach($item in @(
  @{dir='GeoScanCidade';reader='locator';cpp='src/acquisition/locator.cpp';app='GeoScan';cs='src/Radar.cs';doc='RADAR.md';flags=@('/win32icon:src\GeoScan.ico')},
  @{dir='GeoScanFaunaModerno';reader='animals';cpp='fauna/animals.cpp';app='GeoScanFauna';cs='fauna/Fauna.cs';doc='fauna/LEIA-ME.txt';flags=@()}
 )){
  $out="dist/$($item.dir)"
  New-Item -ItemType Directory -Force $out | Out-Null
  $engine="$out/GeoScanEngine.exe"
  Copy-Item build/GeoScanEngine.exe $engine -Force
  $reader="$out/$($item.reader).exe"
  $app="$out/$($item.app).exe"
  clang++ "-DGEOSCAN_PACKAGE=$profile" -O3 -std=c++20 -static $item.cpp -o $reader
  if($LASTEXITCODE){throw $reader}
  $flags=@($item.flags)+@("/lib:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF","/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,WindowsFormsIntegration.dll","WpfDialogs.cs")
  if($item.reader -eq "locator"){$flags+=@("MicroHud.cs","WorldMenu.cs","ShortcutMap.cs")}
  & $csc /nologo /target:winexe "/out:$app" @flags /resource:Bedrock.profile Session.cs EngineClient.cs Core\Navigation.cs Core\RadarRules.cs Core\Mining.cs Core\FaunaState.cs Core\Journey.cs Core\Places.cs Core\Recovery.cs Core\RadarSession.cs Health.cs ($item.cs.Replace("/","\"))
  if($LASTEXITCODE){throw $app}
  $doc="$out/LEIA-ME$([IO.Path]::GetExtension($item.doc))"
  Copy-Item $item.doc $doc -Force
  Compress-Archive -LiteralPath $app,$reader,$doc,$engine -DestinationPath "$out.zip" -Force
 }
 ./Build-Unified.ps1
 ./Build-Installer.ps1
} finally {Pop-Location}
