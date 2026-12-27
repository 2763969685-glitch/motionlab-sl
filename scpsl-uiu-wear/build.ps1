param(
    [Parameter(Mandatory=$true)][string]$Managed,
    [string]$DotNet="dotnet",
    [switch]$TestFixture
)
$ErrorActionPreference='Stop'
$m=(Resolve-Path -LiteralPath $Managed).Path
$dn=(Get-Command $DotNet -CommandType Application | Select-Object -First 1).Source
$sdk=& $dn --list-sdks | Where-Object {$_ -match '^\d+\.\d+\.\d+ \['} | Select-Object -Last 1
if(!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'A .NET SDK with Roslyn is required'}
$compiler=Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
$sl15=Test-Path "$m/Northwood.SCPSL.dll"
$major=[Reflection.AssemblyName]::GetAssemblyName("$m/LabApi.dll").Version.Major
if(($sl15 -and $major -ne 2) -or (!$sl15 -and $major -ne 1)){throw "Game and LabAPI versions do not match"}
$target=if($sl15){'SL15'}else{'SL14'}
Push-Location -LiteralPath $PSScriptRoot
try{
    $out="bin/$target"
    python -B tools/compile_models.py $out
    if($LASTEXITCODE){throw 'UIU model generation failed'}
    $refs=foreach($n in 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.SharedInternalsModule','UnityEngine.TextRenderingModule','UnityEngine.AudioModule','Assembly-CSharp','Assembly-CSharp-firstpass','LabApi','CommandSystem.Core','Mirror','NorthwoodLib','Pooling','YamlDotNet','UnityEngine.AssetBundleModule','System.Numerics','CentralAuth','Mirror.Components','UnityEngine.InputLegacyModule','UnityEngine.UnityWebRequestModule','UnityEngine.AnimationModule','Northwood.SCPSL','Northwood.Centrals','Northwood.Snake','Northwood.UnityTools','Northwood.Versioning','LiteNetLib4Mirror'){
        if(Test-Path "$m/$n.dll"){"/reference:$m/$n.dll"}
    }
    $opts=@('/nologo','/noconfig','/deterministic+','/optimize+','/langversion:latest','/nostdlib+','/target:library','/utf8output',"/define:$target")
    $sources=Get-ChildItem src -Filter '*.cs' | Sort-Object Name | ForEach-Object {"src/$($_.Name)"}
    & $dn $compiler $opts "/out:$out/UiuWear.dll" $refs $sources "$out/Uniform.g.cs"
    if($LASTEXITCODE){throw 'UiuWear compile failed'}
    if($TestFixture){
        & $dn $compiler $opts "/out:$out/UiuFit.dll" $refs "/reference:$out/UiuWear.dll" tests/UiuFit.cs
        if($LASTEXITCODE){throw 'Offline fixture compile failed'}
    }
    Get-FileHash "$out/UiuWear.dll"
}finally{Pop-Location}
