param(
    [string]$ManagedDir = "D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed",
    [string]$HsmDll = "$env:APPDATA\SCP Secret Laboratory\LabAPI\plugins\global\HintServiceMeow-LabAPI.dll",
    [string]$OutDir = "$PSScriptRoot\release"
)

$ErrorActionPreference = "Stop"

$csc = "D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe"
if (-not (Test-Path $csc)) {
    throw "未找到 Roslyn 编译器：$csc。如已安装 .NET SDK，请改用 dotnet build src/MotionLabSL.csproj -c Release"
}

if (-not (Test-Path "$ManagedDir\LabApi.dll")) {
    throw "未找到 SCP:SL Managed 目录：$ManagedDir"
}

$fxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$sources = Get-ChildItem -Path "$PSScriptRoot\src" -Recurse -Filter "*.cs" | ForEach-Object { $_.FullName }

$refs = @(
    "$fxDir\mscorlib.dll",
    "$fxDir\System.dll",
    "$fxDir\System.Core.dll",
    "$fxDir\netstandard.dll",
    "$ManagedDir\LabApi.dll",
    "$ManagedDir\Assembly-CSharp.dll",
    "$ManagedDir\Assembly-CSharp-firstpass.dll",
    "$ManagedDir\CommandSystem.Core.dll",
    "$ManagedDir\UnityEngine.CoreModule.dll",
    "$ManagedDir\Mirror.dll"
)

$defines = @("RELEASE")
if (Test-Path $HsmDll) {
    $refs += $HsmDll
    $defines += "HAS_HSM"
    Write-Host "[Build] 已检测到 HintServiceMeow：$HsmDll（启用 HSM + 原生双模后端）" -ForegroundColor Cyan
} else {
    Write-Host "[Build] 未检测到 HintServiceMeow，将以纯 LabAPI 原生模式编译。" -ForegroundColor Yellow
}

$outDll = Join-Path $OutDir "MotionLabSL.dll"
$outXml = Join-Path $OutDir "MotionLabSL.xml"

$argsList = @(
    "-nologo",
    "-target:library",
    "-platform:x64",
    "-optimize+",
    "-langversion:12",
    "-nullable:enable",
    "-deterministic+",
    "-nowarn:CS1591",
    "-define:$($defines -join ';')",
    "-out:$outDll",
    "-doc:$outXml"
)

foreach ($r in $refs) {
    $argsList += "-reference:$r"
}
$argsList += $sources

Write-Host "[Build] 正在调用 Roslyn 编译器编译 $($sources.Count) 个 C# 源文件..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "编译失败（ExitCode=$LASTEXITCODE）"
}

Write-Host "[Build] 编译成功！" -ForegroundColor Green
Get-Item $outDll, $outXml | Format-Table Name, Length, LastWriteTime
