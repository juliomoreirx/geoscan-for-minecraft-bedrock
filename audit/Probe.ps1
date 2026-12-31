param([string]$Root=".",[string]$Label="after",[switch]$BenchOnly,[switch]$RenderOnly)
$ErrorActionPreference="Stop"
Push-Location $Root
try{
 $build="build/probe-$Label"
 if(Test-Path $build){Remove-Item $build -Recurse -Force}
 New-Item -ItemType Directory -Force $build|Out-Null
 dotnet build "$PSScriptRoot\Probe.csproj" -c Release -o $build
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
