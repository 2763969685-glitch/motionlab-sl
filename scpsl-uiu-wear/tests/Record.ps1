param([string]$LabHome='D:\SCP-Lab-20261213')
$ErrorActionPreference='Stop'
$lab="$LabHome\.tests\offline-clients"
$managed="$lab\runtime\host\Server\SCPSL_Data\Managed"
$env:DOTNET_ROOT="$LabHome\tools\dotnet"
$env:DOTNET_CLI_HOME="$LabHome\tools\home"
$env:NUGET_PACKAGES="$LabHome\tools\packages"
$env:PATH="$LabHome\tools\pwsh;$env:DOTNET_ROOT;$env:PATH"
$env:PYTHONUTF8='1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:OFFLINE_LAB_DISK_WATERLINE_GB='0'
$env:OFFLINE_LAB_HARDWARE_ENCODER='1'
& "$PSScriptRoot/../build.ps1" -Managed $managed -TestFixture
$job=Join-Path (Resolve-Path "$PSScriptRoot/..").Path "bin/runs/$([guid]::NewGuid().ToString('N').Substring(0,10))"
$src="$job/src"
New-Item -ItemType Directory -Path "$src/.deps" -Force|Out-Null
Copy-Item "$PSScriptRoot/../bin/SL14/*.dll","$PSScriptRoot/Inspect.ps1" -Destination $src
@{game=@{assembly_csharp_sha256=(Get-FileHash "$managed/Assembly-CSharp.dll").Hash}}|ConvertTo-Json | Set-Content "$src/.deps/manifest.json" -Encoding utf8
git -C $src init -q
git -C $src -c core.autocrlf=false add -f -- .
git -C $src -c user.name=Lab -c user.email=offline@localhost commit -q -m "Standalone wardrobe validation"
if ($LASTEXITCODE){throw 'Snapshot failed'}
Push-Location $lab
try {
    python -B tools/package.py --repo $src --out "$job/out" --plugin UiuWear.dll --plugin UiuFit.dll
    if($LASTEXITCODE){throw 'Package failed'}
    python -B tools/host.py status
    if($LASTEXITCODE){throw 'Preflight failed'}
    python -B tools/host.py run --clients 1 --capacity-profile compact --graphics-preset lowest --capture-preset test --scenario "$src/Inspect.ps1" --package "$job/out/bundle" --recovery-minutes 0
    if($LASTEXITCODE){throw 'Lab run failed'}
}finally{Pop-Location}
