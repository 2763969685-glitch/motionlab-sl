param($Context)
$ErrorActionPreference='Stop'
$Variant='rings'
if($Context.Options.ContainsKey('variant')){$Variant=$Context.Options.variant}
& "$PSScriptRoot/deck.ps1" -Context $Context
$a=Get-LabActor
if([Math]::Abs($a.position.y-300.96) -gt .4) {throw 'Start on the deck.'}
$sun=@{x=.335;y=396;z=-41.53}
$hit=@{x=.335;y=306;z=-41.53}
$cloud=@{x=.335;y=322;z=-41.53}
$null=Invoke-LabServer "/noclip $($a.id) enable"
try {
    $null=Invoke-LabPlay @(
        @{tap='Noclip';look=@{yaw=180;pitch=0};rate=0;for=.45}
        @{hold='Jump';for=1.82}
        @{dir='left';allowDrop=$true;for=3.55}
        @{look=$hit;rate=66;for=1.88}
        8.4
    )
    $null=Invoke-LabServer "/scarlet bridge $Variant" -Expect "mode=$Variant bgm=on"
    $clip=Invoke-LabPlay -PassThru -Capture -Audio -ExpectAudio @(
        17.8
        @{look=$sun;rate=10;for=9.6}
        @{look=$sun;for=12.2}
        @{look=$sun;dir='left';allowDrop=$true;for=3.1}
        @{look=$sun;for=9.2}
        @{look=$sun;dir='right';allowDrop=$true;for=3.1}
        @{look=$sun;for=18.4}
        @{look=$sun;dir='left';allowDrop=$true;for=5.4}
        @{look=$sun;for=13.1}
        @{look=$sun;dir='right';allowDrop=$true;for=5.4}
        @{look=$sun;for=30.6}
        @{look=@{x=.335;y=381;z=-41.53};rate=3;for=2.0}
        @{look=@{x=.335;y=363.5;z=-41.53};rate=10;for=1}
        @{look=@{x=.335;y=345;z=-41.53};rate=24;for=.75}
        @{look=@{x=.335;y=328;z=-41.53};rate=49;for=.55}
        @{look=$hit;rate=56;for=.73}
        @{look=$hit;for=1.45}
        2.2
    )
    $clip|ConvertTo-Json -Depth 6|Set-Content "$($Context.Evidence)/apex-chase-$($clip.id).json" -Encoding utf8
    $null=Invoke-LabPlay @(5.8)
    $null=Invoke-LabServer 'bsdemo' -Expect 'BSDONE completed'
} finally {
    $null=Start-LabScene -Role ChaosRifleman -Only
    $null=Invoke-LabServer "/noclip $($a.id) disable"
}
