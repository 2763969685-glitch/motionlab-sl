param(
    [string]$Managed = 'D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
    [string]$LabApi,
    [string]$Csc = 'D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe'
)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (!$LabApi) {
        $LabApi = Join-Path $Managed 'LabApi.dll'
        if (!(Test-Path -LiteralPath $LabApi) -or [Reflection.AssemblyName]::GetAssemblyName($LabApi).Version.Major -ne 2) {
            $LabApi = "$env:USERPROFILE\.nuget\packages\northwood.labapi\2.0.0-beta.1\lib\net48\LabApi.dll"
        }
    }
    if ([Reflection.AssemblyName]::GetAssemblyName($LabApi).Version.Major -ne 2) { throw 'LabAPI 2.x required' }
    $refs=@("/r:$LabApi","/r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\netstandard.dll")
    foreach ($dep in 'UnityEngine.CoreModule','UnityEngine.AnimationModule','CommandSystem.Core','Mirror') {
        $refs+="/r:$Managed\$dep.dll"
    }
    if (Test-Path -LiteralPath "$Managed\Northwood.SCPSL.dll") {
        $refs+="/r:$Managed\Northwood.SCPSL.dll"
    } else { Write-Warning 'Offline build. Test on a 15.0 host before use.' }
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\out")
    & $Csc /nologo /langversion:latest /nullable:enable /optimize+ /deterministic+ /warnaserror+ /utf8output /codepage:65001 @refs /target:library '/out:out\GocArmor15.dll' '/resource:suit.txt,Goc09.suit' '/resource:coats.txt,Goc09.coats' GocArmor.cs Fit.cs Suit.cs
    if ($LASTEXITCODE) { throw 'GocArmor15 compilation failed' }
} finally { Pop-Location }
