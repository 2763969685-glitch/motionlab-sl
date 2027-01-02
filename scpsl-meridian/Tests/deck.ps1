param($Context)
$ErrorActionPreference='Stop'
$s=Start-LabScene -Role ChaosRifleman -Only
$null=Invoke-LabServer 'meridian' -Expect 'MD'
# Return on foot to the approach surveyed during the first ground-level recording.
$null=Invoke-LabPlay @(
    @{move=@{x=-.08869;y=291.64865;z=-43.07885};within=.21;gait='walk';timeout=12}
    .45
)
$null=Invoke-LabServer "/noclip $($s.me.id) enable"
try {
    $null=Invoke-LabPlay @(
        @{tap='Noclip'}
        @{hold='Jump';for=1.42}
        @{tap='Noclip'}
        @{until=@{grounded=$true};timeout=6}
        .6
    )
} finally {
    $null=Invoke-LabServer "/noclip $($s.me.id) disable"
}
$a=Get-LabActor
$a.position|ConvertTo-Json|Set-Content "$($Context.Evidence)/deck.json" -Encoding utf8
$null=Invoke-LabPlay @(@{look=@{yaw=0;pitch=5};for=.6;rate=0;shot='deck'})
