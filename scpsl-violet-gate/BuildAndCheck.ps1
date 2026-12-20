param([Parameter(Mandatory=$true)][string]$Managed)
$ErrorActionPreference = 'Stop'
$Managed = (Resolve-Path -LiteralPath $Managed).Path
Push-Location -LiteralPath $PSScriptRoot
try {
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $refs = 'LabApi','Assembly-CSharp','Assembly-CSharp-firstpass','UnityEngine.CoreModule','Mirror','CommandSystem.Core','UnityEngine','NorthwoodLib','Pooling','mscorlib','netstandard','System','System.Core' | ForEach-Object { "/reference:$managed\$_.dll" }
    & $csc /nologo /noconfig /nostdlib+ /utf8output /warnaserror+ /codepage:65001 /target:library /optimize+ /out:VioletGate.dll $refs PortalPattern.cs VioletGate.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
    foreach ($d in 'CommandSystem.Core','LabApi','Assembly-CSharp-firstpass','Mirror','UnityEngine.CoreModule','Pooling','Assembly-CSharp') {
        [void][Reflection.Assembly]::LoadFrom("$managed\$d.dll")
    }
    $pluginAssembly = [Reflection.Assembly]::LoadFrom("$pwd\VioletGate.dll")
    [void]$pluginAssembly.GetTypes()
    $plugin = [VioletGate.GatePlugin]::new()
    $command = [VioletGate.PortalCommand]::new()
    if ($command.Command -ne 'vportal') { throw 'Invalid command name' }
    $plugin.Enable()
    $plugin.Disable()
    Write-Host "Plugin enable/disable passed. RA command $($command.Command)."
    $game=[Reflection.Assembly]::LoadFrom("$managed\Assembly-CSharp.dll")
    $formatter=$game.GetType('Misc').GetMethod('FormatAvailable')
    $width = [VioletGate.PortalPattern]::Width
    $height = [VioletGate.PortalPattern]::Height
    $steps = [VioletGate.PortalPattern]::Steps
    $palette = [VioletGate.PortalPattern]::Palette
    if ($palette.Length -ne $steps) { throw 'Invalid palette' }
    [Mirror.Writer[string]]::write=[Action[Mirror.NetworkWriter,string]]{param($w,$s) [Mirror.NetworkWriterExtensions]::WriteString($w,$s)}
    [Mirror.Reader[string]]::read=[Func[Mirror.NetworkReader,string]]{param($r) return [Mirror.NetworkReaderExtensions]::ReadString($r)}
    $adv=[VioletGate.PortalPattern].Assembly.GetType("VioletGate.Gate").GetMethod("Advance",[Reflection.BindingFlags]"Static,NonPublic")
    $gateType=$adv.DeclaringType
    $clock=$gateType.GetMethod("NextDeadline",[Reflection.BindingFlags]"Static,NonPublic")
    $interval=$gateType.GetField("AdmissionInterval",[Reflection.BindingFlags]"Static,NonPublic").GetRawConstantValue()
    foreach($fps in 15,30,60,144) {
        $clockNow=0.0
        $next=$interval
        $count=1
        for ($frame=1;$frame -le 10*$fps -and $count -lt 40;$frame++) {
            $clockNow+=1.0/$fps
            if ($frame -eq $fps) { $clockNow+=0.75 }
            if ($clockNow+0.001 -lt $next) {continue}
            $next=$clock.Invoke($null,@($next,$clockNow,$interval))
            if ($next -lt $clockNow+$interval*0.749) {throw 'Admission backlog was not discarded'}
            $count++
        }
        if ($count -ne 40) {throw 'Admissions stalled'}
    }
    Write-Host 'Verified admission deadlines after a simulated 750 ms stall.'
    $writer=[Mirror.NetworkWriter]::new()
    $slots=[Mirror.SyncList[string]]::new()
    $peer=[Mirror.SyncList[string]]::new()
    $slots.IsWritable=[Func[bool]]{return $true}
    $slots.IsRecording=[Func[bool]]{return $true}
    $peer.IsRecording=[Func[bool]]{return $false}
    0..($steps-1) | ForEach-Object {$slots.Add([VioletGate.PortalPattern]::ColorTag($_,0))}
    $slots.ClearChanges()
    $slots.OnSerializeAll($writer)
    $peer.OnDeserializeAll([Mirror.NetworkReader]::new($writer.ToArraySegment()))

    # A newly admitted observer can join while older observers have unsent changes.
    # Mirror must let the new observer skip the prefix already in the full snapshot.
    $legacy=[Mirror.SyncList[string]]::new()
    $legacy.IsWritable=$slots.IsWritable
    $legacy.IsRecording=$slots.IsRecording
    0..($steps-1) | ForEach-Object {$legacy.Add([VioletGate.PortalPattern]::ColorTag($_,0))}
    $legacy.ClearChanges()
    foreach ($batch in 1,2,4) {
        $oldBytes=0
        $newBytes=0
        for ($i=1;$i -le 48;$i++){
            $adv.Invoke($null,(,$slots))
            if (($i-1) % $batch -eq 0) {
                $late=[Mirror.SyncList[string]]::new()
                $late.IsRecording=[Func[bool]]{return $false}
                $writer.Reset()
                $slots.OnSerializeAll($writer)
                $late.OnDeserializeAll([Mirror.NetworkReader]::new($writer.ToArraySegment()))
            }
            for ($k=0;$k -lt $steps;$k++) {
                $legacy[$k]=[VioletGate.PortalPattern]::ColorTag($k,$i)
            }
            if ($i % $batch) {continue}
            $writer.Reset()
            $legacy.OnSerializeDelta($writer)
            $oldBytes+=$writer.Position
            $writer.Reset()
            $slots.OnSerializeDelta($writer)
            $newBytes+=$writer.Position
            $peer.OnDeserializeDelta([Mirror.NetworkReader]::new($writer.ToArraySegment()))
            $late.OnDeserializeDelta([Mirror.NetworkReader]::new($writer.ToArraySegment()))
            if ($peer.Count -ne $steps -or $late.Count -ne $steps) {throw 'Palette length drift'}
            for ($k=0;$k -lt $steps;$k++){
                if ($peer[$k] -cne $legacy[$k] -or $late[$k] -cne $legacy[$k]) {throw "Desync at step $i, slot $k"}
            }
            $legacy.ClearChanges()
            $slots.ClearChanges()
        }
        Write-Host "Same grid, SyncList batch=$batch, 48 frames, full palette=$oldBytes B, rotation=$newBytes B"
    }
    foreach ($reverse in $false,$true) {
        $fmt = [VioletGate.PortalPattern]::Format($reverse)
        $frames = [Collections.Generic.HashSet[string]]::new()
        for ($frame=0; $frame -le $steps; $frame++){
            $values = [object[]]@(0..($steps-1) | ForEach-Object { [VioletGate.PortalPattern]::ColorTag($_,$frame) })
            $s = $formatter.Invoke($null,@($fmt,$values))
            if ($s.Contains('{') -or $s.Contains('}')) {throw 'Unresolved variable'}
            if ($frame -eq 0) { $first = $s }
            if ($frame -eq $steps -and $first -cne $s) {throw 'Animation does not loop'}
            [void]$frames.Add($s)
            $rows = $s.Substring($s.IndexOf('<size=1>')).Split([char]10)
            if ($rows.Length -ne $height) {throw 'Unexpected height'}
            for ($y=0; $y -lt $height; $y++) {
                $x = 0
                foreach ($run in [regex]::Matches($rows[$y],'<#([0-9A-F]{6})>(\u2588+)')) {
                    $actual = $run.Groups[1].Value
                    for ($n=0; $n -lt $run.Groups[2].Length; $n++) {
                        $col = if ($reverse) {$width-1-$x} else {$x}
                        $phase = [VioletGate.PortalPattern]::Phase($col,$y)
                        if ($actual -cne $palette[($phase+$frame)%$steps]) { throw "Bad pixel at $x $y" }
                        $x++
                    }
                }
                if ($x -ne $width) {throw 'Unexpected width'}
            }
        }
        if ($frames.Count -ne $steps) {throw 'Repeated frame'}
        Write-Host ("Verified reverse={0}, {1} frames + loop, {2}x{3} pixels, template {4} bytes." -f $reverse,$frames.Count,$width,$height,[Text.Encoding]::UTF8.GetByteCount($fmt))
    }
} finally {
    Pop-Location
}
