$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 New-Item -ItemType Directory -Force build|Out-Null
 $vdir='build/verify'
 if(Test-Path $vdir){Remove-Item $vdir -Recurse -Force}
 dotnet build Verify.csproj -c Release -o $vdir
 if($LASTEXITCODE){throw "Verify"}
 $fixture=New-Item -ItemType Directory ("build/mining-"+[guid]::NewGuid())
 Copy-Item "$vdir/*" $fixture.FullName -Recurse
 Set-Content "$fixture/GeoScan.portable" "Isolated mining tests"
 & "$fixture/Verify.exe" fauna-state
 if($LASTEXITCODE){throw "Fauna state"}
 & "$fixture/Verify.exe" mining
 if($LASTEXITCODE){throw "Mining"}
 $dp=Start-Process -FilePath "$fixture/Verify.exe" -ArgumentList 'dialogs' -NoNewWindow -PassThru
 $null=$dp.Handle
 if(!$dp.WaitForExit(30000)){
  try{$dp.Kill();$dp.WaitForExit(5000)|Out-Null}catch{}
  throw "Dialogs timeout"
 }
 $dp.WaitForExit()
 if($dp.ExitCode){throw "Dialogs $($dp.ExitCode)"}
 Expand-Archive tests/profile-250.zip "$fixture/reference/mundos/m-REFERENCE/overworld"
 & "$fixture/Verify.exe" journey
 if($LASTEXITCODE){throw "Journey"}
 & "$vdir/Verify.exe" characterize
 if($LASTEXITCODE){throw "Radar characterization"}
 & "$vdir/Verify.exe" resume
 if($LASTEXITCODE){throw "Resume"}
 & "$vdir/Verify.exe" health
 if($LASTEXITCODE){throw "Health"}
 $run=[guid]::NewGuid()
 foreach($module in 'radar','fauna'){
  foreach($step in 'record','play'){
   & "$vdir/Verify.exe" $module $step $run
   if($LASTEXITCODE){throw "$module $step $LASTEXITCODE"}
  }
 }
} finally {Pop-Location}
