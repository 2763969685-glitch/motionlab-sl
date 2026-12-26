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
        public static string[] All(bool chaos)
        {
            var lines=new string[Film.Count];
            int last=-1, total=0;
            for(int i=0;i<lines.Length;i++)
            {
                var frame=Film.Get(chaos,i);
                string raw=frame.Body;
                var pieces=Array.ConvertAll<HintParameter,object>(frame.Parameters,x=>x.Text);
                if(!Object.ReferenceEquals(frame,Film.Get(chaos,i)))throw new Exception("Cache missed "+i);
                int sample=Film.Sample(i);
                bool send=sample!=last;
                if(sample>i||sample<last||i-sample>7)throw new Exception("Bad sample at "+i);
                if(send){if(sample!=i||i-last>7)throw new Exception("Bad refresh "+i);total++;last=i;}
                string formatted=String.Format(CultureInfo.InvariantCulture,raw,pieces);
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
                lines[i]=String.Join(",",chaos?"chaos":"mtf",i,Encoding.UTF8.GetByteCount(raw),Encoding.UTF8.GetByteCount(formatted),paramBytes,send?1:0);
            }
            if(last!=Film.Count-1 || total>95)throw new Exception("Missing clear or excessive sends");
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
    $data=@("team,index,packedUtf8,expandedUtf8,paramUtf8,send";[Afterimage.InspectFilm]::All($false);[Afterimage.InspectFilm]::All($true))
    [Afterimage.InspectFilm]::Clear()
    [Threading.Thread]::CurrentThread.CurrentCulture='zh-CN'
    $fresh=@("team,index,packedUtf8,expandedUtf8,paramUtf8,send";[Afterimage.InspectFilm]::All($false);[Afterimage.InspectFilm]::All($true))
    if(Compare-Object $data $fresh -SyncWindow 0){throw 'Unexpected difference after culture change and cache reset'}
    $csv=Join-Path $PSScriptRoot '../work/frames.csv'
    $null=New-Item (Split-Path -Parent $csv) -ItemType Directory -Force
    $data|Set-Content -LiteralPath $csv -Encoding utf8
    $frames=Import-Csv -LiteralPath $csv
    foreach($team in 'mtf','chaos'){
        $rows=@($frames|Where-Object team -eq $team)
        if($rows.Count -ne 144 -or (($rows.index -join ',') -ne ((0..143) -join ','))){throw "Missing frame $team"}
        $max=($rows | Measure-Object packedUtf8 -Maximum).Maximum
        $maxtext=($rows | Measure-Object expandedUtf8 -Maximum).Maximum
        "PASS $team $($rows.Count) frames, peak UTF-8 bytes (template / expanded): $max / $maxtext"
    }
}finally{[Threading.Thread]::CurrentThread.CurrentCulture=$old}
