using System;
using System.Linq;
using System.Collections.Generic;
using MEC;
using UnityEngine;
using SkyDuel;
using RainControl;
using LabApi.Events.Arguments.PlayerEvents;
using PlayerRoles.FirstPersonControl;
using Human=LabApi.Features.Wrappers.Player;
using Log=LabApi.Features.Console.Logger;

public sealed partial class FleetPreview {
    Kit scenery;
    AirRun air;
    bool night;
    float weatherReady;
    CoroutineHandle driver;
    int generation;
    readonly List<Kit> deckAnchors=new List<Kit>();
    bool Audience(Human p)=>enabled && ready && placed.Contains(p) && !p.IsNpc && (exhibit || (phase!=State.Preparing && air?.Flying(p)==true));
    private void ResetSky(){
        generation++;
        Timing.KillCoroutines(driver);
        air?.Dispose();air=null;
        AirRun.Drain(int.MaxValue);
        ClearQueue();
        if(night)try{RainPlugin.Sky(false,null);}catch(Exception e){Log.Warn("[Fleet] Rain release "+e.Message);}
        night=false;weatherReady=0;
        scenery?.Dispose();scenery=null;
        foreach(var k in deckAnchors)k.Dispose();deckAnchors.Clear();
#if SL15
        ReleaseTransit();
#endif
    }
    private void SetWeather(bool wet,Vector3? sample=null){
        if(wet==night && scenery!=null)return;
        var next=exhibit?AirSpace.Create(origin,wet,false):null;
        try {
            RainPlugin.Sky(wet,Audience,sample,!exhibit);
            air?.Weather(wet);
        }catch{
            next?.Dispose();
            RainPlugin.Sky(night,Audience,null,!exhibit);
            throw;
        }
        scenery?.Dispose();scenery=next;
        night=wet;
        Log.Info($"[Fleet] {(night?"Night":"Day")} scenery={(next==null?0:next.Count-1)} wet={RainPlugin.SkyActive} groups={RainPlugin.SkyGroups}");
    }
    void BootSky(){
        try{
            int banks=Math.Max(1,((int)LabApi.Features.Wrappers.Server.MaxPlayers+15)/16);
            for(int i=0;i<(exhibit?8:banks);i++){
                var eye=exhibit?origin+Location(i)+new Vector3(0,5.77f,-10.9f):origin+CameraBank(i);
                Kit k=new Kit(eye);deckAnchors.Add(k);k.EnsureSeatOrigin(eye);
            }
            SetWeather(false);
            int serial=generation;
            if(Environment.GetCommandLineArgs().Contains("-fleetcheck")){
                // Isolated check, before admission. Exercise both actual sky rigs,
                // the rain plugin, and a moving lite rig without a human client.
                using(var room=AirSpace.Create(origin+Vector3.up*235,false,true))
                using(var dark=AirSpace.Create(origin+Vector3.up*235,true,true)){
                    for(int i=0;i<8;i++)using(var plane=AirSpace.Plane(origin+Vector3.up*235,i)){
                        plane.Set(origin+new Vector3(1,235,4),Quaternion.Euler(12,34,5));
                    }
                    Log.Info("[Fleet] Flight sky and eight Lite rigs synced");
                }
                SetWeather(true,origin+new Vector3(0,8,0));
                Timing.CallDelayed(1.6f,()=>{
                    if(serial!=generation||!enabled)return;
                    try{
                        int groups=RainPlugin.SkyGroups;
                        if(!RainPlugin.SkyActive || groups!=6)throw new InvalidOperationException("Rain groups "+groups);
                        SetWeather(false);
                        if(RainPlugin.SkyActive || RainPlugin.SkyGroups!=0)throw new InvalidOperationException("Rain cleanup");
                        Log.Info("[Fleet] WEATHER PASS day -> night -> day groups="+groups+" -> 0");
                        OpenGallery();
                    }catch(Exception e){Log.Error("[Fleet] Weather check "+e);}
                });
            }else OpenGallery();
        }catch(Exception e){Log.Error("[Fleet] Sky boot "+e);}
    }
    void OpenGallery(){
        ready=true;
        driver=Timing.RunCoroutine(UpdateFlight(generation),Segment.Update);
        Log.Info("[Fleet] PASS");
#if FLEET_QA
        Simulate();
#endif
        foreach(var p in Human.List.ToArray())TryStart(p,0);
    }
    IEnumerator<float> UpdateFlight(int serial){
        while(enabled && serial==generation){
            yield return Timing.WaitForOneFrame;
            if(serial!=generation)continue;
            if(!exhibit){
                try{GameStep(Time.realtimeSinceStartup);}
                catch(Exception ex){Log.Error("[Fleet] Game step "+ex);AbortMatch();}
                continue;
            }
            if(air==null)continue;
            try {
                if(air.Update())continue;
            }catch(Exception ex){Log.Error("[Fleet] Simulation "+ex);}
            var old=air;air=null;old?.Dispose();
        }
    }
    void Movement(PlayerMovementStateChangedEventArgs ev){
        if(!exhibit){NativeMovement(ev);return;}
        if(air!=null && night && ev.NewState==PlayerMovementState.Sneaking && air.Flying(ev.Player))
            air.Command(ev.Player,"scan",out _);
    }
    bool SkyCommand(Human p,string arg,int type,out string info){
        if(arg=="day"||arg=="night"||arg=="晴昼"||arg=="雨夜"){
            bool wet=arg=="night"||arg=="雨夜";
            if(wet!=night){
                if(air!=null&&air.Count>0){info="试飞期间固定天气，结束后可切换。";return false;}
                if(Time.realtimeSinceStartup<weatherReady){info="请稍候再切换天气。";return false;}
                SetWeather(wet);weatherReady=Time.realtimeSinceStartup+2.5f;
                foreach(var who in placed.ToArray())if(Present(who))who.SendHint(night?"雨夜　幽灵或银翼可侦察":"晴昼　降雨已关闭",3);
            }
            info=wet?"雨夜　.fleet G02 或 .fleet S02 选侦察机，.fleet fly 试飞":"晴昼　.fleet fly 试飞";
            return true;
        }
        if(arg=="status"){
            info=(night?"雨夜":"晴昼")+"　RainControl "+RainPlugin.SkyGroups+" 组　"+(air?.Status??"观景台");
            return true;
        }
        if(arg=="help"){
            info=".fleet 1–8 选机，day / night 切换天气，fly [偶数席位] 加入，视角转向，W 加速、S 减速、A / D 横移，准星对准黄框，变绿点左键释放脉冲，备用命令 .fleet pulse。雨夜避开移动龙卷风。雨夜幽灵和银翼按潜行键或 .fleet scan 共享方位，next 切换，boost 加速，turn 急转，leave 返回。";
            return true;
        }
        if(arg.StartsWith("fly")){
            int count=air?.Game.Size??6;
            if(arg!="fly" && (!arg.StartsWith("fly ")||!int.TryParse(arg.Substring(4),out count)||count<2||count>TrainingLimit||count%2!=0)){
                info=".fleet fly 可选 2 至 "+TrainingLimit+" 的偶数总席位。";return false;
            }
            if(air!=null && air.Game.Size!=count){info="当前局 "+air.Status+"，用 .fleet fly 加入。";return false;}
            air??=new AirRun(count,night);
            return air.Join(p,type,out info);
        }
        if(air==null){info="请先 .fleet fly 进入试飞。";return false;}
        return air.Command(p,arg,out info);
    }
}
