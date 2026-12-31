param([switch]$TestPanel)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
 $out=if($TestPanel){'build/preview'}else{'dist/GeoScan250'}
 $name=if($TestPanel){'GeoScanPreview'}else{'GeoScan'}
 New-Item -ItemType Directory -Force $out|Out-Null
 $app="$out/$name.exe"
 $engine="$out/GeoScanEngine.exe"
 $props=@('-c','Release','-r','win-x64','--self-contained','false','-p:PublishSingleFile=true')
 if($TestPanel){
  $props+='-p:GeoScanPreview=true'
  $profile=(Get-Content Bedrock.profile -Raw).Trim()
  clang++ "-DGEOSCAN_PACKAGE=$profile" -DGEOSCAN_PREVIEW -O3 -std=c++20 -static Engine.cpp -o "$out/PreviewEngine.exe"
  if($LASTEXITCODE){throw 'Preview engine'}
 }
 $pub="build/publish-$name"
 if(Test-Path $pub){Remove-Item $pub -Recurse -Force}
 dotnet publish GeoScan.csproj @props -o $pub
 if($LASTEXITCODE){throw 'Unified'}
 Copy-Item "$pub/$name.exe" $app -Force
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
