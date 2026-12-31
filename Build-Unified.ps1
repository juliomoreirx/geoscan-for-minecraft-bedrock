param([switch]$TestPanel)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
 $framework="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
 $out=if($TestPanel){'build/preview'}else{'dist/GeoScan250'}
 $name=if($TestPanel){'GeoScanPreview'}else{'GeoScan'}
 New-Item -ItemType Directory -Force $out|Out-Null
 $app="$out/$name.exe"
 $engine="$out/GeoScanEngine.exe"
 $flags=@()
 if($TestPanel){
  $flags+='/define:PREVIEW'
  $profile=(Get-Content Bedrock.profile -Raw).Trim()
  clang++ "-DGEOSCAN_PACKAGE=$profile" -DGEOSCAN_PREVIEW -O3 -std=c++20 -static Engine.cpp -o "$out/PreviewEngine.exe"
  if($LASTEXITCODE){throw 'Preview engine'}
 }
 & "$framework/csc.exe" /nologo /target:winexe /main:Unified /win32manifest:GeoScan.manifest "/out:$app" /win32icon:src\GeoScan.ico "/lib:$framework\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,WindowsFormsIntegration.dll /resource:Bedrock.profile /resource:src/GeoScan.ico,GeoScan.ico @flags Unified.cs DeckView.cs DeckData.cs Expedition.cs DeathHistory.cs Voice.cs /r:System.Speech.dll Journey.cs Trips.cs Controls.cs WpfDialogs.cs MicroHud.cs WorldMenu.cs ShortcutMap.cs Session.cs EngineClient.cs Core\Navigation.cs Core\RadarRules.cs Core\Mining.cs Core\FaunaState.cs Core\Journey.cs Core\Places.cs Core\Recovery.cs Core\RadarSession.cs Health.cs src\Radar.cs fauna\Fauna.cs
 if($LASTEXITCODE){throw 'Unified'}
 Copy-Item build/GeoScanEngine.exe $engine -Force
 if(!$TestPanel){
  Copy-Item Unified.md "$out/LEIA-ME.md" -Force
  Compress-Archive -LiteralPath $app,$engine,"$out/LEIA-ME.md" -DestinationPath "$out.zip" -Force
  $portable="build/portable-"+[guid]::NewGuid()
  New-Item -ItemType Directory $portable | Out-Null
  Copy-Item -LiteralPath $app,$engine,"$out/LEIA-ME.md" -Destination $portable
  Set-Content "$portable/GeoScan.portable" "Dados locais ao lado do aplicativo" -Encoding utf8
  Compress-Archive -Path "$portable/*" -DestinationPath "dist/GeoScan-2.5.0-Portatil.zip" -Force
 }
}finally{Pop-Location}
