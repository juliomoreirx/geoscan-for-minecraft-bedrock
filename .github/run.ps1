param([string]$Script)
# Runs a repository script and publishes the end of its output as an annotation.
$log = @()
$code = 0
try {
  & pwsh -NoProfile -File "./$Script" 2>&1 | ForEach-Object { $line = "$_"; $log += $line; Write-Host $line }
  $code = $LASTEXITCODE
} catch { $log += "$_"; $code = 1 }
$tail = ($log | Select-Object -Last 30) -join '%0A'
if ($code) { Write-Host "::error title=$Script::$tail"; exit $code }
Write-Host "::notice title=$Script::$tail"
