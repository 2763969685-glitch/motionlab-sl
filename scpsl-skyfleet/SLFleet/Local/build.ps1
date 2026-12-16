param(
    [string]$Managed='D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
    [string]$Csc='D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe'
)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    $common=@('/nologo','/optimize+','/langversion:latest','/deterministic+','/utf8output','/codepage:65001')
    $refs='mscorlib','System','System.Core','netstandard','LabApi','Assembly-CSharp','Assembly-CSharp-firstpass','CommandSystem.Core','NorthwoodLib','Mirror','Pooling','YamlDotNet','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.AudioModule','Unity.TextMeshPro'
    foreach ($ref in $refs) { $common += "/r:$Managed\$ref.dll" }
    $rain=@(Get-ChildItem -LiteralPath RainControl -File -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
    & $Csc @common '/nullable:enable' '/nostdlib+' '/target:library' '/out:build\RainControl.dll' @rain
    if ($LASTEXITCODE) { throw 'RainControl compilation failed' }
    $common += '/r:build\RainControl.dll'
    if (Test-Path -LiteralPath Voices) {
        foreach ($clip in Get-ChildItem -LiteralPath Voices -Filter '*.pcm' -File | Sort-Object Name) {
            $common += "/resource:$($clip.FullName),Voices.$($clip.Name)"
        }
    }
    $sources=@(Get-ChildItem -Path '.\*.cs','.\Flight\*.cs' -File | Sort-Object Name | ForEach-Object FullName)
    & $Csc @common '/nostdlib+' '/target:library' '/out:build\FleetPreview.dll' @sources
    if ($LASTEXITCODE) { throw 'Plugin compilation failed' }
    Get-Item 'build\FleetPreview.dll' | Select-Object Name,Length
} finally {
    Pop-Location
}
