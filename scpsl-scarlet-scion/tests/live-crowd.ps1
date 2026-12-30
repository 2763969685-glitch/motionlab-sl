param($Context)
$ErrorActionPreference='Stop'
if (!$Context.Headless -or !$Context.Bandwidth -or $Context.ClientIds.Count -ne 1 -or $Context.ProtocolPeers -lt 1) { throw 'Requires headless lab with reserved protocol peers and bandwidth counters.' }
$n=1+$Context.ProtocolPeers
$folder=$Context.Evidence
function Test-SunCohort([string]$phase) {
    $actors=@(Observe -ClientsOnly)
    $peers=@(((Invoke-LabSetup 'protocol-status').setupResponse|ConvertFrom-Json).peers)
    if($actors.Count -ne $n -or @($actors|Where-Object {!$_.ready -or $_.dummy}).Count -or
       @($actors.userId|Select-Object -Unique).Count -ne $n -or $peers.Count -ne ($n-1) -or
       @($peers|Where-Object {$_.error -or !$_.connected -or $_.netId -eq 0}).Count){ throw "Incomplete local cohort at $phase ($($actors.Count) actors)" }
    $state=@{phase=$phase;utc=[DateTime]::UtcNow.ToString('o');clients=$actors.Count;roles=@($actors|Group-Object role|Select-Object Name,Count)
        peers=@($peers|Select-Object slot,connected,receivedBytes,sentBytes,spawnMessages)}
    $state|ConvertTo-Json -Depth 6 -Compress|Add-Content -LiteralPath "$folder/cohort.jsonl" -Encoding utf8
}
try {
    $null=Enter-LabLobby
    for($slot=2;$slot -le $n;$slot++){
        $null=Invoke-LabSetup "protocol-start $($Context.Port) $slot"
        Start-Sleep -Milliseconds 620
    }
    $limit=[DateTime]::UtcNow.AddSeconds(50)
    do {
        Start-Sleep -Seconds 1
        $all=@(Observe -ClientsOnly)
    } until(($all.Count -eq $n -and @($all|Where-Object {!$_.ready}).Count -eq 0) -or [DateTime]::UtcNow -ge $limit)
    Test-SunCohort 'joined'
    $null=Start-LabRound -Role Tutorial -God -Seconds 35
    $targets=$all.id -join '.'
    $null=Invoke-LabServer "/forcerole $targets Tutorial"
    $null=Invoke-LabServer "/god $targets enable"
    Start-Sleep -Seconds 4
    $me=Get-LabActor
    if($me.role -ne 'Tutorial'){throw "Wrong observer role $($me.role)"}
    foreach($mode in @('rings','streams')){
        Test-SunCohort "before-$mode"
        Start-Sleep -Seconds 14
        if($mode -eq 'rings') {
            $null=Invoke-LabServer "scarlet bridge $mode" -Expect "mode=$mode bgm=on"
        } else {
            $null=Invoke-LabServer "bsdemo $($me.id) canopy bridge $mode" -Expect "mode=$mode bgm=on"
        }
        Start-Sleep -Seconds 141
        $limit=[DateTime]::UtcNow.AddSeconds(10)
        do {
            $reply=(Invoke-LabServer 'bsdemo') -join ' '
            if($reply -match 'BSDONE'){break}
            if($reply -notmatch 'BSSTART|BSCLEANUP'){throw $reply}
            Start-Sleep -Milliseconds 500
        } until([DateTime]::UtcNow -ge $limit)
        if($reply -notmatch 'BSDONE completed'){throw "Cleanup timed out for $mode"}
        Test-SunCohort "after-$mode"
    }
    # Run a real cancellation after the music has started, separate from the measured pair.
    $null=Invoke-LabServer 'scarlet 0.335 300 -41.53 rings' -Expect 'mode=rings bgm=on'
    Start-Sleep -Seconds 17
    $null=Invoke-LabServer 'scarlet status' -Expect 'audio=[1-9]'
    $null=Invoke-LabServer 'scarlet stop' -Expect 'BSCLEANUP cancelled'
    Start-Sleep -Seconds 6
    $null=Invoke-LabServer 'scarlet status' -Expect 'BSDONE cancelled'
    Test-SunCohort 'after-cancel'
    Start-Sleep -Seconds 3
} finally {
    $null=Invoke-LabSetup 'protocol-stop'
    Start-Sleep -Seconds 3
}
