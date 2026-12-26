param([string]$Managed = 'D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed')
$ErrorActionPreference='Stop'
$r=Resolve-Path -LiteralPath $Managed
$sdk=dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Requires .NET SDK 8+'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$refs=foreach ($lib in 'mscorlib','netstandard','System','System.Core','LabApi','Assembly-CSharp','Assembly-CSharp-firstpass','CommandSystem.Core','UnityEngine','UnityEngine.CoreModule','Mirror','Pooling','NorthwoodLib') {"/reference:$r\$lib.dll"}
$files=Get-ChildItem "$PSScriptRoot\src" -Filter '*.cs' -File | Select-Object -ExpandProperty FullName
$null=New-Item "$PSScriptRoot\build" -ItemType Directory -Force
& dotnet $csc /nologo /noconfig /target:library /optimize+ /nostdlib+ /warnaserror+ /utf8output /deterministic+ "/out:$PSScriptRoot\build\Afterimage.dll" $refs $files
if($LASTEXITCODE){throw 'Build failed'}
Get-Item "$PSScriptRoot\build\Afterimage.dll" | Select-Object Name,Length
