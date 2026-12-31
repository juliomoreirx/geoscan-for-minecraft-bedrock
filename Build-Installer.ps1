$ErrorActionPreference='Stop'
$release='2.5.0'
$dir=New-Item -ItemType Directory (Join-Path $PSScriptRoot ("build/msi-"+[guid]::NewGuid()))
Push-Location $dir.FullName
try{
 $files='GeoScan.exe','GeoScanEngine.exe','LEIA-ME.md'
 $source=Join-Path $PSScriptRoot 'dist/GeoScan250'
 $cab=@('.OPTION EXPLICIT','.Set CabinetNameTemplate=core.cab','.Set DiskDirectoryTemplate=.','.Set CompressionType=MSZIP','.Set Cabinet=on','.Set Compress=on','.Set MaxDiskSize=0')
 for($i=0;$i -lt 3;$i++){$cab+='"'+(Join-Path $source $files[$i])+'" F'+$i}
 $cab|Set-Content core.ddf -Encoding ascii
 & makecab.exe /F core.ddf |Out-Null
 if($LASTEXITCODE){throw 'CAB'}
 $wi=New-Object -ComObject WindowsInstaller.Installer
 $msi=Join-Path $pwd 'GeoScan-2.5.0.msi'
 $db=$wi.OpenDatabase($msi,3)
 function Invoke-MsiStatement([string]$sql,$record=$null){
  try{$view=$db.OpenView($sql)
   if($record){$view.Execute($record)}else{$view.Execute()}
   $view.Close()
  }catch{throw "$sql $_"}
 }
 $columns=@{_Streams='(~Name~,~Data~)'}
 function Add-MsiTable($name,$cols,$pk){
  $columns[$name]='('+(($cols.Split(',')|ForEach-Object{'~'+$_.Split(':')[0]+'~'}) -join ',')+')'
  $spec=foreach($col in $cols.Split(',')){
   $a=$col.Split(':');$kind=$a[1]
   $type=if($kind -eq 'i'){'SHORT'}elseif($kind -eq 'l'){'LONG'}elseif($kind -eq 'b'){'OBJECT'}else{"CHAR($kind)"}
   $def='~'+$a[0]+'~ '+$type
   if($a.Length -gt 2){$def+=' NOT NULL'}
   $def
  }
  Invoke-MsiStatement (('CREATE TABLE ~'+$name+'~ ('+($spec -join ', ')+' PRIMARY KEY ~'+$pk+'~)').Replace('~',[char]96))
 }
 function Add-MsiRow($name,[array]$values){
  $r=$wi.CreateRecord($values.Count)
  for($j=0;$j -lt $values.Count;$j++){
   if($null -ne $values[$j]){$r.GetType().InvokeMember('StringData','SetProperty',$null,$r,@(($j+1),[string]$values[$j]))}
  }
  Invoke-MsiStatement ('INSERT INTO '+[char]96+$name+[char]96+' '+$columns[$name].Replace('~',[char]96)+' VALUES ('+((@('?')*$values.Count) -join ',')+')') $r
 }
 function Add-MsiBinary($table,$name,$path){
  $r=$wi.CreateRecord(2)
  $r.GetType().InvokeMember('StringData','SetProperty',$null,$r,@(1,$name))
  $r.SetStream(2,$path)
  Invoke-MsiStatement ('INSERT INTO '+[char]96+$table+[char]96+' '+$columns[$table].Replace('~',[char]96)+' VALUES (?,?)') $r
 }
 $s=$db.SummaryInformation(20)
 $meta=@{2='Installation Database';3='GeoScan 2.5.0';4='GeoScan';7='x64;1046';9=[guid]::NewGuid().ToString('B').ToUpper();14=500;15=10;18='GeoScan'}
 foreach($key in $meta.Keys){$s.GetType().InvokeMember('Property','SetProperty',$null,$s,@($key,$meta[$key]))}
 $s.Persist()
 Add-MsiTable Property 'Property:72:x,Value:0:x' Property
 # Derived from the version, so a new release can never reuse the previous code.
 $md5=[Security.Cryptography.MD5]::Create()
 $productCode=([guid]::new($md5.ComputeHash([Text.Encoding]::UTF8.GetBytes("GeoScan/$release")))).ToString('B').ToUpperInvariant()
 $props=@{ProductName='GeoScan';Manufacturer='GeoScan';ProductLanguage='1046';ProductVersion=$release;ProductCode=$productCode;UpgradeCode='{7172E096-E938-4458-899F-B36CC55C5204}';ARPPRODUCTICON='GeoScan.ico';INSTALLLEVEL='1';SecureCustomProperties='GS_PREVIOUS;GS_NEWER';MSIRESTARTMANAGERCONTROL='Disable'}
 foreach($key in $props.Keys){Add-MsiRow Property @($key,$props[$key])}
 $version=(Get-Item (Join-Path $source 'GeoScan.exe')).VersionInfo.FileVersion
 if([Version]$version -ne [version]($props.ProductVersion+'.0')){throw "Build version mismatch"}
 Add-MsiTable Upgrade 'UpgradeCode:38:x,VersionMin:20,VersionMax:20,Language:255,Attributes:l:x,Remove:255,ActionProperty:72:x' 'UpgradeCode~,~VersionMin~,~VersionMax~,~Language~,~Attributes'
 Add-MsiRow Upgrade @($props.UpgradeCode,'2.1.0',$props.ProductVersion,$null,256,$null,'GS_PREVIOUS')
 Add-MsiRow Upgrade @($props.UpgradeCode,$props.ProductVersion,$null,$null,2,$null,'GS_NEWER')
 Add-MsiTable LaunchCondition 'Condition:255:x,Description:255:x' 'Condition'
 Add-MsiRow LaunchCondition @('Installed OR NOT GS_NEWER','Uma versão mais recente do GeoScan já está instalada.')
 Add-MsiRow LaunchCondition @('Installed OR (VersionNT64 AND NOT ALLUSERS)','O GeoScan requer Windows de 64 bits e instalação para o usuário atual.')
 Add-MsiTable Directory 'Directory:72:x,Directory_Parent:72,DefaultDir:255:x' Directory
 Add-MsiRow Directory @('TARGETDIR',$null,'SourceDir')
 Add-MsiRow Directory @('LocalAppDataFolder','TARGETDIR','.')
 Add-MsiRow Directory @('ProgramMenuFolder','TARGETDIR','.')
 Add-MsiRow Directory @('UserPrograms','LocalAppDataFolder','Programs')
 Add-MsiRow Directory @('INSTALLDIR','UserPrograms','GeoScan')
 Add-MsiTable Feature 'Feature:38:x,Feature_Parent:38,Title:64,Description:255,Display:i,Level:i:x,Directory_:72,Attributes:i:x' Feature
 Add-MsiRow Feature @('Main',$null,'GeoScan',$null,1,1,'INSTALLDIR',0)
 Add-MsiTable Component 'Component:72:x,ComponentId:38,Directory_:72:x,Attributes:i:x,Condition:255,KeyPath:72' Component
 Add-MsiRow Component @('App','{595F4CE2-C7DF-4198-B3AA-45CA17D7A5EA}','INSTALLDIR',260,$null,'Installed')
 Add-MsiTable FeatureComponents 'Feature_:38:x,Component_:72:x' 'Feature_~,~Component_'
 Add-MsiRow FeatureComponents @('Main','App')
 Add-MsiTable Registry 'Registry:72:x,Root:i:x,Key:255:x,Name:255,Value:0,Component_:72:x' Registry
 Add-MsiRow Registry @('Installed',1,'Software\GeoScan\Installer','Location','[INSTALLDIR]','App')
 Add-MsiTable File 'File:72:x,Component_:72:x,FileName:255:x,FileSize:l:x,Version:72,Language:20,Attributes:i,Sequence:i:x' File
 for($i=0;$i -lt 3;$i++){
  $file=Get-Item (Join-Path $source $files[$i])
  $name=if($i -eq 1){'GSEngine.exe|GeoScanEngine.exe'}else{$file.Name}
  $fileVersion=if($i -eq 0){$version}else{$null}
  Add-MsiRow File @("F$i",'App',$name,$file.Length,$fileVersion,$null,512,($i+1))
 }
 Add-MsiTable Media 'DiskId:i:x,LastSequence:i:x,DiskPrompt:64,Cabinet:255,VolumeLabel:32,Source:72' DiskId
 Add-MsiRow Media @(1,3,$null,'#core.cab',$null,$null)
 Add-MsiBinary _Streams 'core.cab' "$pwd\core.cab"
 Add-MsiTable Icon 'Name:72:x,Data:b:x' Name
 Add-MsiBinary Icon 'GeoScan.ico' "$PSScriptRoot\src\GeoScan.ico"
 Add-MsiTable Shortcut 'Shortcut:72:x,Directory_:72:x,Name:128:x,Component_:72:x,Target:72:x,Arguments:255,Description:255,Hotkey:i,Icon_:72,IconIndex:i,ShowCmd:i,WkDir:72' Shortcut
 Add-MsiRow Shortcut @('Launch','ProgramMenuFolder','GeoScan','App','[#F0]',$null,'GeoScan 2.5.0',$null,'GeoScan.ico',0,1,'INSTALLDIR')
 Add-MsiTable InstallExecuteSequence 'Action:72:x,Condition:255,Sequence:i' Action
 $n=0
 foreach($action in 'CostInitialize','FileCost','CostFinalize','InstallValidate','InstallInitialize','ProcessComponents','UnpublishFeatures','RemoveShortcuts','RemoveRegistryValues','RemoveFiles','InstallFiles','CreateShortcuts','WriteRegistryValues','RegisterUser','RegisterProduct','PublishFeatures','PublishProduct','InstallFinalize'){
  $n+=100;Add-MsiRow InstallExecuteSequence @($action,$null,$n)
 }
 Add-MsiRow InstallExecuteSequence @('FindRelatedProducts','NOT Installed',25)
 Add-MsiRow InstallExecuteSequence @('LaunchConditions',$null,50)
 Add-MsiRow InstallExecuteSequence @('RemoveExistingProducts','GS_PREVIOUS AND NOT Installed',550)
 Add-MsiTable AdminExecuteSequence 'Action:72:x,Condition:255,Sequence:i' Action
 $n=0
 foreach($action in 'CostInitialize','FileCost','CostFinalize','InstallValidate','InstallInitialize','InstallAdminPackage','InstallFiles','InstallFinalize'){
  $n+=100;Add-MsiRow AdminExecuteSequence @($action,$null,$n)
 }
 $db.Commit()
 Copy-Item $msi "$PSScriptRoot\dist\GeoScan-2.5.0.msi" -Force
}finally{Pop-Location}
