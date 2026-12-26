param(
 [string]$Managed = 'D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
 [switch]$FixtureOnly, [switch]$WithFixture, [switch]$LoadFixture
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Managed).Path
$sdk=dotnet --list-sdks | Where-Object {$_ -match '^\d+\.\d+\.\d+ \['} | Select-Object -Last 1
if(!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Install .NET SDK 8 or newer.'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$refs=foreach($name in 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.SharedInternalsModule','UnityEngine.AudioModule','Assembly-CSharp','Assembly-CSharp-firstpass','LabApi','CommandSystem.Core','Mirror','NorthwoodLib','Pooling','YamlDotNet','CentralAuth','Mirror.Components','UnityEngine.InputLegacyModule','UnityEngine.AnimationModule'){
    if(Test-Path -LiteralPath "$root\$name.dll"){"/reference:$root\$name.dll"}
}
Push-Location -LiteralPath $PSScriptRoot
try{
    $null=New-Item -ItemType Directory build -Force
    function Build-Library([string]$name,$files,$resources=@()){
        & dotnet $csc /nologo /nostdlib+ /langversion:latest /target:library /deterministic+ /optimize+ /warnaserror+ /utf8output "/out:build\$name.dll" $refs $resources $files
        if($LASTEXITCODE){throw "Failed to build $name"}
        Get-Item "build\$name.dll"|Select-Object Name,Length
    }
    if($LoadFixture){
        Build-Library 'NocturneLoad' @('test\load50\Load.cs')
        return
    }
    if($FixtureOnly -or $WithFixture){
        Build-Library 'LightBench' @('test\LightBench.cs')
        Build-Library 'NocturneMeter' @('test\Meter.cs')
    }
    if(!$FixtureOnly){
        Build-Library 'Nocturne' (Get-ChildItem src -File -Filter '*.cs' | Select-Object -ExpandProperty FullName) @('/resource:assets/on.bin,Nocturne.on','/resource:assets/off.bin,Nocturne.off')
    }
}finally{Pop-Location}
