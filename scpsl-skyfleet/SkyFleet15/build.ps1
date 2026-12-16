param(
    [string]$Managed='D:\SL15\SCPSL_Data\Managed',
    [string]$Csc='D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe',
    [string]$Local="$PSScriptRoot\..\SLFleet\Local",
    [ValidateSet('Match','Full')][string]$Probe
)
$ErrorActionPreference='Stop'
$Managed=(Resolve-Path -LiteralPath $Managed).Path
$Local=(Resolve-Path -LiteralPath $Local).Path
if([Reflection.AssemblyName]::GetAssemblyName("$Managed\LabApi.dll").Version.Major -ne 2){ throw 'SL 15 and LabAPI 2.x required' }
$out=Join-Path $PSScriptRoot 'build'
if($Probe){$out=Join-Path $PSScriptRoot "..\QA\Duel15\$Probe"}
[void][IO.Directory]::CreateDirectory($out)
$opts=@('/nologo','/target:library','/optimize+','/define:SL15','/langversion:latest','/deterministic+','/utf8output','/codepage:65001','/nostdlib+')
foreach($ref in 'mscorlib','System','System.Core','netstandard','LabApi','Northwood.SCPSL','Assembly-CSharp-firstpass','CommandSystem.Core','NorthwoodLib','Mirror','Pooling','YamlDotNet','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.AudioModule','System.Memory','System.Text.Json','Unity.TextMeshPro','DigitalDust','Northwood.UnityTools'){
    $opts+="/r:$Managed\$ref.dll"
}
$rain=@(Get-ChildItem -LiteralPath "$Local\RainControl" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
& $Csc @opts '/nullable:enable' "/out:$out\RainControl.dll" @rain
if($LASTEXITCODE){throw 'RainControl build failed'}
$opts+="/r:$out\RainControl.dll"
$opts+="/resource:$Local\Gallery\Schematics\Transit07\Transit07.json,Transit07.json"
foreach($clip in Get-ChildItem -LiteralPath "$Local\Voices" -Filter '*.pcm' -File|Sort-Object Name){
    $opts+="/resource:$($clip.FullName),Voices.$($clip.Name)"
}
$plane=@(Get-ChildItem -Path "$Local\*.cs","$Local\Flight\*.cs" -File | Sort-Object Name | ForEach-Object FullName)
if($Probe){
    $opts+='/define:FLEET_QA'
    $plane+="$PSScriptRoot\..\QA\$Probe\Probe.cs"
}
& $Csc @opts "/out:$out\FleetPreview.dll" "$PSScriptRoot\Transit15.cs" @plane
if($LASTEXITCODE){throw 'FleetPreview build failed'}
foreach($dll in 'FleetPreview','RainControl'){
    $asm=[Reflection.Assembly]::ReflectionOnlyLoadFrom("$out\$dll.dll")
    if($asm.GetReferencedAssemblies().Name -contains 'Assembly-CSharp' -or $asm.GetReferencedAssemblies().Name -notcontains 'Northwood.SCPSL'){throw 'Wrong SL host reference'}
    Write-Output "$dll.dll $((Get-FileHash -LiteralPath "$out\$dll.dll").Hash)"
}
