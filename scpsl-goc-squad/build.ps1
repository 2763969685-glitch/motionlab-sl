param(
    [Parameter(Mandatory=$true)][string]$ManagedDir,
    [string]$DotNet='dotnet',[string]$TrackFile=''
)
$ErrorActionPreference='Stop'
$m=(Resolve-Path -LiteralPath $ManagedDir).Path
$dn=(Get-Command $DotNet -CommandType Application|Select-Object -First 1).Source
$sdk=& $dn --list-sdks | Where-Object {$_ -match '^8\.\d+\.\d+ \['} | Select-Object -Last 1
if(!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]$'){throw '.NET SDK 8 is required.'}
$compiler=Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
foreach($required in 'LabApi','Assembly-CSharp','UnityEngine.CoreModule','Mirror'){
    if(!(Test-Path -LiteralPath (Join-Path $m "$required.dll"))){throw "Missing $required.dll"}
}
if($TrackFile){ $TrackFile=(Resolve-Path -LiteralPath $TrackFile).Path }
Push-Location -LiteralPath $PSScriptRoot
try {
    $names=@('mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.SharedInternalsModule','UnityEngine.TextRenderingModule','UnityEngine.AudioModule','Assembly-CSharp','Assembly-CSharp-firstpass','LabApi','CommandSystem.Core','Mirror','NorthwoodLib','Pooling','YamlDotNet','UnityEngine.AssetBundleModule','System.Numerics','CentralAuth','Mirror.Components','UnityEngine.InputLegacyModule','UnityEngine.UnityWebRequestModule','UnityEngine.AnimationModule')
    $refs=foreach($n in $names){$file=Join-Path $m "$n.dll";if(Test-Path -LiteralPath $file){"/reference:$file"}}
    New-Item -ItemType Directory -Path suite-build -Force|Out-Null
    $sources=@('wear/Wear.cs','wear/ArmorConfig.cs','wear/FacilityVisibility.cs','wear/Observers.cs','wear/ObserverScheduler.cs','src/Shell.cs','src/Limbs.cs','src/Motion.cs','src/ContactGait.cs','src/Stream.cs','src/ActionStateMachine.cs','src/TwoBoneArmIK.cs','src/HeldPropRig.cs','wear/ActionEvents.cs','wear/Pose.cs')
    $sources+=@('skills/GocSkills.cs','skills/CampaignConfig.cs','skills/ArrivalContract.cs','skills/Negotiation.cs','skills/RaidDeployment.cs','skills/Rescue.cs','skills/NegotiationCommands.cs','skills/Daylight.cs','skills/GuardTrack.cs','skills/Outcome.cs')
    $opt=@()
    if($TrackFile){
        $track=Get-Item -LiteralPath $TrackFile
        if($track.Length -ne 540000){throw 'Expected 9000 Opus frames of 60 bytes each.'}
        $opt+="/resource:$($track.FullName),Daylight.opuspack"
    }
    & $dn $compiler /nologo /deterministic+ /optimize+ /langversion:latest /nostdlib+ /target:library /out:suite-build\GocSkills.dll $opt $refs $sources
    if($LASTEXITCODE -ne 0){throw 'C# build failed'}
    Get-Item -LiteralPath suite-build\GocSkills.dll|Select-Object Name,Length
} finally {Pop-Location}