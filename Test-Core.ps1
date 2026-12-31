$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
 if(dotnet --list-sdks | Select-String '^10\.'){
  dotnet run --project CoreTests/CoreTests.csproj -c Release
 }else{
  # Runtime-only machine. Compile against the installed .NET 10 assemblies with PowerShell's Roslyn.
  $runtime=Get-ChildItem "$env:ProgramFiles/dotnet/shared/Microsoft.NETCore.App" -Directory -Filter '10.0.*'|Sort-Object {[version]$_.Name} -Descending|Select-Object -First 1
  if(!$runtime){throw 'Runtime .NET 10 ausente'}
  New-Item -ItemType Directory -Force build/core|Out-Null
  $libs=[Microsoft.CodeAnalysis.MetadataReference[]]@(Get-ChildItem $runtime.FullName -Filter '*.dll'|Where-Object { $_.Name -notlike '*.Native.dll' -and $_.Name -match '^(System\.|netstandard|mscorlib|Microsoft.CSharp)'}|ForEach-Object {[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($_.FullName)})
  foreach($part in 'GeoScan.Core','CoreTests'){
   $kind=if($part -eq 'CoreTests'){'ConsoleApplication'}else{'DynamicallyLinkedLibrary'}
   $folder=if($part -eq 'CoreTests'){'CoreTests'}else{'Core'}
   $trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@(Get-ChildItem $folder -Filter '*.cs' -File | ForEach-Object {
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($_.FullName))
   })
   $options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]$kind)
   $comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($part,$trees,[Microsoft.CodeAnalysis.MetadataReference[]]$libs,$options)
   $path=Join-Path $pwd "build/core/$part.dll"
   $stream=[IO.File]::Create($path)
   try{$result=$comp.Emit($stream)}finally{$stream.Dispose()}
   if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
   $libs+=[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path)
  }
  '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}'|Set-Content build/core/CoreTests.runtimeconfig.json -Encoding ascii
  dotnet build/core/CoreTests.dll
 }
 if($LASTEXITCODE){throw 'Core tests failed'}
}finally{Pop-Location}
