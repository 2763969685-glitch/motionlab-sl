using System;
using System.Linq;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using PlayerRoles.FirstPersonControl;
using UserSettings.ServerSpecific;
using UnityEngine;
using Hints;
using Log=LabApi.Features.Console.Logger;
using SSS=UserSettings.ServerSpecific.ServerSpecificSettingsSync;

public sealed partial class FleetPreview {
    static readonly string[] keypad={"J","K","V","R","L","M","退格","左键"};
    static readonly string[] codes={"S01","S02","S03","S04","G01","G02","G03","G04"};
    static readonly string[] roles={"战斗","机动侦察","防护","支援"};
    static readonly string[] actions={"back","next","team","action","weather","board","leave"};
    static readonly string[] buttonActions={"s01","s02","s03","s04","g01","g02","g03","g04","ready","weather","size","board","skill","boost","turn","next","leave","light"};
    ServerSpecificSettingBase[] bindings=Array.Empty<ServerSpecificSettingBase>();
    HintParameter[] hotkeys;
    readonly HintWire literalHints=new();
    HintWire keyHints;
    int baseId;
    void InstallControls(){
        try{
            var old=SSS.DefinedSettings??Array.Empty<ServerSpecificSettingBase>();
            baseId=23840;
            while(old.Any(x=>x.SettingId>=baseId && x.SettingId<baseId+64))baseId+=64;
            var list=new List<ServerSpecificSettingBase>();
            void Heading(int n,string text)=>list.Add(new SSGroupHeader(baseId+40+n,text,false,null));
            Heading(0,"07  /  专机选择    ·    左键点选图标    ·    A / D 切换    ·    R 准备");
            for(int i=0;i<8;i++){
                if(i==4)Heading(1,"GOC   /   自由之鸟");
                string side=i<4?"基金会":"GOC";
                list.Add(new SSButton(baseId+10+i,side+"　"+labels[i]+"　/　"+roles[i%4],"选择",null,
                    SkyDuel.PilotRoster.Names[i]+"　"+SkyDuel.PilotRoster.Skills[i%4]+"\n适用　"+SkyDuel.AircraftInfo.Use(i,false)));
            }
            Heading(2,"组队与比赛");
            var buttons=new[]{"准备 / 取消准备","晴昼 / 雨夜投票  ·  对战精简仪表","恢复自动人数","查看计分板","机型技能","翻滚","急转","切换关注","退出本局","个人亮度　柔和 / 标准 / 明亮"};
            for(int i=0;i<buttons.Length;i++)
                list.Add(new SSButton(baseId+18+i,buttons[i],i==8?"长按离开":i==9?"切换":"执行",i==8?.65f:(float?)null,null));
            list.Add(new SSButton(baseId+33,"天气投票   /   晴昼","晴昼",null,"过半数投雨夜才会下雨"));
            list.Add(new SSButton(baseId+34,"天气投票   /   雨夜","雨夜",null,"雨幕、旋转龙卷风与侦察共享"));
            Heading(3,"快捷键    ·    左侧为大厅，右侧为比赛");
            keyHints=null;
            var keys=new[]{KeyCode.J,KeyCode.K,KeyCode.V,KeyCode.R,KeyCode.L,KeyCode.M,KeyCode.Backspace,KeyCode.Mouse0};
            var names=new[]{"上一架 / 翻滚","下一架 / 急转","换阵营 / 切换关注","准备 / 机型技能","天气投票 / 精简仪表","队伍名单 / 计分板","取消准备 / 离开对局","点选图标 / 手动脉冲"};
            hotkeys=new HintParameter[keys.Length];
            for(int i=0;i<keys.Length;i++){
                list.Add(new SSKeybindSetting(baseId+i,"07  ·  "+names[i],keys[i],true,false,i==7?"大厅对准图标选择。对局中充满后按一次，按住不会连发。":"可在这里修改按键"));
                hotkeys[i]=new SSKeybindHintParameter(baseId+i);
            }
            list.Add(new SSButton(baseId+32,"飞行  /  手动脉冲","释放",null,"充满后点一次释放一次"));
            Heading(4,"飞行辅助    ·    默认跟随移动键，可按方向单独绑定");
            var driveKeys=new[]{KeyCode.W,KeyCode.A,KeyCode.S,KeyCode.D};
            var driveNames=new[]{"加速","左移","减速","右移"};
            for(int i=0;i<driveKeys.Length;i++)
                list.Add(new SSKeybindSetting(baseId+28+i,"飞行  /  "+driveNames[i],driveKeys[i],true,false,
                    "按住生效。首次使用后本局该方向由专属按键接管。"));
            bindings=list.ToArray();
            SSS.DefinedSettings=old.Concat(bindings).ToArray();
            SSS.ServerOnSettingValueReceived+=Button;
            SSS.SendToAll();
            Log.Info($"[Fleet] Registered {keys.Length+driveKeys.Length} bindings and {buttonActions.Length+3} buttons");
        }catch(Exception err){Log.Error("[Fleet] Settings "+err);}
    }
    void RemoveControls(){
        if(bindings.Length==0)return;
        SSS.ServerOnSettingValueReceived-=Button;
        var old=SSS.DefinedSettings??Array.Empty<ServerSpecificSettingBase>();
        SSS.DefinedSettings=old.Where(x=>!bindings.Any(y=>ReferenceEquals(x,y))).ToArray();
        bindings=Array.Empty<ServerSpecificSettingBase>();hotkeys=null;keyHints=null;
        SSS.SendToAll();
    }
    void Button(ReferenceHub hub,ServerSpecificSettingBase value){
        if(!enabled||!ready||hub==null||value==null)return;
        int id=value.SettingId-baseId;
        var p=Player.Get(hub);
        if(p==null||!crew.TryGetValue(p,out var data))return;
        if(id==7 && value is SSKeybindSetting pulse){
            if(pulse.SyncIsPressed){
                data.UsedKeys|=1<<7;
                air?.SetKeys(p,data.UsedKeys);
            }
            PulseButton(data,pulse.SyncIsPressed);
            return;
        }
        if((id==33||id==34)&&value is SSButton){
            Press(data,id==33?"day":"night",false);
            return;
        }
        if(id==32 && value is SSButton){
            if(phase==State.Playing&&air?.Flying(p)==true)air.Command(p,"pulse",out _);
            return;
        }
        // A release must bypass action throttling, even on the same frame as a skill.
        if(id>=28&&id<32&&value is SSKeybindSetting movement){
            air?.SetMotion(p,id-28,movement.SyncIsPressed);
            return;
        }
        if(value is SSKeybindSetting k && id>=0&&id<actions.Length && k.SyncIsPressed){
            // SL sends the pressed state, never the client's chosen key code.
            // Only ask the client to render a key name after it has been used.
            data.UsedKeys|=1<<id;
            air?.SetKeys(p,data.UsedKeys);
            Press(data,air?.Flying(p)==true && id<3?(id==0?"boost":id==1?"turn":"next"):actions[id],false);
        }
        else if(value is SSButton && id>=10 && id<10+buttonActions.Length)
            Press(data,buttonActions[id-10],false);
    }
    // A press is consumed immediately, including an early press. Never latch
    // a request for a future charge or auto-repeat it while the key stays down.
    void PulseButton(PilotCard data,bool pressed){
        bool edge=pressed&&!data.PulseDown;
        data.PulseDown=pressed;
        if(!edge)return;
        if(air?.Flying(data.Player)==true){
            if(phase==State.Playing)air.PulsePressed(data.Player);
        }else PickBadge(data);
    }
    void Press(PilotCard card,string verb,bool movement){
        float t=Time.realtimeSinceStartup;
        if(t<card.AllowInput)return;
        if(verb=="action" || verb=="ready"){
            if(t<card.AllowReady)return;
            card.AllowReady=t+.48f;
        }
        card.AllowInput=t+(movement?.26f:.09f);
        try{
            bool ok=Menu(card.Player,verb,out string text);
            if(verb=="light"&&air?.Flying(card.Player)==true)card.Player.SendBroadcast(text,2);
            else if(!ok||air?.Flying(card.Player)!=true)Notify(card,text,ok?1.65f:2.3f);
        }catch(Exception e){Log.Warn("[Fleet] Input "+e.Message);}
    }
    void Jump(PlayerJumpedEventArgs e){
        if(!exhibit && crew.TryGetValue(e.Player,out var c) && air?.Flying(e.Player)!=true)Press(c,"ready",true);
    }
    void NativeMovement(PlayerMovementStateChangedEventArgs e){
        if(!crew.TryGetValue(e.Player,out var c))return;
        if(e.NewState!=PlayerMovementState.Sneaking)return;
        if(air?.Flying(e.Player)==true)Press(c,"skill",true);
        else PickBadge(c);
    }
    internal void Show(Player p,string template,float seconds){
        if(p.IsDestroyed || !p.IsReady||p.IsDummy)return;
        if(!crew.TryGetValue(p,out var card))return;
        float now=Time.realtimeSinceStartup;
        // Keep a static roster alive without retransmitting its text every draw.
        // Any visible change bypasses the heartbeat.
        if(template==card.LastHint&&now<card.HintRefresh)return;
        seconds=Math.Max(1.55f,seconds);
        try{
            bool keyed=template.Contains("{");
            string text=keyed && hotkeys==null?string.Format(template,keypad):template;
            bool bind=keyed && hotkeys!=null;
            var wire=bind?(keyHints??=new HintWire(hotkeys)):literalHints;
            if(wire.Pack(text,out var format,out var args))p.SendHint(format,args,null,seconds);
            else if(bind)p.SendHint(text,hotkeys,null,seconds);
            else p.SendHint(text,seconds);
            card.LastHint=template;
            card.HintRefresh=now+.89f+.03f*(card.Pad%4);
        }catch(Exception e){Log.Warn("[Fleet] UI "+e.Message);}
    }
}
