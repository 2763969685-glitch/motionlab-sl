using System;
using Hints;
using LabApi.Features.Wrappers;
using PlayerRoles;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace Nocturne
{
    internal sealed class Goggles
    {
        static HintParameter[] Tokens(string[] parts) => Array.ConvertAll<string,HintParameter>(
            parts, value => new StringHintParameter(value));
        static readonly HintParameter[] MeterTokens=Tokens(Display.Parts);
        static readonly HintParameter[] ScanTokens=Tokens(Display.Scan), BodyTokens=Tokens(Display.Body);
        // Native TextHint parameters evaluate on the client's network clock.
        // Zero end tangents give the same smoothstep motion as the HUD builder.
        static AnimationCurve Smooth(float time,float a,float b) =>
            AnimationCurve.EaseInOut(0,a,time,b);
        // Deliver the scan ahead of contact. Keep every layer transparent
        // while the tubes are still descending, even on a low-latency client.
        static readonly AnimationCurve gain=new AnimationCurve(
            new Keyframe(.054f,0),new Keyframe(.060f,68.3f),new Keyframe(.2997f,39.78f));
        static readonly AnimationCurve line=Smooth(.66f,21.284f,-4.679f);
        static readonly AnimationCurve progress=AnimationCurve.Linear(0,0,.66f,100);
        static AnimationCurve Pulse(float max) => new AnimationCurve(
            new Keyframe(.054f,0),new Keyframe(.060f,max*.28173f),new Keyframe(.33f,max),
            new Keyframe(.66f,0,-max*Mathf.PI/.66f,0));
        static readonly AnimationCurve ink=Pulse(255), highlight=Pulse(216.75f);
        static HintParameter[] Sweep(double origin) => new HintParameter[] {
            new AnimationCurveHintParameter(origin,gain,"X2",true),
            new AnimationCurveHintParameter(origin,line,"0.##",false),
            new AnimationCurveHintParameter(origin,highlight,"X2",true),
            new AnimationCurveHintParameter(origin,ink,"X2",true),
            new AnimationCurveHintParameter(origin,progress,"00",true)
        };
        static readonly AnimationCurve cutTint=Smooth(.22f,39.78f,0);
        static readonly AnimationCurve cutLine=Smooth(.175f,67.6f,234.6f);
        static AnimationCurve Envelope(float start,float mid,float end) => new AnimationCurve(
            new Keyframe(0,start),new Keyframe(.18f,mid),new Keyframe(.72f,mid),new Keyframe(1.06f,end));
        static readonly AnimationCurve cardInk=Envelope(40,255,0), cardTint=Envelope(22,143,0);
        // The two bars use different font scales. Interpolate their advances
        // in em on the client; their centers remain fixed throughout the fade.
        static readonly AnimationCurve cardLeft=Envelope(-.785f,-5.02f,-.65f);
        static AnimationCurve Width(float scale) => Envelope(
            1.57f/scale-.427f,10.04f/scale-.427f,1.30f/scale-.427f);
        static readonly AnimationCurve panel=Width(2.13f), stripe=Width(.07f);
        static HintParameter Alpha(double t,AnimationCurve value) =>
            new AnimationCurveHintParameter(t,value,"X2",true);
        static HintParameter Span(double t,AnimationCurve value) =>
            new AnimationCurveHintParameter(t,value,"0.##",false);
        void SendEnd(double elapsed)
        {
            double t=Mirror.NetworkTime.time-elapsed;
            Owner.SendHint(Display.EndCard(cycle.Empty,cycle.Percent),new HintParameter[]{
                Alpha(t,cardInk),Alpha(t,cardTint),Span(t,cardLeft),Span(t,panel),Span(t,stripe)
            },null,FrameLifetime);
            Remember(FrameLifetime);
            lastStep=63;
        }
        readonly HintParameter[] meter=new HintParameter[MeterTokens.Length+1];
        readonly Cycle cycle;
        readonly Sound sound;
        readonly NightPlugin plugin;
        readonly PlayerRoleBase role;
        readonly Boost boost = new Boost();
        readonly OpticalRig rig;
        readonly double displayInterval;
        readonly Settings options;
        public Player Owner { get; }
        public bool Waiting { get; private set; }
        public bool Stowed => !Waiting && cycle.Mode == Phase.Stowed;
        public bool NeedsModel => rig!=null && rig.Pending;
        public bool ValidOwner => NightPlugin.Eligible(Owner) && Owner.RoleBase==role;
        public bool CanStream => NeedsModel && rig.Parked;
        public bool Urgent(double now) => CanStream && cycle.Mode==Phase.Lowering &&
            (rig.NeedsCore || (!crowded && cycle.Elapsed(now)<.34));
        public bool Crowded => crowded;
        public bool HoldDetails(double now) =>
            Waiting ? now-waitStart<StreamBudget.WaitForLift :
            crowded && (cycle.Mode==Phase.Lowering ||
            (cycle.Mode==Phase.Active && cycle.Elapsed(now)<StreamBudget.ResumeDetails));
        public bool CheckingMeter(double now) => cycle.Mode==Phase.Active && now>=due && now>=nextCheck;
        public bool StreamBatch(int count) => rig.SendBatch(count);
        public bool JustToggled {get;private set;}
        bool crowded;
        double scanDelay, switchOffset, waitStart;
        public void AssignSlot(int index,int count,int cold)
        {
            JustToggled=false;
            crowded=cold>=StreamBudget.Crowd && NeedsModel;
            double slot=StreamBudget.Slot(index,count);
            switchOffset=StreamBudget.SwitchOffset(index,count);
            scanDelay=count<12 ? 0 : .05+.044*slot;
        }
        Phase last = Phase.Stowed;
        bool lit, showing;
        const float MeterLifetime=6.2f, FrameLifetime=1.25f, SweepLifetime=1.8f;
        double hintExpires;
        // SL can reveal an older, longer-lived TextHint once the top one
        // expires. An empty one-frame hint does not retire a six-second meter.
        // Cover just the remaining lifetime, without any periodic clear loop.
        void Remember(float lifetime)
        {
            showing=true;
            hintExpires=Math.Max(hintExpires,Time.realtimeSinceStartup+lifetime);
        }
        void Hide()
        {
            if(!showing)return;
            if(Owner.IsReady)
                Owner.SendHint(Display.Transparent,(float)Math.Max(.25,hintExpires-Time.realtimeSinceStartup+.25));
            showing=false;
        }
        double due, nextNotice, checkEquipment, refresh, nextCheck;
        int packet, lastStep=-1, lastDegrees=-1, lastLevel=-1;
        public Goggles(Player p, NightPlugin source, Sound audio)
        {
            Owner = p;
            role = p.RoleBase;
            sound = audio;
            plugin = source;
            options = source.Options;
            MeterTokens.CopyTo(meter,0);
            // Offset follow-up polls across the cohort, never the first response.
            displayInterval = .49 + .021 * (p.ConnectionToClient.connectionId & 7);
            if(options.ShowHud && options.UseModel)rig=source.Acquire(p);
            cycle = new Cycle(options.BatterySeconds, options.RechargeSeconds);
        }

        public void RequestRemoval()
        {
            cycle.RequestRemoval();
            nextCheck=0;
        }
        public bool Select(double now, out string reply)
        {
            reply="夜视仪切换中。";
            if(Waiting || cycle.Releasing)return false;
            if(Stowed){
                cycle.Advance(now);
                var peer=NightPlugin.Peer;
                if(peer!=null && cycle.CanStart){
                    int result=peer(Owner);
                    if(result==2)return false;
                    if(result==1){
                        Waiting=true;
                        waitStart=now;
                        nextCheck=0;
                        reply="正在换用 "+Variant.Title+"。";
                        return true;
                    }
                }
            }
            return Toggle(now,out reply);
        }

        bool Toggle(double now, out string reply)
        {
            if (!cycle.Toggle(now)) {
                reply = Stowed ? $"电量 {cycle.Percent}%  ·  充至 10% 后可用" : "正在操作夜视仪。";
                if (Stowed && now > nextNotice) {
                    Owner.SendHint(reply, 1.5f);
                    nextNotice = now + 1.5;
                }
                return false;
            }
            nextCheck = 0;
            JustToggled=true;
            reply = cycle.Mode == Phase.Lowering ? "正在佩戴夜视仪。" : "正在摘下夜视仪。";
            return true;
        }

        public bool Update(double now)
        {
            if (now < nextCheck) return true;
            if (!ValidOwner) return false;
            if (now >= checkEquipment) {
                if (!plugin.Equipped(Owner)) return false;
                checkEquipment = now + .2;
            }
            if(Waiting){
                if((NightPlugin.Peer?.Invoke(Owner) ?? 0)!=0)return true;
                Waiting=false;
                if(!Toggle(now,out _))return false;
            }
            cycle.Advance(now);
            var state = cycle.Mode;
            if (state != last) {
                if (state == Phase.Lowering || state == Phase.Raising) packet = 0;
                lastStep = lastDegrees = lastLevel = -1;
                due = 0;
                last = state;
            }
            if (Stowed) {
                Close(true,true);
                return true;
            }
            double sec = cycle.Elapsed(now);
            bool spread=switchOffset!=0 && !cycle.Empty && (state==Phase.Lowering || state==Phase.Raising);
            double edge=state==Phase.Lowering ? Cycle.Contact : Cycle.Cut;
            bool power=cycle.Powered(now);
            if(spread) {
                // Latch completed switches even when the next frame is shorter.
                bool target=state==Phase.Lowering;
                power=lit;
                if(lit!=target && sec>=edge+switchOffset)power=target;
            }
            if (power && !lit) {
                if (!boost.Begin(Owner, options.Intensity)) return false;
                lit = true;
            }
            if (!power && lit) {
                boost.Release();
                lit = false;
            }
            if (lit && !boost.Valid) return false;
            bool steady = state == Phase.Active;
            // The audio ends before steady operation. Limit owner checks
            // between heading, battery and effect changes.
            if (steady) nextCheck = now<due ? Math.Min(now+.09,due) : now+.09;
            else sound.Pump(Owner, state==Phase.Lowering, options.SoundVolume, sec, ref packet);
            if (!options.ShowHud || now < due) return true;
            if(rig!=null && rig.Animate(state,sec)) {
                if(state==Phase.Lowering) {
                    if(lastStep!=13 && sec>=.438+1.20*scanDelay)
                        SendSweep(sec);
                    return true;
                }
                if(state==Phase.Raising) {
                    if(sec>=.15)Hide();
                    else if(lastStep<0 && sec>=scanDelay*.51){
                        double t=Mirror.NetworkTime.time-sec;
                        Owner.SendHint(Display.Cut,new HintParameter[]{Alpha(t,cutTint),Alpha(t,cutLine)},null,FrameLifetime);
                        Remember(FrameLifetime);
                        lastStep=29;
                    }
                    return true;
                }
                if(state==Phase.Afterglow){
                    double elapsed=sec-Cycle.RaiseTime;
                    if(lastStep<0 && elapsed>=scanDelay)SendEnd(elapsed);
                    return true;
                }
            }
            if(steady && lastStep==-1 && sec<Cycle.LowerTime+scanDelay) {
                nextCheck=now+Cycle.LowerTime+scanDelay-sec;
                return true;
            }
            // Retain the calibrated HUD boot curve after the longer four-pod travel.
            if(state==Phase.Lowering){
                sec=sec<Cycle.Contact ? .54*sec/Cycle.Contact : .54+(sec-Cycle.Contact);
                if(sec>=.60) {
                    if(sec<.60+scanDelay*.60)return true;
                    if(lastStep==13)return true;
                    SendSweep(sec-.54+Cycle.Contact);
                    return true;
                }
            }
            else if(state==Phase.Raising && sec>.15)
                sec=.15+(sec-.15)*.64/(Cycle.RaiseTime-.15);
            else if(state==Phase.Afterglow)sec-=Cycle.RaiseTime-.79;
            int step=Display.Step(state, sec);
            if (!steady && step==lastStep) return true;
            int degrees = state==Phase.Afterglow ? 0 : Mathf.RoundToInt(Owner.Camera.eulerAngles.y) % 360;
            int pct=cycle.Percent;
            int level=Display.Gauge(pct);
            if (steady && degrees==lastDegrees && level==lastLevel && now<refresh) return true;
            if(steady) {
                if(lastStep==-1) {
                    // RoundToInt(x+.49999) tracks the server's ceiling rule.
                    var origin=Mirror.NetworkTime.time-(1-cycle.Cell)*options.BatterySeconds;
                    meter[MeterTokens.Length]=new AnimationCurveHintParameter(origin,plugin.Charge,"0",true);
                }
                Owner.SendHint(Display.Meter(pct,degrees),meter,null,MeterLifetime);
            } else {
                string frame=Display.Wire(state,sec,pct,degrees,cycle.Empty);
                if(frame.IndexOf('{')>=0)
                    Owner.SendHint(frame,Display.Dictionary(step)==Display.Scan ? ScanTokens : BodyTokens,null,FrameLifetime);
                else Owner.SendHint(frame,FrameLifetime);
            }
            Remember(steady ? MeterLifetime : FrameLifetime);
            lastStep=step;
            if(steady) {
                lastDegrees=degrees;
                lastLevel=level;
                refresh=now+5.55;
                due=now+displayInterval;
            }
            return true;
        }

        void SendSweep(double elapsed)
        {
            double origin=Mirror.NetworkTime.time-elapsed+Cycle.Contact+scanDelay;
            Owner.SendHint(Display.Boot,Sweep(origin),null,SweepLifetime);
            Remember(SweepLifetime);
            lastStep=13;
        }

        public OpticalRig Close(bool restore,bool keepModel=false)
        {
            try {
                if (restore && lit && Owner.IsReady && Owner.RoleBase == role) boost.Release();
                Hide();
            }
            catch (Exception e) { Logger.Warn("["+Variant.Name+"] Cleanup: " + e.Message); }
            showing = lit = false;
            try {
                if(keepModel && rig!=null){
                    rig.Park();
                    if(rig.Reusable)return rig;
                }
                rig?.Close();
            }
            catch(Exception e){Logger.Warn("["+Variant.Name+"] Model cleanup: "+e.Message);}
            return null;
        }
    }
}
