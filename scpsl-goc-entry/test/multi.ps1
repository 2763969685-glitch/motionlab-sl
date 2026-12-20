param($Context)
$ErrorActionPreference='Stop'
$dir=Join-Path $Context.Evidence 'goc'
$ids=@($Context.ClientIds)
$count=$ids.Count+[int]$Context.ProtocolPeers
if(!$Context.Bandwidth -or $count -lt 2){ throw 'Start at least two loopback sessions with --bandwidth' }
function Wait-GocFile([string]$Name,[int]$Seconds){
    $until=[datetime]::UtcNow.AddSeconds($Seconds)
    while(!(Test-Path -LiteralPath (Join-Path $dir $Name) -PathType Leaf)){
        if([datetime]::UtcNow -gt $until){ throw "GOC timeout waiting for $Name" }
        if((Test-Path "$dir/status.txt") -and (Select-String -Path "$dir/status.txt" -Quiet -Pattern 'Scene error|aborted|setup error|No local Tutorial')){throw 'Show interrupted'}
        Start-Sleep -Milliseconds 120
    }
}
function Confirm-GocCohort([string]$Phase){
    $people=@(Observe -ClientsOnly)
    if($people.Count -ne $count -or @($people|Where-Object{!$_.ready -or $_.dummy -or $_.role -ne 'Tutorial'}).Count -or @($people.id|Select-Object -Unique).Count -ne $count){throw "Incomplete $Phase cohort"}
    if($Context.ProtocolPeers){
        $peers=@(((Invoke-LabSetup 'protocol-status').setupResponse|ConvertFrom-Json).peers)
        if($peers.Count -ne $Context.ProtocolPeers -or @($peers|Where-Object{$_.error -or !$_.connected}).Count){throw "Bad $Phase transport"}
        $peers|Select-Object slot,connected,receivedBytes,sentBytes,spawnMessages|ConvertTo-Json|Set-Content "$dir/peers-$Phase.json" -Encoding utf8
    }
}
Wait-GocFile 'status.txt' 15
$recording=@()
try {
    if($Context.ProtocolPeers){
        if(!$Context.Headless -or $ids.Count -ne 1){throw 'Peers require a single headless client'}
        $null=Enter-LabLobby
        Start-Sleep -Seconds 5
        for($slot=2;$slot -le $count;$slot++){
            $null=Invoke-LabSetup "protocol-start $($Context.Port) $slot"
            Start-Sleep -Milliseconds 460
        }
        $until=[DateTime]::UtcNow.AddSeconds(55)
        do{
            Start-Sleep -Seconds 1
            $people=@(Observe -ClientsOnly)
        }while(($people.Count -ne $count -or @($people|Where-Object{!$_.ready}).Count) -and [DateTime]::UtcNow -lt $until)
        if($people.Count -ne $count){throw "Incomplete lobby: $($people.Count) of $count"}
    }
    $null=Start-LabRound
    Start-Sleep -Seconds 4
    $people=@(Observe -ClientsOnly)
    if($people.Count -ne $count){throw "Lost $count sessions before setup"}
    $targets=$people.id -join '.'
    $null=Invoke-LabServer "/forcerole $targets Tutorial"
    Start-Sleep -Milliseconds 7300
    if(!(Select-String -LiteralPath "$dir/status.txt" -SimpleMatch 'READY at local port' -Quiet)){throw 'GOC not ready'}
    Confirm-GocCohort 'start'
    if(!$Context.Headless){
        foreach($cid in $ids){
            $status=(Invoke-LabSetup 'record-start goc-normal' -ClientId $cid).setupResponse | ConvertFrom-Json
            $recording+=$cid
            $until=[datetime]::UtcNow.AddSeconds(18)
            while($status.phase -eq 'starting' -and [DateTime]::UtcNow -lt $until){
                Start-Sleep -Milliseconds 80
                $status=(Invoke-LabSetup 'record-status' -ClientId $cid).setupResponse | ConvertFrom-Json
            }
            if($status.phase -ne 'recording' -or $status.error){throw "Recorder error. $($status.error)"}
        }
    }
    $stamp=[ordered]@{utcTicks=[datetime]::UtcNow.Ticks;qpc=[Diagnostics.Stopwatch]::GetTimestamp();frequency=[Diagnostics.Stopwatch]::Frequency;count=$count}
    $stamp|ConvertTo-Json|Set-Content "$dir/clock-real.json" -Encoding utf8
    Set-Content -LiteralPath "$dir/replay.tmp" -Value once -Encoding ascii
    Move-Item -LiteralPath "$dir/replay.tmp" -Destination "$dir/replay"
    Wait-GocFile 'cue-real' 12
    Wait-GocFile 'ended-real' 60
    Start-Sleep -Milliseconds 1350
    Confirm-GocCohort 'end'
    $lines=Get-Content "$dir/status.txt"
    if(!($lines -match "SHOW complete .*live=0 viewers=$count$") -or @($lines -match 'Seat \d+ present=True writes=[1-9]\d* hints=[1-9]\d*').Count -ne $count){throw 'Bad completion record'}
} finally {
    if($recording.Count){Complete-LabRecordings -ClientIds $recording}
    if($Context.ProtocolPeers){$null=Invoke-LabSetup 'protocol-stop'}
}
