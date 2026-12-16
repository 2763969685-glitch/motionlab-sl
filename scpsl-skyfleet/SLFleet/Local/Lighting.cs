using System;
using CustomPlayerEffects;
using CustomRendering;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;

public sealed partial class FleetPreview {
    // These are the existing eight MER lights. Set absolute values so round
    // restarts or re-validation never compound the gain on a surviving stage.
    static void LightTransit(AdminToys.LightSourceToy[] lamps){
        foreach(var lamp in lamps){
            var (power,range)=lamp.gameObject.name switch {
                "07 Practical lights / Cool key" => (62f,17f),
                "07 Practical lights / Right rim" => (37f,14f),
                "07 Practical lights / Left rim" => (47f,15f),
                "07 Practical lights / Inductor" => (8f,6f),
                "07 Practical lights / Crown" => (24f,10f),
                "07 Practical lights / Bridge" => (49f,16f),
                "07 Practical lights / Gate" => (62f,17f),
                "07 Practical lights / Cargo" => (2.4f,3.6f),
                _ => (lamp.NetworkLightIntensity,lamp.NetworkLightRange)
            };
            lamp.NetworkLightIntensity=power;
            lamp.NetworkLightRange=range;
            if(lamp.name.EndsWith("/ Gate")||lamp.name.EndsWith("/ Crown")||lamp.name.EndsWith("/ Cool key"))
                lamp.NetworkLightColor=new Color32(216,252,255,255);
        }
    }

    // Only change effects on this life. Never take over an existing effect or
    // undo a change from another plugin. A zero duration lasts through the lobby.
    static void ApplyEffect<T>(PilotCard c,ref byte owned,byte target) where T:StatusEffectBase {
        var p=c.Player;
        if(p.IsDestroyed||p.LifeId!=c.Life||!p.TryGetEffect(out T fx)||fx==null)return;
        if(fx.Intensity!=owned){owned=0;return;}
        if(owned==target)return;
        if(target==0)p.DisableEffect<T>();else p.EnableEffect<T>(target,0,false);
        owned=fx.Intensity;
    }
    void LightView(PilotCard c,bool flying,bool release=false){
        c.InAir=flying;
        // NightVision adds intensity / 100 to the role's ambient illumination.
        // Storm visibility is still decided by WingGame, never by this slider.
        int baseLight=flying?(night?32:92):74;
        byte ambient=release?(byte)0:(byte)(baseLight*(c.Brightness==1?65:c.Brightness==3?150:100)/100);
        try{ApplyEffect<NightVision>(c,ref c.OwnLight,ambient);}
        catch(Exception ex){Log.Warn("[Fleet] Ambient "+ex.Message);}
        // The simulated sky is 61 m out. Remove the facility distance fog only
        // in the cockpit. FogControl encodes an explicit fog type as index + 1.
        byte fog=flying?(byte)((byte)FogType.None+1):(byte)0;
        try{ApplyEffect<FogControl>(c,ref c.OwnFog,fog);}
        catch(Exception ex){Log.Warn("[Fleet] Fog "+ex.Message);}
    }
    bool Brightness(PilotCard c,string input,out string info){
        int value=c.Brightness%3+1;
        if(input!="light"&&(!int.TryParse(input.Substring(6),out value)||value<1||value>3)){
            info=".fleet light 1 / 2 / 3　柔和 / 标准 / 明亮";return false;
        }
        c.Brightness=value;
        LightView(c,c.InAir);
        info="个人亮度　"+(value==1?"柔和":value==2?"标准":"明亮")+"　"+value+" / 3";
        return true;
    }
}
