param(
    [string]$Managed='D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
    [string]$LabApi,
    [string]$Csc='D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe',
    [switch]$TestOnly
)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\build")
    $opts=@('/nologo','/optimize+','/langversion:latest','/nullable:enable','/deterministic+','/utf8output','/codepage:65001')
    & $Csc @opts '/target:exe' '/out:build\Checks.exe' 'Match.cs' 'tests\Checks.cs'
    if($LASTEXITCODE){throw 'Core test compilation failed'}
    & '.\build\Checks.exe'
    if($LASTEXITCODE){throw 'Core test failed'}
    & $Csc @opts '/target:exe' '/out:build\SessionChecks.exe' 'Match.cs' 'FlightControls.cs' 'FlightHud.cs' 'FlightLog.cs' 'FinishReplay.cs' 'Seat.cs' 'Session.cs' 'tests\RivalChecks.cs' 'tests\ReplayChecks.cs' 'tests\HudChecks.cs' 'tests\FlightChecks.cs' 'tests\SessionChecks.cs'
    if($LASTEXITCODE){throw 'Session test compilation failed'}
    & '.\build\SessionChecks.exe'
    if($LASTEXITCODE){throw 'Session tests failed'}
    if($TestOnly){return}
    if(!$LabApi) {
        $LabApi=Join-Path $Managed 'LabApi.dll'
        if(!(Test-Path -LiteralPath $LabApi) -or [Reflection.AssemblyName]::GetAssemblyName($LabApi).Version.Major -ne 2){
            $LabApi="$env:USERPROFILE\.nuget\packages\northwood.labapi\2.0.0-beta.1\lib\net48\LabApi.dll"
        }
    }
    if([Reflection.AssemblyName]::GetAssemblyName($LabApi).Version.Major -ne 2){throw 'LabAPI 2.x required'}
    $opts += "/r:$LabApi"
    foreach($ref in 'UnityEngine.CoreModule','UnityEngine.PhysicsModule','CommandSystem.Core') {
        $opts += "/r:$Managed\$ref.dll"
    }
    $netstandard=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\netstandard.dll'
    if(!(Test-Path -LiteralPath $netstandard)){$netstandard=Join-Path $Managed 'netstandard.dll'}
    $opts+="/r:$netstandard"
    $sources=@(Get-ChildItem -File -Filter '*.cs' | Sort-Object Name | ForEach-Object Name)
    & $Csc @opts '/target:library' '/out:build\SkyDuel.dll' @sources
    if($LASTEXITCODE){throw 'LabAPI 2 build failed'}
    $asm=[Reflection.Assembly]::ReflectionOnlyLoadFrom("$PSScriptRoot\build\SkyDuel.dll")
    if($asm.GetReferencedAssemblies().Name -contains 'Assembly-CSharp'){throw 'Wrong host reference'}
    $asm.GetReferencedAssemblies() | ForEach-Object { $_.Name+' '+$_.Version }
    (Get-FileHash -Algorithm SHA256 -LiteralPath 'build\SkyDuel.dll').Hash
} finally { Pop-Location }
