param(
    [string]$Managed='D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
    [string]$Csc='D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe',
    [switch]$TestOnly
)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    $common=@('/nologo','/optimize+','/langversion:latest','/nullable:enable','/deterministic+','/utf8output','/codepage:65001')
    & $Csc @common '/target:exe' '/out:build\Checks.exe' 'Match.cs' 'tests\Checks.cs'
    if ($LASTEXITCODE) { throw 'Core test compilation failed' }
    & '.\build\Checks.exe'
    if ($LASTEXITCODE) { throw 'Core tests failed' }
    & $Csc @common '/target:exe' '/out:build\SessionChecks.exe' 'Match.cs' 'FlightControls.cs' 'FlightHud.cs' 'FlightLog.cs' 'FinishReplay.cs' 'Seat.cs' 'Session.cs' 'tests\RivalChecks.cs' 'tests\ReplayChecks.cs' 'tests\HudChecks.cs' 'tests\FlightChecks.cs' 'tests\SessionChecks.cs'
    if ($LASTEXITCODE) { throw 'Session test compilation failed' }
    & '.\build\SessionChecks.exe'
    if ($LASTEXITCODE) { throw 'Session tests failed' }
    if ($TestOnly) { return }
    $refs='mscorlib','System','System.Core','netstandard','LabApi','Assembly-CSharp','Assembly-CSharp-firstpass','CommandSystem.Core','NorthwoodLib','Mirror','Pooling','YamlDotNet','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.AudioModule','Unity.TextMeshPro'
    foreach ($ref in $refs) { $common += "/r:$Managed\$ref.dll" }
    $sources=@(Get-ChildItem -File -Filter '*.cs' | Sort-Object Name | ForEach-Object Name)
    & $Csc @common '/nostdlib+' '/target:library' '/out:build\SkyDuel.dll' @sources
    if ($LASTEXITCODE) { throw 'Plugin compilation failed' }
    Get-Item 'build\SkyDuel.dll' | Select-Object Name,Length
} finally {
    Pop-Location
}

