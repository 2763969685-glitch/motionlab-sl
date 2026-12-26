param([Parameter(Mandatory)][string]$Managed)
$ErrorActionPreference='Stop'
$base=Join-Path $PSScriptRoot '../build/bench'
$null=New-Item -ItemType Directory -Force $base
$Managed=(Resolve-Path -LiteralPath $Managed).Path
$sdk=dotnet --list-sdks|Select-Object -Last 1
if($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Requires .NET SDK 8+'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$refs=foreach($lib in 'mscorlib','netstandard','System','System.Core','LabApi','Assembly-CSharp','Assembly-CSharp-firstpass','CommandSystem.Core','UnityEngine','UnityEngine.CoreModule','Mirror','Pooling','NorthwoodLib'){"/reference:$Managed\$lib.dll"}
function Build-Instrument([string]$Name,[string[]]$Files){
    & dotnet $csc /nologo /noconfig /target:library /optimize+ /nostdlib+ /warnaserror+ /utf8output /deterministic+ "/out:$base/$Name.dll" $refs $Files
    if($LASTEXITCODE){throw "Failed to build $Name"}
    Get-Item "$base/$Name.dll" | Select-Object Name,Length
}
# Keep the two versions' commands independent, without touching the original timing or payload.
$source=Get-Content "$PSScriptRoot/baseline/Plugin.cs" -Raw -Encoding utf8
$source.Replace('Name => "Afterimage"','Name => "AfterimageOld"').Replace('Command => "afterimage"','Command => "afterold"').Replace('Command => "skipintro"','Command => "skipold"')|Set-Content "$base/Plugin.cs" -Encoding utf8
Build-Instrument 'AfterimageOld' @("$PSScriptRoot/baseline/Film.cs","$base/Plugin.cs")
Build-Instrument 'AfterimageMeter' @("$PSScriptRoot/meter/AfterimageMeter.cs")
