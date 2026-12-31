param([string]$Root=".",[string]$Label="after",[switch]$BenchOnly,[switch]$RenderOnly)
$ErrorActionPreference="Stop"
Push-Location $Root
try{
 $build="build/probe-$Label"
 New-Item -ItemType Directory -Force $build|Out-Null
 $fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
 & "$fx\csc.exe" /nologo "/lib:$fx\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,WindowsFormsIntegration.dll /main:Probe "/out:$build\Probe.exe" "$PSScriptRoot\Probe.cs" MicroHud.cs Unified.cs Controls.cs WpfDialogs.cs DeckView.cs DeckData.cs Expedition.cs DeathHistory.cs Voice.cs /r:System.Speech.dll Journey.cs Trips.cs /resource:Bedrock.profile /resource:src/GeoScan.ico,GeoScan.ico Core\Places.cs Core\Recovery.cs Core\RadarSession.cs WorldMenu.cs ShortcutMap.cs Health.cs EngineClient.cs Core\Navigation.cs Core\RadarRules.cs Core\Mining.cs Core\FaunaState.cs Core\Journey.cs Session.cs src\Radar.cs fauna\Fauna.cs
 if($LASTEXITCODE){throw 'compile'}
 # Session.DataRoot must never resolve to the player's installed profile.
 Set-Content -LiteralPath "$build/GeoScan.portable" -Value "Isolated test settings"
 New-Item -ItemType Directory -Force "$PSScriptRoot/evidence"|Out-Null
 if($RenderOnly){
  & "$build/Probe.exe" render |Tee-Object "$PSScriptRoot/evidence/$Label-render.txt"
  if($LASTEXITCODE){throw "render $LASTEXITCODE"}
  return
 }
 Copy-Item "$build/Probe.exe" "$build/GeoScanEngine.exe" -Force
 $rc=0
 if(!$BenchOnly){
 & "$build/Probe.exe" check |Tee-Object "$PSScriptRoot/evidence/$Label-check.txt"
 $rc=$LASTEXITCODE
 }
 & "$build/Probe.exe" bench |Tee-Object "$PSScriptRoot/evidence/$Label-alert.txt"
 if($LASTEXITCODE){throw 'benchmark'}
 if($rc){throw "$rc assertion(s) failed"}
}finally{Pop-Location}
