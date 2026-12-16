using System;
#if SL15
using ItemType=InventorySystem.Items.ItemType;
#endif
using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using SkyDuel;
using MEC;
using PlayerRoles;
using NetworkManagerUtils.Dummies;
using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using Log=LabApi.Features.Console.Logger;
public sealed partial class FleetPreview {
    static void Assert(bool pass,string text){if(!pass)throw new Exception("probe "+text);}
    void Simulate()=>Timing.RunCoroutine(TestRound());
    void Input(Player p,string s){bool ok=Menu(p,s,out var text);Assert(ok,s+" "+text);}
    void AddTest(Player p){
        if(!placed.Contains(p)){placed.Add(p);Enrol(p);}
    }
    int WithoutDisplays()=>AdminToy.List.Count-crew.Values.Sum(c=>c.Portrait?.Count??0);
    void LightingCheck(Player p,int ambient,int fog){
        Assert(p.TryGetEffect(out NightVision a)&&a.Intensity==ambient,"ambient "+a?.Intensity+" expected "+ambient);
        Assert(p.TryGetEffect(out FogControl f)&&f.Intensity==fog,"fog "+f?.Intensity+" expected "+fog);
        Log.Info($"[TEST] illumination ambient={ambient}, fog={fog}");
    }
    static void CheckMarkup(string text){
        var tags=new Stack<string>();
        foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text,@"<(/?)([^ =>]+)[^>]*>")){
            string name=m.Groups[2].Value;
            if(name.StartsWith("#"))name="color";
            if(m.Groups[1].Value=="")tags.Push(name);
            else Assert(tags.Count>0&&tags.Pop()==name,"balance "+name);
        }
        Assert(tags.Count==0,"unclosed tags");
        var baselines=new System.Collections.Generic.Dictionary<string,HashSet<int>>();
        string align="center";
        foreach(string line in text.Split('\n')){
            if(line.Contains("</align>"))align="center";
            if(line.Contains("<align=left>"))align="left";
            if(line.Contains("<align=right>"))align="right";
            var y=System.Text.RegularExpressions.Regex.Match(line,@"<voffset=(-?\d+)>");
            if(!y.Success)continue;
            if(!baselines.ContainsKey(align))baselines[align]=new HashSet<int>();
            int baseline=int.Parse(y.Groups[1].Value);
            Assert(baseline>=48&&baseline<=719&&!text.Contains("<mark="),"safe HUD bounds "+baseline);
            Assert(baselines[align].Add(baseline),"overlap "+align);
        }
    }
    static void VerifyReticle(Player viewer){
        const System.Reflection.BindingFlags fields=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var eye=new Vector3(0,AirSpace.SeatHeight,0);
        var link=new RainControl.SeatStream(viewer.ConnectionToClient);
        using var hull=AirSpace.Plane(eye,0,link);
        using var fx=new FlightFx(eye,link,0,hull);
        Kit Rig(string id)=>(Kit)typeof(FlightFx).GetField(id,fields).GetValue(fx);
        bool Shown(Kit k)=>(bool)typeof(Kit).GetField("visible",fields).GetValue(k);
        Transform Root(Kit k)=>((PrimitiveObjectToy)typeof(Kit).GetField("root",fields).GetValue(k)).Transform;
        var frame=Rig("target");var arrow=Rig("pointer");
        var ink=(List<string>)typeof(Kit).GetField("paint",fields).GetValue(frame);
        var g=new WingGame(2);var p=g.Jets[0];var q=Quaternion.Euler(-18,110,0);
        void Pose(Vector3 v,bool seen=true){
            fx.Draw(g,0,eye,FlightFx.Hull(eye,q),q,eye+v,seen,false,q);
        }
        var f=q*Vector3.forward;
        foreach(double pull in new[]{0d,.5,1})foreach(double distance in new[]{14d,200,520}){
            var point=AirSpace.Project(new V(f.x,f.y,f.z)*distance,pull);
            Pose(point);
            Assert(Shown(frame)&&!Shown(arrow)&&ink[0]=="FFAE32","amber frame");
            var centre=Root(frame).position-eye;
            Assert(Vector3.Dot(centre.normalized,f)>.999999f&&centre.magnitude<point.magnitude,"camera ray and depth");
            Assert(Root(frame).localScale.x*.084f/centre.magnitude>.005f,"far frame thickness");
        }
        p.Tracking=true;p.Progress=.65;Pose(f*19);
        Assert(ink.Take(8).All(c=>c=="4CE4FF")&&ink.Skip(16).Count(c=>c=="4CE4FF")==3,"charging colour and segments");
        var hud=FlightHud.Text(g,0,0,"前方",false,true,0,"");
        Assert(hud.Contains("65%")&&hud.Contains("蓝框"),"tracking HUD");
        p.Progress=1;Pose(f*19);
        Assert(ink.Take(8).All(c=>c=="42FF84")&&ink.Skip(16).Count(c=>c=="42FF84")==5,"ready green");
        hud=FlightHud.Text(g,0,0,"前方",false,false,0,"");
        Assert(hud.Contains("已锁定")&&hud.Contains("左键 释放"),"manual callout");
        foreach(var axis in new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.back}){
            Pose(q*axis*18);
            var pos=Quaternion.Inverse(q)*(Root(arrow).position-eye);
            Assert(Shown(arrow)&&!Shown(frame)&&pos.z>1&&(axis==Vector3.back||Vector3.Dot(pos,axis)>.5f),"screen edge "+axis);
        }
        Pose(-f*19,false);Assert(!Shown(arrow)&&!Shown(frame),"concealed arrow");
        Pose(f*19);Pose(f*19,false);Assert(!Shown(arrow)&&!Shown(frame),"concealed frame");
        Assert(Root(frame).localScale==Vector3.zero,"one transform hides marker");
        Pose(f*19);
        Assert(Root(frame).localScale.x>0,"marker scale restored");
        var flame=Root(Rig("flame"));
        var at=FlightFx.Hull(eye,q);
        hull.Set(at,q*Quaternion.Euler(0,180,0));
        var nozzle=Airframe.Nozzles(0)[0];
        var expected=at+q*new Vector3(0,nozzle.y,-nozzle.z)*AirSpace.PlaneScale;
        Assert(flame.parent==Root(hull) && Vector3.Distance(flame.position,expected)<.002f &&
            Mathf.Abs(flame.lossyScale.x-1)<.001f && Vector3.Dot(flame.forward,f)>.999f,"mounted exhaust pose");
        Log.Info("[TEST] camera reticle, pull, charge, rear arrow, concealment PASS");
    }
    void CheckWire(string source,bool keyed){
        var wire=new HintWire(keyed?hotkeys:null);
        if(!wire.Pack(source,out var encoded,out var args))return;
        Mirror.NetworkWriter Write(string text,Hints.HintParameter[] values){
            var buffer=new Mirror.NetworkWriter();
            new Hints.TextHint(text,values,null,1.55f).Serialize(buffer);
            return buffer;
        }
        var original=Write(source,keyed?hotkeys:new Hints.HintParameter[]{new Hints.StringHintParameter("")});
        var packed=Write(encoded,args);
        Assert(packed.Position<original.Position,"HUD bytes");
        var hint=Hints.TextHint.FromNetwork(new Mirror.NetworkReader(packed.ToArraySegment()));
        const System.Reflection.BindingFlags fields=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public;
        var format=(string)typeof(Hints.TextHint).GetProperty("Text",fields).GetValue(hint);
        var decoded=(Hints.HintParameter[])typeof(Hints.Hint).GetProperty("Parameters",fields).GetValue(hint);
        var values=new string[decoded.Length];
        for(int i=0;i<values.Length;i++){
            if(keyed&&i<hotkeys.Length){
                Assert(decoded[i].GetType()==hotkeys[i].GetType(),"key type");
                values[i]=keypad[i];
            }else{
                var item=decoded[i];
                values[i]=(string)item.GetType().BaseType.GetProperty("Value",fields).GetValue(item);
            }
        }
        Assert(string.Format(format,values)==(keyed?string.Format(source,keypad):source),"lossless HUD");
        Log.Info($"[TEST] HUD wire keys={keyed} {original.Position} -> {packed.Position}");
    }
    void VerifyFeedback(){
        var g=new WingGame(4);
        var self=g.Jets[0];
        foreach(int n in new[]{0,1,3}){g.Jets[n].PulseQueued=true;g.Jets[n].Progress=1;}
        g.Focus[3]=0;
        g.Tick(new Aim[4]);
        Assert(g.PulseTarget[0]==1&&g.LostAmount[0]==2&&self.Points==1,"simultaneous pulse");
        g.Focus[0]=3;g.Jets[1].Progress=.72;g.Jets[1].Tracking=true;
        g.Healed[0]=g.LastBlock[0]=g.LastRoll[0]=g.Frame;
        foreach(bool compact in new[]{false,true})foreach(bool board in new[]{false,true}){
            var text=FlightHud.Text(g,0,0,"前方",board,compact,0,"已切换关注");
            CheckMarkup(text);
            CheckWire(text,false);
            if(!board)Assert(text.Contains("<mspace=25>")&&text.Contains("<mspace=9>")&&text.Contains("<voffset=509>"),"meter and alert layers");
            foreach(string token in new[]{"得分 +1","护盾 −2","护航抵消","翻滚闪避","补给 +1","已切换关注","被追踪"})Assert(text.Contains(token),"feedback "+token);
            if(compact&&!board)Assert(text.Contains("展开"),"compact exit");
        }
        var cueGame=new WingGame(2);
        cueGame.Jets[1].PulseQueued=true;
        cueGame.Jets[0].Activate(Move.Burst);
        cueGame.Tick(new Aim[2]);
        Assert(FlightHud.Events(cueGame,1).Contains("对方翻滚")&&FlightHud.Events(cueGame,0).Contains("翻滚闪避"),"roll attribution");
        cueGame.Jets[0].Cooldown=.001;
        cueGame.Tick(new Aim[2]);
        Assert(FlightHud.Events(cueGame,0).Contains("机动就绪"),"move ready");
        var guard=new WingGame(2);guard.Models[0]=2;guard.Skill(0,out _);
        guard.Jets[1].PulseQueued=true;guard.Tick(new Aim[2]);
        Assert(FlightHud.Events(guard,1).Contains("对方护航")&&FlightHud.Events(guard,0).Contains("护航抵消"),"guard attribution");
        g.Rain=true;
        var hidden=FlightHud.Text(g,0,0,"雨幕遮蔽",false,false,0,"",shared:"左后");
        CheckMarkup(hidden);
        Assert(new[]{"W 加速","S 减速","A 左移","D 右移","龙卷风"}.All(hidden.Contains),"movement and weather display");
        Assert(!hidden.Contains("被追踪")&&!hidden.Contains("目标脉冲")&&hidden.Contains("侦察共享    左后")&&!hidden.Contains("左后    "),"no distant data leak");
        self.StormTicks=240;
        Assert(FlightHud.Text(g,0,0,"雨夜",false,true,0,"").Contains("后扣 1 格"),"storm timer");
        self.LastStormLoss=g.Frame;
        Assert(FlightHud.Events(g,0).Contains("龙卷风"),"weather loss");
        g.Rain=false;
        for(int n=0;n<76;n++)g.Tick(new Aim[4]);
        Assert(FlightHud.Events(g,0)=="","feedback timeout");
        Log.Info("[TEST] simultaneous events, compact, board, warning, rain curtain PASS");
    }
    IEnumerator<float> TestRound(){
        VerifyFeedback();
        var a=Player.Get(DummyUtils.SpawnDummy("Bay QA 1"));
        var b=Player.Get(DummyUtils.SpawnDummy("Bay QA 2"));
        var late=Player.Get(DummyUtils.SpawnDummy("Bay late"));
        Round.KeepRoundOnOne=true;Round.IsLocked=true;Round.Start();
        for(int n=0;n<24&&!Round.IsRoundStarted;n++)yield return Timing.WaitForSeconds(.5f);
        foreach(var p in new[]{a,b,late})p.SetRole(RoleTypeId.ClassD,RoleChangeReason.RoundStart,RoleSpawnFlags.None);
        yield return Timing.WaitForSeconds(1.2f);
        Assert(a.IsReady && b.IsReady && late.IsReady,"dummy readiness");
        Assert(bindings.OfType<UserSettings.ServerSpecific.SSKeybindSetting>().Count()==12,"settings keys");
        VerifyReticle(a);
        AddTest(a);AddTest(b);
        yield return Timing.WaitForSeconds(.75f);
        LightingCheck(a,74,0);
        Assert(!LobbyHud(crew[a],Time.realtimeSinceStartup).Contains("{"),"unbound initial HUD");
        Assert(bindings.OfType<UserSettings.ServerSpecific.SSButton>().Count()==21,"settings buttons");
        var lights=GameObject.Find("CustomSchematic-Transit07").GetComponentsInChildren<AdminToys.LightSourceToy>();
#if SL15
        var deck=stage.Single(obj=>obj.Transform.name=="01 Deck / Stage slab").Transform;
        Assert((deck.position-origin-new Vector3(0,-.12f,2.25f)).magnitude<.002f,"deck at lobby altitude");
        Assert(lights.All(x=>(x.transform.position-origin).magnitude<24),"lobby lamp coordinates");
        Assert(Physics.RaycastAll(PadPosition(crew[a]),Vector3.down,1.6f).Any(hit=>hit.transform==deck || hit.transform.IsChildOf(deck)),"pilot pad supported");
        Log.Info("[TEST] Transit07 stage, lamp positions and ground collider PASS");
#endif
        Assert(lights.Length==8&&lights.Max(x=>x.NetworkLightIntensity)==62f&&lights.Max(x=>x.NetworkLightRange)==17f,"transit key");
        Input(a,"light 3");LightingCheck(a,111,0);
        Assert(!Menu(a,"light 0",out _),"reject brightness");
        Input(a,"light");LightingCheck(a,48,0);
        Input(a,"light 2");LightingCheck(a,74,0);
        int before=WithoutDisplays();var gravity=a.Gravity;bool god=a.IsGodModeEnabled;
        Input(a,"g04");Input(b,"s03");
        yield return Timing.WaitForSeconds(.72f);
        var first=crew[a];var pad=PadPosition(first);
        Assert(first.Portrait?.Type==7&&crew[b].Portrait?.Type==2,"two independent portraits");
        Assert(!a.TryGetEffect(out Invisible invisible)||invisible.Intensity==0,"no tinted item effect");
        a.Position=pad+a.Camera.right*.19f;
        ReadStrafe(first,pad,Time.realtimeSinceStartup);
        Assert(first.Type==0&&crew[b].Type==2,"right wrap");
        yield return Timing.WaitForSeconds(.56f);
        a.Position=pad-a.Camera.right*.19f;
        ReadStrafe(first,pad,Time.realtimeSinceStartup);
        Assert(first.Type==7&&crew[b].Type==2,"left wrap");
        for(int k=0;k<8;k++){
            Input(a,codes[k].ToLowerInvariant());
            yield return Timing.WaitForSeconds(.59f);
            for(int t=0;t<24&&first.Portrait?.Settled!=true;t++)yield return Timing.WaitForSeconds(.085f);
            var model=first.Portrait;
            int rail=GateBadges.Icons.Sum(x=>x.Length)+1+2+10+9+6+1;
            Assert(model.RailCount==rail&&model.ActiveTile==k,"full eight-mark rail "+k);
            Assert(crew[b].Portrait.ActiveTile==2,"rail private "+k);
            Assert(model!=null && model.Settled && model.Displayed==k && model.Open==1,"gate fully open "+k);
            Assert(model!=null&&model.Type==k,"model "+k);
            var ids=Mirror.NetworkServer.spawned.Values.Where(id=>id.visible==Mirror.Visibility.ForceHidden).ToArray();
            Assert(ids.Count(id=>id.observers.ContainsKey(a.ConnectionToClient.connectionId))==model.Count,"pilot scope "+k);
            Assert(ids.All(id=>id.observers.Count==1),"private presentation "+k);
            string page=LobbyHud(first,Time.realtimeSinceStartup);
            Assert(page.Contains("TRANSIT")&&page.Contains("<align=left>")&&page.Contains("<align=right>")&&!page.Contains("<mark="),"lobby alignment");
            CheckMarkup(page);
            Assert(page.Contains("适用场景")&&page.Contains(AircraftInfo.Effect(k,false))&&page.Contains(WingGame.Ability(k,false)),"skill panel");
            first.Night=true;Assert(LobbyHud(first,Time.realtimeSinceStartup).Contains(AircraftInfo.Effect(k,true)),"storm panel");first.Night=false;
            Assert(page.Contains(PilotRoster.Names[k])&&page.Contains(PilotRoster.Callsigns[k])&&page.Contains(labels[k])&&page.Contains("A / D")&&page.Contains("雨夜")&&page.Contains("左键"),"roster text");
            Assert(PilotRoster.Names[k].All(ch=>ch==' '||(ch>='A'&&ch<='Z')||(ch>='a'&&ch<='z')),"English pilot name");
            Assert(PilotRoster.Callsigns[k].All(ch=>(ch>='A'&&ch<='Z')||(ch>='a'&&ch<='z')),"English callsign");
            Log.Info($"[TEST] Pilot {k} objects={model.Count} HUD={System.Text.Encoding.UTF8.GetByteCount(page)}");
        }
        var gate=first.Portrait;
        for(int k=0;k<10;k++){
            var eye=a.Camera.position;
            var aim=(gate.TileCenter(k)-eye).normalized;
            Assert(gate.Pick(eye,aim)==k && gate.Pick(eye,-aim)==-1,"reticle hit or miss "+k);
            a.Camera.rotation=Quaternion.LookRotation(aim);
            PulseButton(first,true);
            Assert(k<8?first.Type==k:first.Night==(k==9)&&gate.RainSelected==first.Night,"click "+k);
            Assert(crew[b].Type==2&&!crew[b].Night,"isolated selection");
            PulseButton(first,false);
        }
        Input(a,"day"); Assert(!first.Night&&!gate.RainSelected,"clear weather selection");
        PlaceBehind(first,true);
        Log.Info("[TEST] ten private reticle choices + sky vote PASS");
        Input(a,"s01");yield return Timing.WaitForSeconds(.12f);
        Input(a,"s03");yield return Timing.WaitForSeconds(.14f);
        Input(a,"g02");yield return Timing.WaitForSeconds(1.9f);
        Assert(first.Portrait.Displayed==5&&crew[b].Portrait.Displayed==2,"coalesced last selection");
        Assert(first.Portrait.Settled && crew[b].Portrait.Settled,"animation finished");
        Assert(WithoutDisplays()==before,"display switch cleanup");
        Log.Info("[TEST] private gates, no tint effect, lateral edges, HUD and animation PASS");
        Input(a,"g02");Input(b,"s03");Input(a,"night");Input(b,"night");Input(a,"board");
        Assert(LobbyHud(crew[a],Time.realtimeSinceStartup).Contains("G02"),"board");
        Assert(TryGetCastSlot(a,out var code,out _,out var mark,out var at,out _)&&code=="G02"&&mark==0&&(at-origin-Vector3.forward*2.6f).magnitude<.02f,"recessed lead mark");
        Assert(Mathf.Abs((pad-origin).z+3.045f)<.01f,"camera distance");
        string Pack(Player who)=>"held="+(who.CurrentItem?.Serial.ToString()??"none")+" items="+string.Join(",",who.Items.Select(x=>x.Type+"#"+x.Serial))+" actual="+string.Join(",",who.Inventory.UserInventory.Items.Keys);
        var original=b.AddItem(ItemType.SCP500);
        var packs=new[]{a,b,late}.ToDictionary(p=>p,p=>p.Inventory.UserInventory.Items.ToArray());
        bool Restored(Player p) {
            var items=p.Inventory.UserInventory.Items;
            return p.CurrentItem==null&&items.Count==packs[p].Length&&packs[p].All(kv=>items.TryGetValue(kv.Key,out var instance)&&ReferenceEquals(kv.Value,instance));
        }
        void InventoryCheck(string phaseName){
            foreach(var p in new[]{a,b,late})
                Log.Info($"[TEST] inventory {phaseName} {p.Nickname} {Pack(p)} restored={Restored(p)}");
        }
        InventoryCheck("before");
        Assert(original!=null&&b.CurrentItem==null,"existing pack");
        AddTest(late);Input(late,"g02");Input(late,"ready");Input(a,"ready");Input(b,"ready");
        for(int n=0;n<80&&phase!=State.Countdown;n++)yield return Timing.WaitForSeconds(.1f);
        Assert(phase==State.Countdown && night && air.Count==3 && air.Game.Size==4 && air.Game.Bots.Count(z=>z)==1,"3 + AI");
        Assert(Restored(a)&&Restored(b)&&Restored(late),"no inventory modifications at countdown");
        foreach(var seat in new[]{a,b,late}){
            Assert(Mathf.Abs(seat.Position.y-AirSpace.SeatHeight)<2,"flight elevation "+seat.Position);
            Assert(seat.Position.y-76>origin.y+110,"clear of lobby and facility");
        }
        Log.Info("[TEST] clear sky at "+AirSpace.SeatHeight+" PASS");
        var slot=air.SeatOf(a);
        air.Game.Jets[slot].Progress=1;
        PulseButton(crew[a],true);PulseButton(crew[a],false);
        Assert(!air.Game.Jets[slot].PulseQueued,"countdown control");
        Assert(!Menu(a,"board",out _)&&!crew[a].Board,"countdown cannot cover HUD");
        LightingCheck(a,32,1);
        Input(late,"ready"); Assert(!crew[late].Ready && crew[a].Ready&&crew[b].Ready&&phase==State.Lobby,"keep ready");
        LightingCheck(a,74,0);
        for(int n=0;n<78&&phase!=State.Countdown;n++)yield return Timing.WaitForSeconds(.1f);
        Assert(phase==State.Countdown&&air.Game.Size==2&&air.Count==2&&air.Game.Bots.All(z=>!z),"automatic regroup");
        Log.Info("[TEST] 3 + AI -> 1v1 automatic re-lock PASS");
        Input(b,"ready");Assert(phase==State.Lobby && !night && air==null && crew[a].Ready&&!crew[b].Ready,"cancel");
        yield return Timing.WaitForSeconds(.5f);
        Assert(WithoutDisplays()==before,"cancel cleanup");
        InventoryCheck("cancel");
        Assert(Restored(a)&&Restored(b)&&Restored(late),"cancel restores inventory");
        Assert(b.Items.Count(x=>x.Type==ItemType.SCP500)==1,"no temporary duplicate");
        Log.Info("[TEST] countdown and cancellation preserve existing inventory PASS");
        Input(a,"ready");
        Depart(late,false);Input(a,"size 16");Input(b,"size 16");
        Log.Info("[TEST] 07 marks, roster, lock + cancel PASS");
        Input(a,"ready");Input(b,"ready");
        for(int n=0;n<120&&phase!=State.Playing;n++)yield return Timing.WaitForSeconds(.1f);
        Assert(phase==State.Playing&&air.Count==2&&air.Game.Size==16,"16 seats");
        Assert(crew[a].Portrait==null&&crew[b].Portrait==null,"no portraits in air");
        LightingCheck(b,32,1);
        Assert(!FlightHud.Text(air.Game,0,0,"test",false,false,0,"").Contains("{"),"unbound flight HUD");
        Assert(FlightHud.Text(air.Game,0,0,"test",false,false,0,"",keys:8).Contains("{3}"),"used key");
        AddTest(late); Input(late,"ready");
        Assert(!air.Flying(late)&&crew[late].Ready,"queue late");
        Input(late,"leave");
        Input(a,"scan");Assert(!Menu(a,"skill",out _)&&!Menu(b,"scan",out _),"skill lock");
        Input(b,"skill");Input(a,"board");Input(b,"boost");
        yield return Timing.WaitForSeconds(.35f);
        Assert(air.Game.Frame>0&&air.Game.Scan.Read(air.Game,0,true)>=0,"clock or scan");
        Log.Info("[TEST] inventory play "+Pack(b));
        Assert(air.Game.Armor[1]==2&&air.Game.Guarded(1),"guard");
        Input(a,"board");Input(a,"next");Input(b,"compact");
        Log.Info("[TEST] Rain, 16 slots, queued join, scan, shield, controls PASS");
        Depart(a,false);
        LightingCheck(a,0,0);
        yield return Timing.WaitForSeconds(.3f);
        Assert(air!=null&&air.Count==1&&air.Game.Bots[0],"handoff");
        Assert(Restored(a),"disconnect cleanup");
        var g=air.Game;
        var frame=typeof(WingGame).GetProperty("Frame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        frame.SetValue(g,90*60-3,null);
        for(int n=0;n<30&&phase!=State.Results;n++)yield return Timing.WaitForSeconds(.1f);
        Assert(phase==State.Results&&!night && crew[b].Result.Contains("护盾"),"result");
        LightingCheck(b,74,0);
        Assert(!crew[b].Ready && crew[b].Type==2,"retained model");
        deadline=Time.realtimeSinceStartup-.1f;
        yield return Timing.WaitForSeconds(.5f);
        Assert(phase==State.Lobby&&air==null&&crew[b].Slot==-1&&crew[b].Result=="","first return");
        Assert(WithoutDisplays()==before,"first cleanup");
        Log.Info("[TEST] inventory return "+Pack(b)+" restored="+Restored(b));
        Assert(Restored(b),"original survived return");
        Log.Info("[TEST] AI handoff, result, return, retained plane PASS");
        Input(b,"day");Input(b,"g03");Input(late,"g04");
        Input(b,"ready");Input(late,"ready");
        for(int n=0;n<110&&phase!=State.Playing;n++)yield return Timing.WaitForSeconds(.1f);
        Assert(phase==State.Playing && !night && air.Count==2 && air.Game.Size==2,"second match");
        Assert(air.Game.Models[0]==6&&air.Game.Models[1]==7&&crew[late].Side==1,"cross-team pilot stays");
        air.SetMotion(b,0,true);air.SetMotion(b,3,true);
        yield return Timing.WaitForSeconds(.2f);
        Assert(air.Game.Jets[0].Input==9 &&air.Game.Jets[1].Input==0,"independent seat keys");
        Assert(b.TryGetEffect(out Slowness slow)&&slow.Intensity==86,"motion sampler");
        air.SetMotion(b,0,false);air.SetMotion(b,3,false);
        yield return Timing.WaitForSeconds(.2f);
        Assert(air.Game.Jets[0].Input==0,"release keys");
        Log.Info("[TEST] 12 keys, independent seat motion and release PASS");
        var hud=FlightHud.Text(air.Game,1,1,"晴昼",false,false,0,"");
        CheckMarkup(hud);
        string bound=FlightHud.Text(air.Game,1,1,"晴昼",false,false,0,"",keys:255);
        CheckMarkup(string.Format(bound,keypad));
        CheckWire(bound,true);
        Assert(!string.Format(bound,keypad).Contains("{"),"bound actions");
        Assert(new[]{"翻滚","急转","左键","目标脉冲","空速","机动","补给","<align=right>","<align=left>"}.All(hud.Contains),"split HUD");
        Log.Info("[TEST] cross-team pilot + HUD bytes="+System.Text.Encoding.UTF8.GetByteCount(hud));
        Assert(bound.Contains("{7}")&&!hud.Contains("自动释放"),"manual pulse HUD");
        Assert(!hud.Contains("绑定")&&!hud.Contains(".fleet pulse")&&!hud.Contains("<mark="),"clean control prompts");
        Assert(Restored(b)&&Restored(late),"empty hands and untouched packs");
        var trial=air.Game.Jets[0];
        trial.Progress=1;
        int shots=trial.Shots;
        var pulse=bindings.OfType<UserSettings.ServerSpecific.SSKeybindSetting>().Single(x=>x.SettingId==baseId+7);
        Assert(pulse.SuggestedKey==KeyCode.Mouse0,"left click registration");
        void Click(bool pressed){
            pulse.DeserializeValue(new Mirror.NetworkReader(new ArraySegment<byte>(new byte[]{(byte)(pressed?1:0)})));
            Button(b.ReferenceHub,pulse);
        }
        Click(false); Assert(!trial.PulseQueued,"release ignored");
        Click(true);
        Assert(trial.PulseQueued&&!air.Game.Jets[1].PulseQueued,"independent left click");
        Click(true);Click(false);
        yield return Timing.WaitForSeconds(.23f);
        Assert(trial.Shots==shots+1&&Restored(b)&&Restored(late),"one manual pulse with empty hands");
        trial.Rest=0;trial.Progress=0;
        Click(true);Click(false);
        Assert(!trial.PulseQueued&&Restored(b),"unready click not buffered");
        yield return Timing.WaitForSeconds(.2f);
        Log.Info("[TEST] empty hands, left click, existing pack and isolation PASS");
        trial.Rest=1;trial.Progress=0;
        PulseButton(crew[b],true);
        Assert(!trial.PulseQueued,"early press ignored");
        trial.Rest=0;trial.Progress=1;
        PulseButton(crew[b],true);Assert(!trial.PulseQueued,"no repeat when held");
        // Keep the other pilot in front while the held input is sampled.
        air.Game.Jets[1].P=trial.P+trial.Nose.Forward*355;
        trial.AlignedAt=air.Game.Frame;
        int prior=trial.Shots;
        yield return Timing.WaitForSeconds(.15f);
        Assert(trial.Shots==prior,"no automatic release");
        PulseButton(crew[b],false);trial.Progress=1;
        PulseButton(crew[b],true);
        Assert(trial.PulseQueued&&!Menu(b,"pulse",out _),"single request");
        yield return Timing.WaitForSeconds(.18f);
        Assert(trial.Shots==prior+1&&trial.Rest>0,"one resolved pulse");
        trial.Rest=0;trial.Progress=1;PulseButton(crew[b],true);
        Assert(!trial.PulseQueued,"holding does not repeat after recharge");
        PulseButton(crew[b],false);
        Input(b,"pulse");Assert(trial.PulseQueued,"manual command");
        Log.Info("[TEST] no auto, early, repeat, press and command PASS");
        Assert(Restored(late)&&Restored(b),"both pilots still empty-handed");
        Input(late,"leave");
        Assert(air.Count==1&&air.Game.Bots[1],"left after start");
        LightingCheck(b,92,1);
        Input(b,"light 3");LightingCheck(b,138,1);
        frame.SetValue(air.Game,90*60-3,null);
        for(int n=0;n<30&&phase!=State.Results;n++)yield return Timing.WaitForSeconds(.1f);
        Assert(phase==State.Results&&crew[b].Result.Length>0,"second result");
        LightingCheck(b,111,0);
        yield return Timing.WaitForSeconds(7.8f);
        Assert(phase==State.Lobby&&air==null&&!crew[late].Ready&&!crew[b].Ready,"second return");
        Assert(slow.Intensity==0,"release motion slow");
        Assert(Restored(b),"no control leaked after results");
        b.RemoveItem(original);
        Assert((b.Gravity-gravity).sqrMagnitude<.01 && b.IsGodModeEnabled==god,"restore");
        Log.Info($"[TEST] count={WithoutDisplays()} baseline={before}");
        Assert(WithoutDisplays()==before,"cleanup");
        b.EnableEffect<NightVision>(24,0,false);
        Depart(b,false);LightingCheck(b,24,0);
        b.DisableEffect<NightVision>();
        Depart(late,false);
        yield return Timing.WaitForSeconds(.25f);
        Assert(AdminToy.List.Count==before,"private display leak");
        Log.Info("[TEST] TWO MATCHES PASS | no flight objects left");
    }
}
