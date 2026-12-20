param(
    [Parameter(Mandatory=$true)][string]$ManagedDir,
    [string]$DotNet='dotnet'
)
$ErrorActionPreference='Stop'
$m=(Resolve-Path -LiteralPath $ManagedDir).Path
$dn=(Get-Command $DotNet -CommandType Application|Select-Object -First 1).Source
$sdk=& $dn --list-sdks | Where-Object {$_ -match '^8\.\d+\.\d+ \['} | Select-Object -Last 1
if(!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]$'){throw '.NET SDK 8 is required.'}
$compiler=Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
foreach($required in 'LabApi','Assembly-CSharp','UnityEngine.CoreModule','Mirror'){
    if(!(Test-Path -LiteralPath (Join-Path $m "$required.dll"))){throw "Missing $required.dll"}
}
Push-Location -LiteralPath $PSScriptRoot
try {
    $names=@('mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.SharedInternalsModule','UnityEngine.TextRenderingModule','UnityEngine.AudioModule','Assembly-CSharp','Assembly-CSharp-firstpass','LabApi','CommandSystem.Core','Mirror','NorthwoodLib','Pooling','YamlDotNet','UnityEngine.AssetBundleModule','System.Numerics','CentralAuth','Mirror.Components','UnityEngine.InputLegacyModule','UnityEngine.UnityWebRequestModule','UnityEngine.AnimationModule')
    $refs=foreach($n in $names){$file=Join-Path $m "$n.dll";if(Test-Path -LiteralPath $file){"/reference:$file"}}
    New-Item -ItemType Directory -Path build -Force|Out-Null
    $sources=Get-ChildItem src -File -Filter '*.cs'|Select-Object -ExpandProperty FullName
    & $dn $compiler /nologo /deterministic+ /optimize+ /langversion:latest /nostdlib+ /target:library /out:build\GocLive.dll $refs $sources
    if($LASTEXITCODE -ne 0){throw 'C# build failed'}
    Get-Item -LiteralPath build\GocLive.dll|Select-Object Name,Length
} finally {Pop-Location}
