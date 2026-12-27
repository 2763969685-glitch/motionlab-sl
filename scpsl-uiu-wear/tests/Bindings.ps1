param([Parameter(Mandatory=$true)][string]$Managed, [string]$DotNet='dotnet')
$ErrorActionPreference='Stop'
$managedDir=(Resolve-Path $Managed).Path
$target=if(Test-Path "$managedDir/Northwood.SCPSL.dll"){'SL15'}else{'SL14'}
$dn=(Get-Command $DotNet -CommandType Application | Select-Object -First 1).Source
$sdk=& $dn --list-sdks | Where-Object {$_ -match '^\d+\.\d+\.\d+ \['} | Select-Object -Last 1
if(!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'A .NET SDK with Roslyn is required'}
$compiler=Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
Push-Location "$PSScriptRoot/.."
try{
    $out="bin/$target"
    $refs='mscorlib','System','System.Core','netstandard'|ForEach-Object {"/reference:$managedDir/$_.dll"}
    & $dn $compiler /nologo /noconfig /nostdlib+ /langversion:latest /utf8output /target:exe "/out:$out/CheckBindings.exe" $refs tests/CheckBindings.cs
    if($LASTEXITCODE){throw 'Compile failed'}
    [IO.File]::WriteAllText((Join-Path (Resolve-Path $out) 'CheckBindings.runtimeconfig.json'),'{"runtimeOptions":{"tfm":"net8.0","rollForward":"LatestMajor","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}')
    & $dn "$out/CheckBindings.exe" $managedDir "$out/UiuWear.dll"
    if($LASTEXITCODE){throw 'Binding test failed'}
}finally{Pop-Location}
