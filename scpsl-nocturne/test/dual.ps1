param($Context)
$ErrorActionPreference='Stop'
function Test-OpticsState([string]$Action, [int]$Boost) {
    $lines=Invoke-LabServer "/nvbench $Action"
    $lines|Add-Content -LiteralPath "$($Context.Evidence)/state.txt"
    if("$lines" -notmatch "NVTEST $Action boost=$Boost human=True"){throw "$lines"}
}
$null=Start-LabScene -Role FacilityGuard -At LCZ_CAFE -Items Medkit -Only
$keys=@(((Invoke-LabSetup 'bindings').setupResponse | ConvertFrom-Json).entries | Where-Object { $_.id -in 742071,742072 })
$keys|ConvertTo-Json -Depth 6|Set-Content "$($Context.Evidence)/keys.json"
if($keys.Count -ne 2 -or ($keys | Where-Object id -eq 742071).assigned -ne 'H' -or
    ($keys | Where-Object id -eq 742072).assigned -ne 'J'){throw "Missing bindings: $($keys|ConvertTo-Json)"}
$null=Invoke-LabPlay @(@{look='LCZ_CAFE';rate=0},@{dir='back';for=1.32},@{turn=158;rate=110},.45)
$null=Set-LabLook -Yaw (Get-LabActor).look.yaw -Pitch -4
$null=Invoke-LabPlay @(@{for=1.5;shot='ready'})
Test-OpticsState status 0
# Cold J. Both controls come from the unmodified game's SSS messages.
$null=Invoke-LabPlay -Capture -Audio -ExpectAudio @(
    @{for=.75;shot='before'}
    @{tap='J';mark='vx';for=.48;shot='vx-down'}
    @{for=.52;shot='vx-boot'}
    @{for=1.3;shot='vx-on'}
    @{turn=22;rate=22}
    @{tap='J';mark='vx-off';for=.49;shot='vx-up'}
    @{for=.89;shot='vx-after'}
    @{for=1.28;shot='vx-clear'}
    @{for=1.21;shot='vx-late'}
    @{for=2.12;shot='vx-final'}
)
Test-OpticsState status 0
$null=Invoke-LabPlay -Capture -Audio -ExpectAudio @(
    @{for=.66;shot='pair'}
    @{tap='H';mark='pn';for=.51;shot='pn-down'}
    @{for=1.95;shot='pn-on'}
    @{tap='J';mark='to-vx';for=.47;shot='pn-up'}
    @{for=1.1;shot='vx-in'}
    @{for=1.53;shot='vx-active'}
    @{turn=-24;rate=27}
    @{tap='H';mark='to-pn';for=.48;shot='vx-out'}
    @{for=1.08;shot='pn-in'}
    @{for=1.57;shot='pn-active'}
    @{tap='H';mark='pn-off';for=.48;shot='pn-out'}
    @{for=.94;shot='pn-end'}
    @{for=1.28;shot='pair-clear'}
    @{for=1.22;shot='pn-late'}
)
Test-OpticsState dark 0
$null=Invoke-LabPlay -Capture -Audio -ExpectAudio @(
    @{for=1.62;shot='dark'}
    @{tap='J';for=.47;shot='night-down'}
    @{for=1.76;shot='night-on'}
    @{turn=18;rate=24}
)
Test-OpticsState status 25
$null=Invoke-LabPlay -Capture -Audio -ExpectAudio @(
    @{tap='J';for=.47;shot='night-up'}
    @{for=.87;shot='night-end'}
    @{for=1.24;shot='night-clear'}
    @{for=1.37;shot='night-late'}
    @{for=2.53;shot='night-final'}
)
Test-OpticsState status 0
Test-OpticsState bright 0
