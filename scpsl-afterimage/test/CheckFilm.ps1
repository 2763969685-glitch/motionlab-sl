$ErrorActionPreference='Stop'
# Run with PowerShell 7. The two stubs only represent the text parameters.
# This check touches no installed game client or server.
$film=Get-Content "$PSScriptRoot/../src/Film.cs" -Encoding UTF8 -Raw
$extra=@'
namespace Hints
{
    public abstract class HintParameter { public string Text; }
    public sealed class StringHintParameter:HintParameter
    { public StringHintParameter(string s){ Text=s; } }
}
namespace Afterimage
{
    public static class InspectFilm
    {
        public static string[] All(bool chaos,bool gold)
        {
            var lines=new string[Film.Count];
            int last=-1, total=0;
            for(int i=0;i<lines.Length;i++)
            {
                var frame=Film.Get(chaos,i,gold);
                string raw=frame.Body;
                var pieces=Array.ConvertAll<HintParameter,object>(frame.Parameters,x=>x.Text);
                if(!Object.ReferenceEquals(frame,Film.Get(chaos,i,gold)))throw new Exception("Cache missed "+i);
                int sample=Film.Sample(i,gold);
                bool send=sample!=last;
                if(sample>i||sample<last)throw new Exception("Bad sample at "+i);
                if(send){
                    if(sample!=i)throw new Exception("Bad refresh "+i);
                    for(int j=last;j>=0 && j<i;j++){
                        float reserve=Film.Lifetime(j,gold)-(i-j)/(float)Film.Fps;
                        if(reserve<.16f)throw new Exception("Insufficient hold at "+j);
                    }
                    total++;last=i;
                }
                string formatted=String.Format(CultureInfo.InvariantCulture,raw,pieces);
                if(formatted!=Film.Render(chaos,i,gold))throw new Exception("Packed text differs at "+i);
                if(formatted.Contains("{") || formatted.Contains("}") || formatted.Contains("NaN") || formatted.Contains("Infinity"))
                    throw new Exception("Bad template "+i);
                if(!formatted.StartsWith("<line-height=0%>") || !formatted.EndsWith("</line-height>"))
                    throw new Exception("Missing anchors "+i);
                if(Encoding.UTF8.GetByteCount(raw)>16000)throw new Exception("Large frame "+i);
                if(Encoding.UTF8.GetByteCount(formatted)>30000)throw new Exception("Large expanded frame "+i);
                if(i==2*Film.Fps && (!formatted.Contains(chaos?"混":"九")||!formatted.Contains(chaos?"接应":"护送")))
                    throw new Exception("Missing title");
                if(i==5*Film.Fps && !formatted.Contains(chaos?"混沌分裂者":"九尾狐"))
                    throw new Exception("Missing objective");
                if(i==Film.Count-1 && (formatted.Contains("<mark")||formatted.Contains("撤离")))
                    throw new Exception("Visible at end");
                foreach(string tag in new[]{"mark","b","i","rotate","mspace","cspace","size"})
                {
                    int starts=System.Text.RegularExpressions.Regex.Matches(formatted,"<"+tag+"(?:=|>)").Count;
                    int ends=System.Text.RegularExpressions.Regex.Matches(formatted,"</"+tag+">").Count;
                    if(starts!=ends)throw new Exception("Unbalanced "+tag+" in frame "+i);
                }
                int paramBytes=0;
                foreach(var field in frame.Parameters)paramBytes+=Encoding.UTF8.GetByteCount(field.Text);
                if(i==2*Film.Fps && gold!=formatted.Contains("○"))throw new Exception("Wrong theme");
                lines[i]=String.Join(",",(chaos?"chaos":"mtf")+(gold?"_gold":""),i,Encoding.UTF8.GetByteCount(raw),Encoding.UTF8.GetByteCount(formatted),paramBytes,send?1:0,frame.Parameters.Length);
            }
            if(total!=(gold?36:37))throw new Exception("Unexpected send schedule");
            for(int j=last;j<Film.Count;j++)
                if(Math.Abs(Film.Lifetime(j,gold)*Film.Fps+j-Film.Count)>.001f)throw new Exception("End time");
            return lines;
        }
        public static void Clear(){Film.Clear();}
    }
}
'@
Add-Type -TypeDefinition ($film+[Environment]::NewLine+$extra)
$old=[Threading.Thread]::CurrentThread.CurrentCulture
try {
    [Threading.Thread]::CurrentThread.CurrentCulture='de-DE'
    function Get-Frames {
        "team,index,packedUtf8,expandedUtf8,paramUtf8,send,parameters"
        foreach($gold in $false,$true){foreach($chaos in $false,$true){[Afterimage.InspectFilm]::All($chaos,$gold)}}
    }
    $data=@(Get-Frames)
    [Afterimage.InspectFilm]::Clear()
    [Threading.Thread]::CurrentThread.CurrentCulture='zh-CN'
    $fresh=@(Get-Frames)
    if(Compare-Object $data $fresh -SyncWindow 0){throw 'Unexpected difference after culture change and cache reset'}
    $csv=Join-Path $PSScriptRoot '../work/frames.csv'
    $null=New-Item (Split-Path -Parent $csv) -ItemType Directory -Force
    $data|Set-Content -LiteralPath $csv -Encoding utf8
    $frames=Import-Csv -LiteralPath $csv
    foreach($team in 'mtf','chaos','mtf_gold','chaos_gold'){
        $rows=@($frames|Where-Object team -eq $team)
        if($rows.Count -ne 144 -or (($rows.index -join ',') -ne ((0..143) -join ','))){throw "Missing frame $team"}
        $max=($rows | Measure-Object packedUtf8 -Maximum).Maximum
        $maxtext=($rows | Measure-Object expandedUtf8 -Maximum).Maximum
        "PASS $team $($rows.Count) frames, peak UTF-8 bytes (template / expanded): $max / $maxtext"
    }
}finally{[Threading.Thread]::CurrentThread.CurrentCulture=$old}
