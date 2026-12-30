$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try{
 $folder=New-Item -ItemType Directory ("build/install-test-"+[guid]::NewGuid())
 $msi=(Resolve-Path dist/GeoScan-2.4.1.msi).Path
 $log=Join-Path $folder 'extract.log'
 $wi=New-Object -ComObject WindowsInstaller.Installer
 $db=$wi.OpenDatabase($msi,0)
 foreach($table in 'File','Shortcut','Registry','InstallExecuteSequence','Media','Icon','Upgrade','LaunchCondition'){
  $view=$db.OpenView(('SELECT * FROM '+[char]96+$table+[char]96))
  $view.Execute();$n=0
  while($view.Fetch()){$n++}
  $view.Close()
  if(!$n){throw "Missing $table"}
  Write-Output "$table $n"
 }
 # Evaluate the real package without installing, registering, or removing a product.
 $wi.GetType().InvokeMember('UILevel','SetProperty',$null,$wi,@(2))
 $pkg=$wi.OpenPackage($msi,1)
 function Read-InstallerField($field,$key){
  $pkg.GetType().InvokeMember($field,'GetProperty',$null,$pkg,@($key))
 }
 if((Read-InstallerField Property ProductVersion) -ne '2.4.1' -or (Read-InstallerField Property ALLUSERS)){throw 'Scope or version'}
 if((Read-InstallerField Property ProductCode) -eq '{A73C9D61-E92B-4CA9-B597-0988577CD660}'){throw 'ProductCode reused'}
 if((Read-InstallerField Property UpgradeCode) -ne '{7172E096-E938-4458-899F-B36CC55C5204}'){throw 'Upgrade family changed'}
 foreach($action in 'LaunchConditions','CostInitialize','FileCost','CostFinalize'){
  if($pkg.DoAction($action) -ne 1){throw "MSI $action"}
 }
 $target=(Read-InstallerField TargetPath INSTALLDIR).TrimEnd('\')
 if($target -ne (Join-Path $env:LOCALAPPDATA 'Programs\GeoScan')){throw 'Unexpected install directory'}
 if((Read-InstallerField TargetPath ProgramMenuFolder).TrimEnd('\') -ne [Environment]::GetFolderPath('Programs').TrimEnd('\')){throw 'Unexpected shortcut directory'}
 Write-Output 'PASS per-user target, start menu and dry-run costing'
 foreach($case in 'GS_PREVIOUS','GS_NEWER'){
  $pkg.GetType().InvokeMember('Property','SetProperty',$null,$pkg,@($case,'{A73C9D61-E92B-4CA9-B597-0988577CD660}'))
  $ok=$pkg.DoAction('LaunchConditions')
  if(($case -eq 'GS_NEWER' -and $ok -eq 1) -or ($case -eq 'GS_PREVIOUS' -and $ok -ne 1)){throw "Unexpected launch decision $case $ok"}
  Write-Output "PASS simulated $case launch result $ok"
  $pkg.GetType().InvokeMember('Property','SetProperty',$null,$pkg,@($case,''))
 }
 $proc=Start-Process msiexec.exe -ArgumentList "/a ""$msi"" /qn /norestart TARGETDIR=""$folder"" /L*v ""$log""" -WindowStyle Hidden -Wait -PassThru
 if($proc.ExitCode){
  Select-String -Path $log -Pattern 'error [0-9]|valor de retorno 3|Return value 3'|Select-Object -Last 6
  throw "Extraction code $($proc.ExitCode) $log"
 }
 foreach($name in 'GeoScan.exe','GeoScanEngine.exe','LEIA-ME.md'){
  $installed=Get-ChildItem $folder -File -Recurse -Filter $name
  if(!$installed -or (Get-FileHash $installed.FullName).Hash -ne (Get-FileHash "dist/GeoScan241/$name").Hash){throw "MSI $name"}
  Write-Output "PASS extract and SHA256 $name"
 }
}finally{Pop-Location}
