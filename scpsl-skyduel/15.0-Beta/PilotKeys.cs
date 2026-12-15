using System;
using System.Reflection;
using LabApi.Features.Wrappers;
using Log=LabApi.Features.Console.Logger;

namespace SkyDuel;

internal sealed class PilotKeys
{
    // Keep the native hint and sync APIs optional, independently of each other.
    private static readonly string[] Suggestions={"建议 J","建议 K","建议左键","建议 V","建议退格","建议 L"};
    private readonly PropertyInfo? hub;
    private readonly MethodInfo? send;
    private readonly MethodInfo? hint;
    private readonly Array? labels;

    internal PilotKeys(int firstId)
    {
        if(firstId<0) return;
        Assembly game=Game15.Remote.Assembly;
        try
        {
            hub=typeof(Player).GetProperty("ReferenceHub")??throw new MissingMemberException("Player.ReferenceHub");
            var sync=game.GetType("UserSettings.ServerSpecific.ServerSpecificSettingsSync",true)!;
            send=sync.GetMethod("SendToPlayer",BindingFlags.Public|BindingFlags.Static,null,new[]{hub.PropertyType},null)
                ??throw new MissingMethodException(sync.FullName,"SendToPlayer(ReferenceHub)");
        }
        catch(Exception ex) { Log.Warn("[SkyDuel] 无法补发服务器按键。"+ex.GetBaseException().Message); }

        try
        {
            Type parameter=game.GetType("Hints.HintParameter",true)!;
            Type effects=game.GetType("Hints.HintEffect",true)!.MakeArrayType();
            Type key=game.GetType("Hints.SSKeybindHintParameter",true)!;
            var make=key.GetConstructor(new[]{typeof(int)})??throw new MissingMethodException(key.FullName,".ctor(int)");
            var items=Array.CreateInstance(parameter,Suggestions.Length);
            for(int i=0;i<items.Length;i++) items.SetValue(make.Invoke(new object[]{firstId+i}),i);
            hint=typeof(Player).GetMethod("SendHint",new[]{typeof(string),parameter.MakeArrayType(),effects,typeof(float)})
                ??throw new MissingMethodException("Player.SendHint(string, HintParameter[], HintEffect[], float)");
            labels=items;
        }
        catch(Exception ex) { Log.Warn("[SkyDuel] 无法显示实际按键，改用建议键。"+ex.GetBaseException().Message); }
    }

    internal void Hangar(Player p,string text,float duration)=>SendLabels(p,text,duration,Suggestions);
    internal void Flight(Player p,string text,float duration)=>SendLabels(p,text,duration,FlightHud.DefaultKeys);
    private bool labelSendFailed;
    private void SendLabels(Player p,string text,float duration,string[] fallback)
    {
        if(p.IsDestroyed || p.IsDummy || !p.IsReady) return;
        if(!labelSendFailed && hint!=null && labels!=null)
        {
            try
            {
                // The client replaces {0} ... {5} using its own key assignments.
                hint.Invoke(p,new object?[]{text,labels,null,duration});
                return;
            }
            catch(Exception ex) { labelSendFailed=true; Log.Warn("[SkyDuel] 按键提示发送失败，改用建议键。"+ex.GetBaseException().Message); }
        }
        p.Hud(string.Format(text,fallback),duration);
    }

    internal void Sync(Player p)
    {
        if(send==null || hub==null || p.IsDestroyed || p.IsDummy || !p.IsReady) return;
        try
        {
            var target=hub.GetValue(p);
            if(target!=null) send.Invoke(null,new[]{target});
        }
        catch(Exception ex) { Log.Warn("[SkyDuel] 补发服务器按键失败。"+ex.GetBaseException().Message); }
    }
}
