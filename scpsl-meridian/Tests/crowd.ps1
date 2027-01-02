param($Context)
$ErrorActionPreference='Stop'
if(!$Context.Headless -or !$Context.Bandwidth -or $Context.ClientIds.Count -ne 1 -or $Context.ProtocolPeers -lt 1){
    throw 'Use an isolated protocol cohort with transport counters'
}
$n=$Context.ProtocolPeers+1
function Save-MeridianCohort([string]$Phase) {
    $actors=@(Observe -ClientsOnly)
    $peerSet=@(((Invoke-LabSetup 'protocol-status').setupResponse|ConvertFrom-Json).peers)
    if($actors.Count -ne $n -or @($actors|Where-Object {!$_.ready -or $_.dummy}).Count -ne 0 -or
        @($actors.userId|Select-Object -Unique).Count -ne $n -or $peerSet.Count -ne $n-1 -or
        @($peerSet|Where-Object {!$_.connected -or $_.netId -eq 0 -or $_.error}).Count -ne 0){
        throw "Incomplete cohort $Phase"
    }
    $check=@{utc=[DateTime]::UtcNow.ToString('o');phase=$Phase;clients=$actors.Count
        roles=@($actors|Group-Object role|Select-Object Name,Count)
        peers=@($peerSet|Select-Object slot,connected,receivedBytes,sentBytes,spawnMessages)}
    $check|ConvertTo-Json -Compress -Depth 6|Add-Content -LiteralPath "$($Context.Evidence)/cohort.jsonl" -Encoding utf8
}
try {
    $null=Enter-LabLobby
    foreach($slot in 2..$n){
        $null=Invoke-LabSetup "protocol-start $($Context.Port) $slot"
        Start-Sleep -Milliseconds 650
    }
    $until=[DateTime]::UtcNow.AddSeconds(50)
    do {
        Start-Sleep -Seconds 1
        $roster=@(Observe -ClientsOnly)
    } until(($roster.Count -eq $n -and @($roster|Where-Object {!$_.ready}).Count -eq 0) -or [DateTime]::UtcNow -ge $until)
    Save-MeridianCohort 'joined'
    $null=Start-LabRound -Role Tutorial -God -Seconds 35
    $ids=$roster.id -join '.'
    $null=Invoke-LabServer "/forcerole $ids Tutorial"
    $null=Invoke-LabServer "/god $ids enable"
    Start-Sleep -Seconds 5
    # Same map and same connections. Bracket the controls with two repetitions.
    foreach($case in @('BatchA','Default','Short','BatchB')){
        Save-MeridianCohort "before-$case"
        Start-Sleep -Seconds 12
        $window=if($case -eq 'Short'){20}elseif($case -eq 'Default'){0}else{24}
        $cmd=if($window){"meridian batch $window bridge"}else{'meridian bridge'}
        $null=Invoke-LabServer $cmd -Expect 'MDSTART target=0.335,300.000,-41.530'
        Start-Sleep -Seconds 12
        $null=Invoke-LabServer 'meridian status' -Expect 'playing .*sent=[1-9]'
        Start-Sleep -Seconds 20
        $null=Invoke-LabServer 'meridian status' -Expect 'MDDONE .*live=0 .*sent=226/226 skipped=0'
        Save-MeridianCohort "after-$case"
    }
    $me=Get-LabActor
    $null=Invoke-LabServer "meridian batch 24 $($me.id) 0.335 300 -41.53" -Expect 'MDSTART'
    Start-Sleep -Seconds 17
    $null=Invoke-LabServer 'meridian status' -Expect 'playing .*sent=[1-9]'
    $null=Invoke-LabServer 'meridian stop' -Expect 'MDSTOP'
    Start-Sleep -Seconds 9
    $null=Invoke-LabServer 'meridian status' -Expect 'MDSTOP live=0 audio=closed'
    Save-MeridianCohort 'after-cancel'
} finally {
    $null=Invoke-LabSetup 'protocol-stop'
    Start-Sleep -Seconds 3
}
