using System;
using System.Globalization;
using System.Text;
namespace SkyDuel;

// A single TMP hint with independent baselines. Keep the middle free for the rig.
internal sealed class HudLayout {
    readonly StringBuilder s=new StringBuilder(1280);
    string rowColor;
    internal HudLayout(){
        s.Append("<line-height=0><size=18><margin=2%>");
    }
    // Consecutive rows in a column may share the colour, never the offset.
    // Close the colour before leaving its enclosing alignment.
    void Color(string tone){
        if(rowColor==tone)return;
        if(rowColor!=null)s.Append("</color>");
        if(tone!=null)s.Append("<#").Append(tone).Append('>');
        rowColor=tone;
    }
    internal void Left(){Color(null);s.Append("<align=left>");}
    internal void Right(){Color(null);s.Append("<align=right>");}
    internal void End(){Color(null);s.Append("</align>");}
    internal void Row(int y,string value)=>Row(y,value,null);
    internal void Row(int y,string value,string tone){
        if(string.IsNullOrEmpty(value))return;
        Color(tone);
        s.Append("<voffset=").Append(y.ToString(CultureInfo.InvariantCulture)).Append(">")
            .Append(value).Append("</voffset>\n");
    }
    internal static string Tint(string c,string value)=>"<#"+c+">"+value+"</color>";
    internal static string Keycap(string text,string tone,bool active=false){
        return Tint(tone,text);
    }
    public override string ToString()=>s.ToString()+(rowColor==null?"":"</color>")+"</margin></size></line-height>";
}
