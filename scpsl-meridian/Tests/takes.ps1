param($Context)
$ErrorActionPreference='Stop'
& "$PSScriptRoot/deck.ps1" -Context $Context
$a=Get-LabActor
if([Math]::Abs($a.position.y-300.96) -gt .42){throw 'Gate A deck not reached'}
function Record-MeridianView([string]$View,[array]$Sequence) {
    Invoke-LabTake "meridian-$View" -Retries 0 -Script {
        $null=Invoke-LabPlay -Capture -Audio @(11.5)
        $from=[Diagnostics.Stopwatch]::GetTimestamp()
        $null=Invoke-LabServer "meridian batch 24 $($a.id) bridge" -Expect 'MDSTART target=.*bridge=True'
        $to=[Diagnostics.Stopwatch]::GetTimestamp()
        $c=Invoke-LabPlay -PassThru -Capture -Audio -ExpectAudio $Sequence
        "$from $to $([Diagnostics.Stopwatch]::Frequency)" | Set-Content "$($Context.Evidence)/sync-$View-$($c.id).txt" -Encoding utf8
        $null=Invoke-LabPlay @(7.2)
        $null=Invoke-LabServer 'meridian status' -Expect 'MDDONE .*live=0'
    }
}
$null=Invoke-LabServer "/noclip $($a.id) enable"
try {
    $null=Invoke-LabPlay @(
        @{tap='Noclip';look=@{yaw=0;pitch=0};rate=0;for=.52}
        @{hold='Jump';for=5.52}
        @{dir='back';allowDrop=$true;for=13.25}
        @{look=@{x=.335;y=357;z=-41.53};rate=0;for=.73}
    )
    Record-MeridianView 'wide' @(
        5.05
        @{look=@{x=.335;y=361;z=-41.53};rate=.7;for=4.9}
        3.37
        @{look=@{x=.335;y=368;z=-41.53};rate=2.97;for=3.31}
        1.09
        @{look=@{x=.335;y=357;z=-41.53};rate=8.97;for=1.21;mark='strike'}
        @{look=@{x=.335;y=348;z=-41.53};rate=4.76;for=3.7}
    )
    $null=Invoke-LabPlay @(
        @{look=@{yaw=0;pitch=0};rate=0;for=.63}
        @{dir='forward';allowDrop=$true;for=5.15}
        @{dir='left';allowDrop=$true;for=8.0}
        @{look=@{x=.335;y=352;z=-36};rate=0;for=.85}
    )
    Record-MeridianView 'arc' @(
        5.06
        @{look=@{x=.335;y=359;z=-37};dir='right';allowDrop=$true;rate=12;for=7.65}
        @{look=@{x=.335;y=366;z=-41.53};dir='right';allowDrop=$true;rate=12;for=3.78}
        @{look=@{x=.335;y=367;z=-41.53};dir='right';allowDrop=$true;rate=12;for=1.41}
        @{look=@{x=.335;y=350;z=-41.53};dir='right';allowDrop=$true;rate=19;for=1.24;mark='strike'}
        3.56
    )
    # Approach from deck height, then look up along the vertical sword.
    $null=Start-LabScene -Role ChaosRifleman -Only
    $null=Invoke-LabServer "/noclip $($a.id) disable"
    & "$PSScriptRoot/deck.ps1" -Context $Context
    $a=Get-LabActor
    $null=Invoke-LabServer "/noclip $($a.id) enable"
    $null=Invoke-LabPlay @(
        @{tap='Noclip';look=@{yaw=0;pitch=0};rate=0;for=.52}
        @{hold='Jump';for=2.2}
        @{dir='back';allowDrop=$true;for=7.21}
        @{look=@{x=.335;y=338;z=-38};rate=0;for=.73}
    )
    Record-MeridianView 'detail' @(
        5.08
        @{look=@{x=.335;y=359;z=-39};rate=9;for=1.83}
        @{look=@{x=.335;y=358;z=-40};rate=6;for=1.35}
        @{look=@{x=.335;y=357;z=-41.53};dir='left';allowDrop=$true;rate=14;for=2.35}
        @{look=@{x=.335;y=366;z=-41.53};dir='right';allowDrop=$true;rate=14;for=3.81}
        @{look=@{x=.335;y=388;z=-41.53};rate=18;for=2.76}
        1.03
        @{look=@{x=.335;y=332;z=-41.53};rate=49;for=1.02;mark='strike'}
        3.85
    )
    $null=Invoke-LabServer 'meridian batch 24 point 0.335 300 -41.53' -Expect 'MDSTART target=0.335,300.000,-41.530 .*bridge=False'
    $null=Invoke-LabPlay @(1.43)
    $null=Invoke-LabServer 'meridian stop' -Expect 'MDSTOP'
    $null=Invoke-LabPlay @(4.5)
    $null=Invoke-LabServer 'meridian status' -Expect 'MDSTOP live=0'
} finally {
    $null=Start-LabScene -Role ChaosRifleman -Only
    $null=Invoke-LabServer "/noclip $($a.id) disable"
}
