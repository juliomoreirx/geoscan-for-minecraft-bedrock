$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 New-Item -ItemType Directory -Force build|Out-Null
 & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /define:GEOSCAN_VERIFY "/lib:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,WindowsFormsIntegration.dll /main:Verify /out:build\Verify.exe MicroHud.cs Unified.cs Controls.cs WpfDialogs.cs DialogTests.cs DeckView.cs DeckData.cs Expedition.cs DeathHistory.cs Voice.cs /r:System.Speech.dll Journey.cs Trips.cs /resource:Bedrock.profile /resource:src/GeoScan.ico,GeoScan.ico Core\Places.cs Core\Recovery.cs Core\RadarSession.cs WorldMenu.cs ShortcutMap.cs Health.cs HealthTests.cs MiningTests.cs FaunaTests.cs JourneyTests.cs CoreTests\RadarCharacterization.cs ResumeTests.cs InputTests.cs EngineClient.cs Core\Navigation.cs Core\RadarRules.cs Core\Mining.cs Core\FaunaState.cs Core\Journey.cs EngineTests.cs Session.cs Verify.cs src\Radar.cs fauna\Fauna.cs
 if($LASTEXITCODE){throw "Verify"}
 $fixture=New-Item -ItemType Directory ("build/mining-"+[guid]::NewGuid())
 Copy-Item build/Verify.exe $fixture.FullName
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
 ./build/Verify.exe characterize
 if($LASTEXITCODE){throw "Radar characterization"}
 ./build/Verify.exe resume
 if($LASTEXITCODE){throw "Resume"}
 ./build/Verify.exe health
 if($LASTEXITCODE){throw "Health"}
 $run=[guid]::NewGuid()
 foreach($module in 'radar','fauna'){
  foreach($step in 'record','play'){
   ./build/Verify.exe $module $step $run
   if($LASTEXITCODE){throw "$module $step $LASTEXITCODE"}
  }
 }
} finally {Pop-Location}
