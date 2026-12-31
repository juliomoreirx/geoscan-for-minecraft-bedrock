$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $profile=(Get-Content Bedrock.profile -Raw).Trim()
 if($profile -notmatch '^Microsoft\.MinecraftUWP_[0-9.]+_x64__8wekyb3d8bbwe$'){throw "Perfil inválido"}
 New-Item -ItemType Directory -Force build|Out-Null
 clang++ "-DGEOSCAN_PACKAGE=$profile" -O3 -std=c++20 -static Engine.cpp -o build/GeoScanEngine.exe
 if($LASTEXITCODE){throw "Engine"}
 ./Build-Unified.ps1
 ./Build-Installer.ps1
} finally {Pop-Location}
