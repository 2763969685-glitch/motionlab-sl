param(
    [Parameter(Mandatory=$true)][string]$ManagedDir,
    [string]$DotNet='dotnet',[string]$TrackFile=''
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
if($TrackFile){ $TrackFile=(Resolve-Path -LiteralPath $TrackFile).Path }
Push-Location -LiteralPath $PSScriptRoot
try {
    $names=@('mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.SharedInternalsModule','UnityEngine.TextRenderingModule','UnityEngine.AudioModule','Assembly-CSharp','Assembly-CSharp-firstpass','LabApi','CommandSystem.Core','Mirror','NorthwoodLib','Pooling','YamlDotNet','UnityEngine.AssetBundleModule','System.Numerics','CentralAuth','Mirror.Components','UnityEngine.InputLegacyModule','UnityEngine.UnityWebRequestModule','UnityEngine.AnimationModule')
    $refs=foreach($n in $names){$file=Join-Path $m "$n.dll";if(Test-Path -LiteralPath $file){"/reference:$file"}}
    $sources=Get-ChildItem src -File -Filter '*.cs'|Sort-Object Name|Select-Object -ExpandProperty FullName
    $opt=@()
    if($TrackFile){
        $track=Get-Item -LiteralPath $TrackFile
        if($track.Length -ne 25*5850 -and $track.Length -ne 25*15305){throw 'Expected 5850 (Entry) or 15305 (Full) Opus frames of 25 bytes each.'}
        $opt+="/resource:$($track.FullName),Winter.opusframes"
    }
    New-Item -ItemType Directory -Path build -Force|Out-Null
    & $dn $compiler /nologo /deterministic+ /optimize+ /langversion:latest /nostdlib+ /target:library /out:build\NightWinter.dll $opt $refs $sources
    if($LASTEXITCODE -ne 0){throw 'C# build failed'}
    Get-Item -LiteralPath build\NightWinter.dll|Select-Object Name,Length
} finally {Pop-Location}