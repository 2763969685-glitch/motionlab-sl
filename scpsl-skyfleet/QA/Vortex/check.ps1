param([string]$Csc='D:/VS2022BT/MSBuild/Current/Bin/Roslyn/csc.exe')
$ErrorActionPreference='Stop'
$flight=(Resolve-Path "$PSScriptRoot/../../SLFleet/Local/Flight").Path
$cs=@("Match","FlightMotion","WingGame","Skills","Recon") | ForEach-Object {Join-Path $flight "$_.cs"}
& $Csc /nologo /langversion:latest "/out:$PSScriptRoot/Checks.exe" "$PSScriptRoot/Checks.cs" @cs
if($LASTEXITCODE){throw "compile"}
& "$PSScriptRoot/Checks.exe"
if($LASTEXITCODE){throw "logic checks"}
