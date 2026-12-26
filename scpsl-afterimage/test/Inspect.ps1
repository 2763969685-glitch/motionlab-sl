param($Context)
$ErrorActionPreference='Stop'
function Invoke-Meter([string]$Action){
    $reply=(Invoke-LabServer "/aimeter $Action") -join ' '
    if($reply -notmatch 'AIMETER (START|STOP) label='){throw $reply}
    $reply|Add-Content "$($Context.Evidence)/meter.txt"
}
function Invoke-FactionShot([string]$name,[string]$role,[string]$door,[int]$angle,[switch]$Baseline) {
    $cmd='afterimage'
    $label=$name+'_new'
    if($Baseline){$cmd='afterold';$label=$name+'_old';$name+='-baseline'}
    $scene=Start-LabScene -Role $role -At $door
    $null=Invoke-LabPlay @(@{look=$door;rate=0},@{dir='back';for=.8})
    $null=Set-LabLook -Yaw ((Get-LabActor).look.yaw + $angle) -Pitch -3
    $gun=if ($role -eq 'NtfSergeant'){'GunE11SR'}else{'GunAK'}
    $null=Select-LabItem -Type $gun
    $null=Invoke-LabPlay @(1.55)
    $null=Invoke-LabPlay -Capture -Audio @(@{for=.7;shot="$name-lead"})
    if($Context.Bandwidth){Invoke-Meter "start $label"}
    $variant=if($name -eq 'gold'){' gold'}else{''}
    $msg=(Invoke-LabServer "/$cmd $($scene.me.id)$variant") -join ' '
    if($msg -notmatch 'AFTERIMAGE_CUE'){throw $msg}
    if(!$Baseline){$msg|Add-Content "$($Context.Evidence)/cues.txt"}
    $null=Invoke-LabPlay -Capture -Audio @(
       @{turn=4;rate=4.8;shot="$name-pulse"}
       @{turn=4;rate=6;shot="$name-letters"}
       @{turn=6;rate=4.6;shot="$name-title"}
       @{turn=4;rate=4.2;shot="$name-wipe"}
       @{turn=7;rate=5;shot="$name-order"}
       @{dir='forward';for=.58}
       @{for=1;shot="$name-tail"})
    if($Context.Bandwidth){Invoke-Meter 'stop'}
    $end=(Invoke-LabServer "/$cmd status") -join ' '
    if(!$Baseline){$end|Add-Content "$($Context.Evidence)/cues.txt"}
    if($end -notmatch 'AFTERIMAGE_ACTIVE 0'){throw $end}
}
if($Context.Bandwidth){Invoke-FactionShot 'blue' NtfSergeant GATE_B -17 -Baseline}
Invoke-FactionShot 'blue' NtfSergeant GATE_B -17
Invoke-FactionShot 'green' ChaosRifleman HCZ_ARMORY -8
if($Context.Bandwidth){Invoke-FactionShot 'green' ChaosRifleman HCZ_ARMORY -8 -Baseline}
if(!$Context.Bandwidth){Invoke-FactionShot 'gold' NtfSergeant GATE_B -12}
