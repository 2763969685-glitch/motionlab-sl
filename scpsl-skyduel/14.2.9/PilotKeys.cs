using System;
using Hints;
using LabApi.Features.Wrappers;
using UserSettings.ServerSpecific;
using Log=LabApi.Features.Console.Logger;

namespace SkyDuel;

internal sealed class PilotKeys
{
    // Order matches RegisterKeys. Only the client knows its assigned key codes.
    private static readonly string[] Suggestions={"建议 J","建议 K","建议左键","建议 V","建议退格","建议 L"};
    private readonly HintParameter[]? labels;

    internal PilotKeys(int firstId)
    {
        if(firstId<0) return;
        labels=new HintParameter[Suggestions.Length];
        for(int i=0;i<labels.Length;i++) labels[i]=new SSKeybindHintParameter(firstId+i);
    }

    internal void Hangar(Player p,string text,float duration)=>SendLabels(p,text,duration,Suggestions);
    internal void Flight(Player p,string text,float duration)=>SendLabels(p,text,duration,FlightHud.DefaultKeys);
    private bool labelSendFailed;
    private void SendLabels(Player p,string text,float duration,string[] fallback)
    {
        if(p.IsDestroyed || p.IsDummy || !p.IsReady) return;
        if(!labelSendFailed && labels!=null)
        {
            try
            {
                // Keep {0} ... {5} in the wire text for SL's client formatter.
                p.SendHint(text,labels,null,duration);
                return;
            }
            catch(Exception ex) { labelSendFailed=true; Log.Warn("[SkyDuel] 按键提示发送失败，改用建议键。"+ex.Message); }
        }
        p.SendHint(string.Format(text,fallback),duration);
    }

    internal void Sync(Player p)
    {
        if(labels==null || p.IsDestroyed || p.IsDummy || !p.IsReady) return;
        try { ServerSpecificSettingsSync.SendToPlayer(p.ReferenceHub); }
        catch(Exception ex) { Log.Warn("[SkyDuel] 补发服务器按键失败。"+ex.Message); }
    }
}
