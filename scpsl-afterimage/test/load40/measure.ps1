param($Context)
$ErrorActionPreference='Stop'
if(!$Context.Headless -or $Context.ClientIds.Count -ne 1 -or !$Context.Bandwidth -or $Context.ProtocolPeers -ne 39){
    throw 'Requires --headless --clients 1 --protocol-peers 39 --bandwidth'
}
$dir=Join-Path $Context.Evidence 'cohort'
$null=New-Item -Path $dir -ItemType Directory -Force
function Write-CohortLog([string]$Message){
    Add-Content -LiteralPath "$dir/load.txt" -Value "$([DateTime]::UtcNow.ToString('O')) $Message" -Encoding utf8
}
function Invoke-CohortMeter([string]$Action,[int]$Expected,[int]$Running){
    $reply=(Invoke-LabServer "/aicohort $Action") -join ' '
    Write-CohortLog "$Action $reply"
    if($reply -notmatch 'AICOHORT ok completed=(\d+) running=(\d+) role=(\w+) hintId=(\d+)'){throw $reply}
    if([int]$Matches[1] -ne $Expected -or [int]$Matches[2] -ne $Running){throw "Unexpected stage $reply"}
    if($Action -eq 'init'){return [int]$Matches[4]}
}
function Get-CohortPeers {
    $peers=@(((Invoke-LabSetup 'protocol-status').setupResponse|ConvertFrom-Json).peers)
    foreach($peer in $peers){if($peer.error){throw "Slot $($peer.slot) failed $($peer.error)"}}
    return $peers
}
function Save-CohortPeers([string]$Label,[string]$Edge,[string]$Role){
    $peers=@(Get-CohortPeers)
    $actors=@(Observe -ClientsOnly)
    foreach($p in $peers){
        $hint=@($p.messages | Where-Object {[int]$_.id -eq $hintId})
        $hintCount=if($hint.Count){[long]$hint[0].count}else{0}
        $p | Add-Member -NotePropertyName hintMessages -NotePropertyValue $hintCount
    }
    $peers | Select-Object @{n='label';e={$Label}},@{n='edge';e={$Edge}},slot,localPort,netId,connected,ready,receivedBytes,sentBytes,receivedPackets,spawnMessages,movementMessages,settingsPacks,error,hintMessages |
        Export-Csv -LiteralPath "$dir/peers.csv" -Append -Encoding utf8
    if($peers.Count -ne 39 -or @($peers | Where-Object {!$_.connected -or !$_.ready -or !$_.netId -or !$_.localPort}).Count -or
       @($peers.localPort | Select-Object -Unique).Count -ne 39 -or @($peers.netId | Select-Object -Unique).Count -ne 39 -or
       (($peers.slot | Sort-Object {[int]$_}) -join ',') -ne ((2..40) -join ',') -or
       $actors.Count -ne 40 -or @($actors.id | Select-Object -Unique).Count -ne 40 -or
       @($actors | Where-Object {$_.dummy -or !$_.ready -or $_.role -ne $Role}).Count){
        throw "Invalid cohort $Label $Edge, peers=$($peers.Count) actors=$($actors.Count)"
    }
    foreach($p in $peers){
        $key=[int]$p.slot
        if($previous.ContainsKey($key)){
            $prior=$previous[$key]
            if($prior.localPort -ne $p.localPort -or $prior.netId -ne $p.netId){throw "Peer replaced in slot $key"}
            if($Edge -eq 'after' -and ($p.receivedBytes -le $prior.receivedBytes -or $p.sentBytes -le $prior.sentBytes)){
                throw "No bidirectional traffic for $Label slot $key"
            }
        }
        $previous[$key]=$p
    }
    Write-CohortLog "$Label $Edge role=$Role ready=40 peers=39"
}
$previous=@{}
try{
    $null=Enter-LabLobby
    Start-Sleep -Seconds 6
    $null=Invoke-LabSetup 'protocol-movement on'
    foreach($slot in 2..40){
        $null=Invoke-LabSetup "protocol-start $($Context.Port) $slot"
        Start-Sleep -Milliseconds 510
        if($slot%10 -eq 0){Write-CohortLog "requested $slot"}
    }
    $deadline=[DateTime]::UtcNow.AddSeconds(50)
    do{
        Start-Sleep -Milliseconds 900
        $peers=@(Get-CohortPeers)
        $actors=@(Observe -ClientsOnly)
        $joined=$actors.Count -eq 40 -and $peers.Count -eq 39 -and
            @($peers | Where-Object {!$_.connected -or !$_.ready -or !$_.netId}).Count -eq 0 -and
            @($actors | Where-Object {!$_.ready -or $_.dummy}).Count -eq 0
    }until($joined -or [DateTime]::UtcNow -gt $deadline)
    if(!$joined -or @($actors.id | Select-Object -Unique).Count -ne 40 -or
       @($actors.userId | Select-Object -Unique).Count -ne 40){throw "Expected 40 distinct ready identities, got $($actors.Count)"}
    Write-CohortLog 'joined 40 independent identities'
    $role='NtfSergeant'
    $specs=@(foreach($actor in $actors){
        @{name="p$($actor.id)";id=[int]$actor.id;role=$role;god=$true}
    })
    $null=Invoke-LabRpc @{op='scene';round='start';keep=@();actors=$specs;timeoutSeconds=45} -TimeoutSeconds 55
    $null=Invoke-LabSetup 'protocol-movement off'
    Start-Sleep -Seconds 9
    $hintId=Invoke-CohortMeter 'init' 0 0
    $done=0
    foreach($label in 'blue_old','blue_new','gold_old','gold_new','green_new','green_old'){
        if($label -eq 'green_new'){
            $role='ChaosRifleman'
            Invoke-CohortMeter 'chaos' $done 0
            Start-Sleep -Seconds 9
        }
        Save-CohortPeers $label 'before' $role
        Invoke-CohortMeter $label $done 1
        # Sampling runs in the server's main loop. No observer or console queries in the windows.
        Start-Sleep -Milliseconds 18300
        $done++
        Invoke-CohortMeter 'status' $done 0
        Save-CohortPeers $label 'after' $role
    }
    $null=Invoke-LabSetup 'protocol-stop'
    Start-Sleep -Seconds 3
    $left=@(Observe -ClientsOnly)
    if($left.Count -ne 1 -or !$left[0].ready -or $left[0].userId -ne $Context.Actor.userId){
        throw 'Full client did not remain connected after stopping peers'
    }
    Write-CohortLog 'passed'
}finally{
    $null=Invoke-LabSetup 'protocol-stop'
}
