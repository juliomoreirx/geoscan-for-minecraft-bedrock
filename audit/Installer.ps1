$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try{
 $folder=New-Item -ItemType Directory ("build/install-test-"+[guid]::NewGuid())
 $msi=(Resolve-Path dist/GeoScan-2.2.msi).Path
 $log=Join-Path $folder 'extract.log'
 $wi=New-Object -ComObject WindowsInstaller.Installer
 $db=$wi.OpenDatabase($msi,0)
 foreach($table in 'File','Shortcut','Registry','InstallExecuteSequence','Media','Icon'){
  $view=$db.OpenView(('SELECT * FROM '+[char]96+$table+[char]96))
  $view.Execute();$n=0
  while($view.Fetch()){$n++}
  $view.Close()
  if(!$n){throw "Missing $table"}
  Write-Output "$table $n"
 }
 $proc=Start-Process msiexec.exe -ArgumentList "/a ""$msi"" /qn /norestart TARGETDIR=""$folder"" /L*v ""$log""" -WindowStyle Hidden -Wait -PassThru
 if($proc.ExitCode){
  Select-String -Path $log -Pattern 'error [0-9]|valor de retorno 3|Return value 3'|Select-Object -Last 6
  throw "Extraction code $($proc.ExitCode) $log"
 }
 foreach($name in 'GeoScan.exe','GeoScanEngine.exe','LEIA-ME.md'){
  $installed=Get-ChildItem $folder -File -Recurse -Filter $name
  if(!$installed -or (Get-FileHash $installed.FullName).Hash -ne (Get-FileHash "dist/GeoScan22/$name").Hash){throw "MSI $name"}
  Write-Output "PASS extract and SHA256 $name"
 }
}finally{Pop-Location}
