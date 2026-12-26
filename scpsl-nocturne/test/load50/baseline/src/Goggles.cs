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
        static readonly HintParameter[] Tokens = Array.ConvertAll<string,HintParameter>(
            Display.Parts, value => new StringHintParameter(value));
        readonly Cycle cycle;
        readonly Sound sound;
        readonly NightPlugin plugin;
        readonly PlayerRoleBase role;
        readonly Boost boost = new Boost();
        readonly OpticalRig rig;
        readonly double displayInterval;
        readonly Settings options;
        public Player Owner { get; }
        public bool Stowed => cycle.Mode == Phase.Stowed;
        public bool NeedsModel => rig!=null && rig.Pending;
        public bool ValidOwner => NightPlugin.Eligible(Owner) && Owner.RoleBase==role;
        public bool CanStream => NeedsModel && rig.Parked;
        public bool Urgent(double now) => CanStream && cycle.Mode==Phase.Lowering &&
            (rig.NeedsCore || cycle.Elapsed(now)<(crowded?StreamBudget.FinishCore:.34));
        public bool HoldDetails(double now) => crowded && (cycle.Mode==Phase.Lowering ||
            (cycle.Mode==Phase.Active && cycle.Elapsed(now)<StreamBudget.ResumeDetails-Cycle.LowerTime));
        public bool StreamBatch(int count) => rig.SendBatch(count);
        public bool JustToggled {get;private set;}
        bool crowded,stagger;
        double scanDelay;
        public void AssignSlot(int index,int count,int cold)
        {
            JustToggled=false;
            crowded=cold>=StreamBudget.Crowd && NeedsModel;
            double slot=StreamBudget.Slot(index,count);
            stagger=count>StreamBudget.SwitchLimit;
            scanDelay=count<12 ? 0 : .05+.044*slot;
        }
        Phase last = Phase.Stowed;
        bool lit, showing;
        double due, nextNotice, checkEquipment, refresh, nextCheck;
        int packet, lastStep=-1, lastDegrees=-1, lastPercent=-1;
        public Goggles(Player p, NightPlugin source, Sound audio)
        {
            Owner = p;
            role = p.RoleBase;
            sound = audio;
            plugin = source;
            options = source.Options;
            // Offset follow-up polls across the cohort, never the first response.
            displayInterval = .49 + .021 * (p.ConnectionToClient.connectionId & 7);
            if(options.ShowHud && options.UseModel)rig=source.Acquire(p);
            cycle = new Cycle(options.BatterySeconds, options.RechargeSeconds);
        }

        public bool Toggle(double now, out string reply)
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

        public bool Update(double now,ref int switches)
        {
            if (now < nextCheck) return true;
            if (!ValidOwner) return false;
            if (now >= checkEquipment) {
                if (!plugin.Equipped(Owner)) return false;
                checkEquipment = now + .2;
            }
            cycle.Advance(now);
            var state = cycle.Mode;
            if (state != last) {
                if (state == Phase.Lowering || state == Phase.Raising) packet = 0;
                lastStep = lastDegrees = lastPercent = -1;
                due = 0;
                last = state;
            }
            if (Stowed) {
                Close(true,true);
                return true;
            }
            double sec = cycle.Elapsed(now);
            bool spread=stagger && !cycle.Empty && (state==Phase.Lowering || state==Phase.Raising);
            double edge=state==Phase.Lowering ? Cycle.Contact : Cycle.Cut;
            bool power=cycle.Powered(now);
            if(spread) {
                // Latch completed switches even when the next frame is shorter.
                bool target=state==Phase.Lowering;
                power=lit;
                if(lit!=target && sec>=edge-Math.Min(.040,Time.unscaledDeltaTime+.006) &&
                    StreamBudget.ClaimSwitch(ref switches,sec,edge)) power=target;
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
                if(state==Phase.Lowering && sec<Cycle.Contact+.06)return true;
                if(state==Phase.Raising && sec>=.15) {
                    if(showing){Owner.SendHint("",.01f);showing=false;}
                    return true;
                }
            }
            if(steady && lastStep==-1 && sec<scanDelay) {
                nextCheck=now+scanDelay-sec;
                return true;
            }
            // Retain the calibrated HUD boot curve after the longer four-pod travel.
            if(state==Phase.Lowering){
                sec=sec<Cycle.Contact ? .54*sec/Cycle.Contact : .54+(sec-Cycle.Contact);
                if(sec>=.60)sec=Math.Max(.60,sec-scanDelay);
            }
            else if(state==Phase.Raising && sec>.15)
                sec=.15+(sec-.15)*.64/(Cycle.RaiseTime-.15);
            else if(state==Phase.Afterglow)sec-=Cycle.RaiseTime-.79;
            int step=Display.Step(state, sec);
            if (!steady && step==lastStep) return true;
            int degrees = state==Phase.Afterglow ? 0 : Mathf.RoundToInt(Owner.Camera.eulerAngles.y) % 360;
            int pct=cycle.Percent;
            if (steady && degrees==lastDegrees && pct==lastPercent && now<refresh) return true;
            string frame=Display.Wire(state,sec,pct,degrees,cycle.Empty);
            float duration=steady ? 3.8f : 1.25f;
            if(frame.IndexOf('{')>=0) Owner.SendHint(frame,Tokens,null,duration);
            else Owner.SendHint(frame,duration);
            showing=true;
            lastStep=step;
            if(steady) {
                lastDegrees=degrees;
                lastPercent=pct;
                refresh=now+2.4;
                due=now+displayInterval;
            }
            return true;
        }

        public OpticalRig Close(bool restore,bool keepModel=false)
        {
            try {
                if (restore && lit && Owner.IsReady && Owner.RoleBase == role) boost.Release();
                if (showing && Owner.IsReady) Owner.SendHint("", .01f);
            }
            catch (Exception e) { Logger.Warn("[Nocturne] Cleanup: " + e.Message); }
            showing = lit = false;
            try {
                if(keepModel && rig!=null){
                    rig.Park();
                    if(rig.Reusable)return rig;
                }
                rig?.Close();
            }
            catch(Exception e){Logger.Warn("[Nocturne] Model cleanup: "+e.Message);}
            return null;
        }
    }
}
