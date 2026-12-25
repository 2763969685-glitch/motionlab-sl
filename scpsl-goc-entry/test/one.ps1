param($Context)
$ErrorActionPreference='Stop'
$dir=Join-Path $Context.Evidence 'goc'
function Wait-GocFile([string]$Name,[int]$Seconds){
    $until=[datetime]::UtcNow.AddSeconds($Seconds)
    $path=Join-Path $dir $Name
    while(!(Test-Path -LiteralPath $path -PathType Leaf)){
        if([datetime]::UtcNow -gt $until){ throw "GOC timeout waiting for $Name" }
        Start-Sleep -Milliseconds 100
    }
}
Wait-GocFile 'status.txt' 12
if($Context.CapacityProfile -ne 'compact'){ $null=Invoke-LabSetup 'graphics-max' }
$null=Start-LabRound -Role Tutorial -God
Start-Sleep -Milliseconds 6500
if(!(Select-String -LiteralPath "$dir/status.txt" -SimpleMatch 'READY at local port' -Quiet)){ throw 'GOC stage not ready' }
$null=Invoke-LabScreenshot -Name 'before-goc'
foreach ($take in @('once')) {
$tag=if($take -eq 'half'){''}else{'-real'}
$name=if($take -eq 'half'){'goc-flight'}else{'goc-normal'}
$opened=$false
try {
    $status=(Invoke-LabSetup "record-start $name").setupResponse | ConvertFrom-Json
    $opened=$true
    $end=[datetime]::UtcNow.AddSeconds(18)
    while($status.phase -eq 'starting' -and [DateTime]::UtcNow -lt $end) {
        Start-Sleep -Milliseconds 70
        $status=(Invoke-LabSetup 'record-status').setupResponse | ConvertFrom-Json
    }
    if ($status.phase -ne 'recording' -or $status.error){throw "Cannot record. $($status.error)"}
    $stamp=[ordered]@{utcTicks=[datetime]::UtcNow.Ticks;qpc=[Diagnostics.Stopwatch]::GetTimestamp();frequency=[Diagnostics.Stopwatch]::Frequency;recorder=$status}
    $stamp | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath "$dir/clock$tag.json" -Encoding utf8
    Set-Content -LiteralPath "$dir/replay" -Value $take -Encoding ascii
    Wait-GocFile "cue$tag" 10
    Wait-GocFile "ended$tag" 105
    Start-Sleep -Milliseconds 640
} finally {
    if($opened){Complete-LabRecordings}
}
Start-Sleep -Milliseconds 650
}
$null=Invoke-LabScreenshot -Name 'after-goc'
if(!(Select-String -LiteralPath "$dir/status.txt" -Pattern 'SHOW complete .* live=0' -Quiet)){throw 'Show did not finish cleanly'}
