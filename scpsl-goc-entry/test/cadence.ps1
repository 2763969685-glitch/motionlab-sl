param([switch]$Save)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
Add-Type -Path @("$project/src/GridPacer.cs","$PSScriptRoot/GridCadence.cs")
$rows=Import-Csv -LiteralPath "$project/results/fleet/grid-cells.csv"
$spans=@(@(5,0.22,4.5),@(6,5.53,10.5),@(0,21.8,27.5),@(2,35.23,39.65))
$lines=@('stage,seats,hz,stall_ms,loaded_server,expected,loaded,carriers,steps,peak,margin_ms')
foreach($span in $spans){
    $stage=$span[0]
    $cells=@($rows|Where-Object {[int]$_.stage -eq $stage}|Sort-Object {[int]$_.cell})
    if($cells.Count -ne 6){throw "Expected six cells for scene $stage"}
    $sizes=[int[]]@($cells|ForEach-Object {[int]$_.count})
    $lines+=[GridCadence]::Exercise($stage,$sizes,$span[1],$span[2])
}
$file="$project/results/cadence.csv"
if($Save){Set-Content -LiteralPath $file -Value $lines -Encoding utf8}
if(Compare-Object -ReferenceObject $lines -DifferenceObject (Get-Content -LiteralPath $file) -SyncWindow 0){throw 'Cadence data changed'}
$cases=@(Import-Csv -LiteralPath $file)
if($cases.Count -ne 256){throw 'Wrong case count'}
$margin=($cases|ForEach-Object {[int]$_.margin_ms}|Measure-Object -Minimum).Minimum
"Verified $($cases.Count) scheduler cases, minimum margin $margin ms"
