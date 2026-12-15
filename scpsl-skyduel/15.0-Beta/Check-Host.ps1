# Read assembly names, not the running server. Makes no changes.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Managed)
$ErrorActionPreference='Stop'
$dir=(Resolve-Path -LiteralPath $Managed).Path
function Read-SkyAssembly([string]$name) {
    $path=Join-Path $dir "$name.dll"
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing $name.dll in $dir"}
    $assembly=[Reflection.AssemblyName]::GetAssemblyName($path)
    if($assembly.Name -ne $name){throw "Unexpected assembly in $path"}
    return $assembly
}
$api=Read-SkyAssembly 'LabApi'
if($api.Version.Major -ne 2) {throw "Expected LabAPI 2.x for SkyDuel 15, found $($api.Version). Do not install this build."}
$hostLib=Read-SkyAssembly 'Northwood.SCPSL'
$north=Read-SkyAssembly 'NorthwoodLib'
if($north.Version -lt [version]'1.5.0.0'){throw "NorthwoodLib $($north.Version) is older than 1.5.0.0."}
foreach($name in 'UnityEngine.CoreModule','CommandSystem.Core','Mirror','DigitalDust','LiteNetLib4Mirror','YamlDotNet'){
    [void](Read-SkyAssembly $name)
}
$path=Join-Path $PSScriptRoot 'build\SkyDuel.dll'
$dll=[Reflection.AssemblyName]::GetAssemblyName($path)
if($dll.Name -ne 'SkyDuel' -or $dll.Version -ne [version]'2.4.15.0'){throw 'Wrong SkyDuel file. Use the SL 15 archive.'}
Write-Output "PASS - LabAPI $($api.Version), $($hostLib.Name), NorthwoodLib $($north.Version), SkyDuel $($dll.Version)."
Write-Output 'This checks the host files only. Verify plugin registration, views, controls and cleanup on your test server.'
