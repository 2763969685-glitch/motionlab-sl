param($Context)
$ErrorActionPreference='Stop'
if(!$Context.Bandwidth -or $Context.ProtocolPeers -ne 49){throw 'Requires 1+49 offline sessions with bandwidth enabled'}
$dir=$Context.Evidence
Add-Type -TypeDefinition @'
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
public sealed class LoadProcess : IDisposable {
    readonly Thread loop;
    volatile bool stop;
    public LoadProcess(int pid,string path){
        loop=new Thread(()=>Run(pid,path)){IsBackground=true};
        loop.Start();
    }
    void Run(int pid,string path){
        using(var p=Process.GetProcessById(pid))
        using(var w=new StreamWriter(path)){
            w.WriteLine("time,cpu,rss,private,cores,utc");
            while(!stop){
                try{
                    p.Refresh();
                    long stamp=Stopwatch.GetTimestamp(),utc=DateTime.UtcNow.Ticks;
                    w.WriteLine(string.Join(",",stamp,p.TotalProcessorTime.Ticks,
                        p.WorkingSet64,p.PrivateMemorySize64,Environment.ProcessorCount,utc));
                } catch(InvalidOperationException){return;}
                Thread.Sleep(50);
            }
        }
    }
    public void Dispose(){stop=true;loop.Join(3000);}
}
'@
function Save-Connections([string]$Name){
    $peers=@(((Invoke-LabSetup 'protocol-status').setupResponse|ConvertFrom-Json).peers)
    $people=@(Observe -ClientsOnly)
    $peers|Select-Object slot,localPort,netId,connected,ready,receivedBytes,sentBytes,receivedPackets,spawnMessages,movementMessages,settingsPacks,error|Export-Csv "$dir/$Name.csv"
    if($peers.Count -ne 49 -or @($peers|Where-Object {$_.error -or !$_.connected -or !$_.ready -or !$_.netId}).Count -or
       @($peers.localPort|Select-Object -Unique).Count -ne 49 -or $people.Count -ne 50 -or
       @($people|Where-Object {$_.dummy -or !$_.ready -or $_.role -ne 'FacilityGuard'}).Count -or
       @($people.id|Select-Object -Unique).Count -ne 50){throw "Bad cohort: $Name, $($people.Count) actors, $($peers.Count) peers"}
}
function Measure-Command([string]$Action){
    $r=(Invoke-LabServer "/nvload $Action") -join ' '
    Add-Content "$dir/load.txt" "$([DateTime]::UtcNow.ToString('o')) $r"
    if($r -notmatch 'NVLOAD stage=([0-9-]+).*error=\s*$'){throw $r}
    return [int]$Matches[1]
}
function Invoke-Comparison {
    $null=New-Item -Path "$dir/cold" -ItemType Directory -Force
    Save-Connections 'cold/before'
    $meter=[LoadProcess]::new($serverProcessId,"$dir/cold/process.csv")
    try{
        $null=Measure-Command 'cold'
        Start-Sleep -Seconds 97
        if((Measure-Command 'status') -ne 32){throw 'Cold/warm trials incomplete'}
    }finally{
        $meter.Dispose()
        $null=Measure-Command 'coldsave'
    }
    Save-Connections 'cold/after'
}
try{
    $null=Enter-LabLobby
    Start-Sleep -Seconds 6
    $null=Invoke-LabSetup 'protocol-movement on'
    foreach($slot in 2..50){
        $null=Invoke-LabSetup "protocol-start $($Context.Port) $slot"
        Start-Sleep -Milliseconds 510
        if($slot%10 -eq 0){Add-Content "$dir/load.txt" "request $slot"}
    }
    $deadline=[DateTime]::UtcNow.AddSeconds(40)
    do{
        Start-Sleep -Milliseconds 900
        $peers=@(((Invoke-LabSetup 'protocol-status').setupResponse|ConvertFrom-Json).peers)
        $bad=@($peers|Where-Object error)
        if($bad.Count){throw "Peer error: $($bad[0].slot) $($bad[0].error)"}
        $actors=@(Observe -ClientsOnly)
    }until(($actors.Count -eq 50 -and @($actors|Where-Object {!$_.ready}).Count -eq 0) -or [DateTime]::UtcNow -gt $deadline)
    if($actors.Count -ne 50){throw "Expected 50 players, got $($actors.Count)"}
    Add-Content "$dir/load.txt" 'joined 50'
    $dual=$env:NOCTURNE_DUAL -eq '1'
    if($dual){$null=Measure-Command 'dualclean'}else{$null=Measure-Command 'clean'}
    $specs=@(foreach($actor in $actors){
        $spec=@{name="p$($actor.id)";id=[int]$actor.id;role='FacilityGuard';god=$true}
        if(!$Context.Headless -and $actor.id -eq $Context.Actor.id){
            $spec.at='LCZ_CAFE'
            $spec.items=@('Medkit')
            $spec.only=$true
        }
        $spec
    })
    $null=Invoke-LabRpc @{op='scene';round='start';keep=@();actors=$specs;timeoutSeconds=45} -TimeoutSeconds 55
    if($dual){
        $r=(Invoke-LabServer '/nvload pid') -join ' '
        if($r -notmatch 'NVLOAD pid=(\d+)'){throw "$r"}
        $serverProcessId=[int]$Matches[1]
        $null=Measure-Command 'follow'
        $monitor=[LoadProcess]::new($serverProcessId,"$dir/process.csv")
        try {
            Save-Connections before
            Start-Sleep -Seconds 13
            $null=Invoke-LabSetup 'protocol-movement off'
            if(!$Context.Headless){
                $keys=@(((Invoke-LabSetup 'bindings').setupResponse|ConvertFrom-Json).entries|Where-Object {$_.id -in 742071,742072})
                if($keys.Count -ne 2 -or ($keys|Where-Object id -eq 742071).assigned -ne 'H' -or
                    ($keys|Where-Object id -eq 742072).assigned -ne 'J'){throw 'Missing H/J bindings'}
                $null=Invoke-LabPlay @(@{look='LCZ_CAFE';rate=0},@{dir='back';for=1.32},@{turn=158;rate=95},.5)
                $null=Set-LabLook -Yaw (Get-LabActor).look.yaw -Pitch -4
                # Extract stills from the finished clip. Early shot readbacks time out on long takes.
                $null=Invoke-LabPlay -Capture -Audio -ExpectAudio @(
                    1.55
                    @{tap='H';for=.60}
                    2.46
                    @{tap='J';for=.48}
                    1.19
                    1.78
                    @{turn=32;rate=16},@{turn=-32;rate=16},2.96
                    @{tap='H';for=.48}
                    1.17
                    1.88
                    @{tap='H';for=.48}
                    .87
                    3.1
                )
                $null=Measure-Command 'status'
            }
        } finally {
            $monitor.Dispose()
            $null=Measure-Command 'save'
        }
        Save-Connections after
        $null=New-Item -Path "$dir/trials" -ItemType Directory -Force
        Save-Connections 'trials/before'
        $monitor=[LoadProcess]::new($serverProcessId,"$dir/trials/process.csv")
        try {
            $null=Measure-Command 'dual'
            $deadline=[DateTime]::UtcNow.AddMinutes(5)
            do {
                Start-Sleep -Seconds 8
                $stage=Measure-Command 'status'
            } until($stage -eq 72 -or [DateTime]::UtcNow -gt $deadline)
            if($stage -ne 72){ throw "Expected 72 steps, got $stage" }
        } finally {
            $monitor.Dispose()
            $null=Measure-Command 'dualsave'
        }
        Save-Connections 'trials/after'
        Add-Content "$dir/load.txt" 'passed'
        return
    }
    if($Context.Headless){Start-Sleep -Seconds 7}else{Start-Sleep -Milliseconds 480}
    $r=(Invoke-LabServer '/nvload pid') -join ' '
    if($r -notmatch 'NVLOAD pid=(\d+)'){throw "$r"}
    $serverProcessId=[int]$Matches[1]
    if($Context.Headless -and $env:NOCTURNE_COLD -eq "1"){
        $null=Invoke-LabSetup 'protocol-movement off'
        Invoke-Comparison
        Add-Content "$dir/load.txt" 'passed'
        return
    }
    if(!$Context.Headless){$null=Measure-Command 'follow'}
    $monitor=[LoadProcess]::new($serverProcessId,"$dir/process.csv")
    try{
    Save-Connections 'before'
    if(!$Context.Headless){
        Start-Sleep -Seconds 7
        $null=Invoke-LabSetup 'protocol-movement off'
        $entry=@(((Invoke-LabSetup 'bindings').setupResponse | ConvertFrom-Json).entries|Where-Object id -eq 742071)
        if($entry.Count -ne 1 -or $entry[0].assigned -ne 'H'){throw 'H not bound'}
        $null=Invoke-LabPlay @(@{look='LCZ_CAFE';rate=0},@{dir='back';for=1.32},.5)
        $null=Set-LabLook -Yaw (Get-LabActor).look.yaw -Pitch -4
        $null=Invoke-LabPlay @(@{turn=158;rate=95},1.2)
        $null=Invoke-LabSetup 'protocol-movement on'
    }
        if(!$Context.Headless){
            Start-Sleep -Milliseconds 1200
            $null=Invoke-LabPlay -Capture -Audio -ExpectAudio @(
                @{for=1.55;shot='clear'}
                @{tap='H';for=.56;mark='first';shot='down'}
                @{for=.18;shot='lens'}
                @{for=.53;shot='gain'}
                @{for=1.35;shot='light-on'}
                @{turn=33;rate=20}
                @{for=.5;shot='light-turn'}
                @{tap='H';for=.47;mark='raise';shot='up'}
                @{for=.26;shot='hinge'}
                @{for=.71;shot='stowed'}
                @{for=1.82;shot='light-clear'}
            )
            $null=Measure-Command 'status'
            $null=Invoke-LabPlay @(@{turn=-191;rate=95},.5)
            $null=Invoke-LabServer '/nvbench dark' -Expect 'NVTEST'
            $null=Invoke-LabPlay -Capture -Audio -ExpectAudio @(
                @{for=1.7;shot='dark'}
                @{tap='H';for=.57;mark='night';shot='night-lens'}
                @{for=.60;shot='night-gain'}
                @{for=1.4;shot='night-on'}
                @{turn=40;rate=28}
                @{for=.58;shot='night-turn'}
                @{turn=-40;rate=28}
                .65
                @{tap='H';for=.43;mark='up';shot='night-up'}
                @{for=.83;shot='night-stowed'}
                @{for=1.80;shot='night-clear'}
            )
            $null=Measure-Command 'status'
        }elseif($env:NOCTURNE_PAIRED -eq "1"){
            $null=Invoke-LabSetup 'protocol-movement off'
            $null=Measure-Command 'pair'
            Start-Sleep -Seconds 73
            if((Measure-Command 'status') -ne 32){throw 'Paired cycles incomplete'}
        }else{
        $null=Measure-Command 'begin'
        Start-Sleep -Milliseconds 70700
        if((Measure-Command 'status') -ne 12){throw 'Standing cycles incomplete'}
        $null=Measure-Command 'turn'
        $null=Invoke-LabInput @{frames=1530;dx=.40} -TimeoutSeconds 55
        if((Measure-Command 'status') -ne 17){throw 'Turning cycle incomplete'}
        }
    }finally{
        $monitor.Dispose()
        $null=Measure-Command 'save'
    }
    Save-Connections 'after'
    if(!$Context.Headless -and $env:NOCTURNE_COLD -eq "1"){
        $null=Invoke-LabSetup 'protocol-movement off'
        $null=Invoke-LabServer '/nvbench bright' -Expect 'NVTEST'
        $null=New-Item -Path "$dir/reuse" -ItemType Directory -Force
        Save-Connections 'reuse/before'
        $null=Measure-Command 'follow'
        try{
            $null=Measure-Command 'scientists'
            Start-Sleep -Milliseconds 1250
            $null=Measure-Command 'guards'
            Start-Sleep -Milliseconds 4300
            $null=Invoke-LabPlay -Capture -Audio @(
                @{for=.65;shot='reuse-control'}
                @{tap='H';for=.71;shot='reuse-lens'}
                @{for=1.6;shot='reuse-hud'}
                @{tap='H';for=.68;shot='reuse-lift'}
                @{for=1.95;shot='reuse-clear'}
            )
        }finally{
            $null=Measure-Command 'reusesave'
        }
        Save-Connections 'reuse/after'
        if($env:NOCTURNE_ONLY_FILM -ne '1'){Invoke-Comparison}
    }
    Add-Content "$dir/load.txt" 'passed'
}finally{
    $null=Invoke-LabSetup 'protocol-stop'
}
