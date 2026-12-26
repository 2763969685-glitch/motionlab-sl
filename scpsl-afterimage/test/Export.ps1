param([Parameter(Mandatory)][string]$Evidence,
      [ValidateSet('classic','gold','all')][string]$Mode='classic',
      [string]$Out=(Join-Path $PSScriptRoot '../output'))
$ErrorActionPreference='Stop'
# The capture continues while the scene changes. Use the runner's per-action
# clock to cut away those intervals, without replacing any UI, pixels or sounds.
$Evidence=(Resolve-Path -LiteralPath $Evidence).Path
$null=New-Item $Out -ItemType Directory -Force
$Out=(Resolve-Path -LiteralPath $Out).Path
$result=Get-Content "$Evidence/result.json" -Encoding utf8 -Raw | ConvertFrom-Json
if(!$result.passed -or $result.headless -or $result.renderless){throw 'A successful graphical capture is required'}
$segments=Get-Content "$Evidence/capture-segments.json" -Encoding utf8 -Raw | ConvertFrom-Json
$plays=Get-Content "$Evidence/play.jsonl" -Encoding utf8 | ForEach-Object {$_|ConvertFrom-Json}
$cues=Get-Content "$Evidence/cues.txt" -Encoding utf8
$teams=@('blue','green')
if($Mode -eq 'gold'){$teams=@('gold')}
if($Mode -eq 'all'){$teams+='gold'}
$expected=if(@($plays|Where-Object {$_.shots.'gold-title'}).Count){3}else{2}
if(@($cues|Where-Object {$_ -match 'AFTERIMAGE_ACTIVE 0'}).Count -ne $expected){throw 'Missing completion receipt'}
function Format-Seconds([double]$t){$t.ToString('0.00000',[CultureInfo]::InvariantCulture)}
function Find-Segment([string]$id){
    $found=@($segments|Where-Object id -eq $id)
    if($found.Count -ne 1){throw "Expected one segment for $id"}
    return $found[0]
}
$filters=@()
$notes=@()
$seq=0
foreach($name in $teams){
    $primary=@($plays|Where-Object {$_.shots."$name-title"})
    $lead=@($plays|Where-Object {$_.shots."$name-lead"})
    if($primary.Count -ne 1 -or $lead.Count -ne 1){throw "Missing views for $name"}
    $s=Find-Segment $primary[0].play
    $pre=Find-Segment $lead[0].play
    if($s.clip -ne $pre.clip -or ($seq -and $s.clip -ne $clip)){throw 'Only continuous recordings are expected'}
    $clip=$s.clip
    $from=Format-Seconds ([math]::Max($pre.startSeconds,$s.startSeconds-0.57))
    $to=Format-Seconds ($s.startSeconds + $s.durationSeconds - .13)
    $filters+="[0:v]trim=start=${from}:end=$to,setpts=PTS-STARTPTS[v$seq]"
    $filters+="[0:a]atrim=start=${from}:end=$to,asetpts=PTS-STARTPTS,afade=t=in:d=0.045,afade=t=out:st=$(Format-Seconds ([double]$to-[double]$from-.07)):d=0.06[a$seq]"
    $notes+=[ordered]@{team=$name;sourceIn=[double]$from;sourceOut=[double]$to;action=$s.id}
    foreach($moment in 'title','order','letters','pulse','tail'){
        Copy-Item -LiteralPath $primary[0].shots."$name-$moment" -Destination "$Out/$name-$moment.png" -Force
    }
    $seq++
}
$inputs=(0..($seq-1)|ForEach-Object {"[v$_][a$_]"}) -join ''
$filters+="$($inputs)concat=n=$($seq):v=1:a=1[v][a]"
$movie=if($Mode -eq 'gold'){"$Out/Afterimage-Gold-SL.mp4"}elseif($Mode -eq 'all'){"$Out/Afterimage-All-SL.mp4"}else{"$Out/Afterimage-SL.mp4"}
& ffmpeg -nostdin -v error -y -i $clip -filter_complex ($filters -join ';') -map '[v]' -map '[a]' -c:v libx264 -preset fast -threads 5 -crf 15 -pix_fmt yuv420p -c:a aac -b:a 160k -movflags +faststart $movie
if($LASTEXITCODE){throw 'Encoding failed'}
& ffmpeg -nostdin -v error -xerror -i $movie -f null -
if($LASTEXITCODE){throw 'Decode failed'}
$check=& ffprobe -v error -count_frames -show_entries 'stream=codec_name,width,height,nb_read_frames,r_frame_rate,duration' -of json $movie | ConvertFrom-Json
if($LASTEXITCODE -or $check.streams[0].width -ne 1280 -or $check.streams[0].height -ne 720 -or $check.streams[1].codec_name -ne 'aac'){throw 'Unexpected output'}
$total=($notes|ForEach-Object {$_.sourceOut-$_.sourceIn}|Measure-Object -Sum).Sum
if([math]::Abs([double]$check.streams[0].duration - $total) -gt .1){throw 'Duration mismatch'}
$manifest=[ordered]@{evidence=Split-Path $Evidence -Leaf;video=Split-Path $clip -Leaf;sourceHash=(Get-FileHash $clip).Hash;
    capturePreset=$result.capturePreset;graphicsPreset=$result.graphicsPreset;cadence=$result.cadence;cuts=$notes;streams=$check.streams;triggers=$cues}
$manifest|ConvertTo-Json -Depth 8 | Set-Content "$Out/recording.json" -Encoding utf8
$check.streams | Format-Table
