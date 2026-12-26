param([string]$Managed='D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed')
$ErrorActionPreference='Stop'
$base=Join-Path $PSScriptRoot '../../build/load40'
$null=New-Item -Path $base -ItemType Directory -Force
$sdk=dotnet --list-sdks|Select-Object -Last 1
if($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Requires .NET SDK 8+'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$refs=foreach($lib in 'mscorlib','netstandard','System','System.Core','LabApi','Assembly-CSharp','Assembly-CSharp-firstpass','CommandSystem.Core','UnityEngine','UnityEngine.CoreModule','Mirror','Pooling','NorthwoodLib'){"/reference:$Managed\$lib.dll"}
function Build-Instrument([string]$Name,[string[]]$Files){
    & dotnet $csc /nologo /noconfig /target:library /optimize+ /nostdlib+ /warnaserror+ /utf8output /deterministic+ "/out:$base/$Name.dll" $refs $Files
    if($LASTEXITCODE){throw "Failed to build $Name"}
    Get-Item "$base/$Name.dll" | Select-Object Name,Length
}
# Only namespace, plugin and command names differ from the original 1.2.0 baseline.
foreach($file in 'Film.cs','Plugin.cs'){
    $source=Get-Content "$PSScriptRoot/../v12/$file" -Raw -Encoding utf8
    $source.Replace('namespace Afterimage','namespace AfterOld').Replace('Name => "Afterimage"','Name => "AfterOld"').Replace('Command => "afterimage"','Command => "afterold"').Replace('Command => "skipintro"','Command => "skipold"') | Set-Content "$base/$file" -Encoding utf8
}
Build-Instrument 'AfterOld' @("$base/Film.cs","$base/Plugin.cs")
Build-Instrument 'AfterCohort' @("$PSScriptRoot/AfterCohort.cs")
