using System;
using System.Globalization;
using System.Text;
namespace SkyDuel;

// A single TMP hint with independent baselines. Keep the middle free for the rig.
internal sealed class HudLayout {
    readonly StringBuilder s=new StringBuilder(1280);
    internal HudLayout(){
        s.Append("<line-height=0><size=18><margin=2%>");
    }
    internal void Left()=>s.Append("<align=left>");
    internal void Right()=>s.Append("<align=right>");
    internal void End()=>s.Append("</align>");
    internal void Row(int y,string value){
        if(string.IsNullOrEmpty(value))return;
        s.Append("<voffset=").Append(y.ToString(CultureInfo.InvariantCulture)).Append(">")
            .Append(value).Append("</voffset>\n");
    }
    internal static string Tint(string c,string value)=>"<#"+c+">"+value+"</color>";
    internal static string Keycap(string text,string tone,bool active=false){
        return Tint(tone,text);
    }
    public override string ToString()=>s.ToString()+"</margin></size></line-height>";
}
