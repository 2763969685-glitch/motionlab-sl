using System;
using RainControl;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using PlayerRoles.FirstPersonControl;
using CustomPlayerEffects;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;
namespace SkyDuel;

internal static class AirSpace {
    internal const float SeatHeight=885f,PlaneScale=.19f;
    internal static float Distance(float radius)=>7+35*(1-Mathf.Exp(-radius/340));
    internal static Vector3 Project(V relative,double pull){
        var v=new Vector3((float)relative.X,(float)relative.Y,(float)relative.Z);
        // Pull back along the same ray. Moving the origin down with the
        // chase camera would offset centred contacts from the crosshair.
        return v.normalized*(Distance(v.magnitude)+2.12f*(float)pull);
    }
    internal static Kit Create(Vector3 at,bool night,bool pilot,SeatStream stream=null){
        var sky=new Kit(at,stream:stream,stationary:true);
        try{
            if(pilot)sky.GeometryScale=1.22f;
            int idx=(pilot?2:0)+(night?1:0);
            switch(idx){
                case 0:Patterns.SkyDay(sky);break;
                case 1:Patterns.SkyNight(sky);break;
                case 2:Patterns.AirDay(sky);break;
                case 3:Patterns.AirNight(sky);break;
            }
            if(!sky.Synced || sky.Count!=Patterns.Size[idx]+1)throw new InvalidOperationException("Sky rig mismatch");
            return sky;
        }catch{sky.Dispose();throw;}
    }
    internal static Kit Plane(Vector3 at,int model,SeatStream stream=null){
        var k=new Kit(at,smoothing:42,stream:stream);
        try{
            Patterns.Plane[model](k);
            Airframe.Finish(k,model);
            k.Scale(Vector3.one*PlaneScale);
            if(!k.Synced||k.Count!=Patterns.Size[model+4]+Airframe.PartCount+1)throw new InvalidOperationException("Plane rig mismatch");
            return k;
        }catch{k.Dispose();throw;}
    }
    // The nearest contacts carry a small, static exhaust on the same root.
    // At distance, collapse the entire contact to one colour-coded diamond.
    internal static Kit Marker(Vector3 at,int side,SeatStream stream,bool compact){
        var k=new Kit(at,false,0,stream,simple:compact,grouped:true);
        try{
            // A small contact is one visible diamond, with no separate parent.
            if(compact){k.Scale(new Vector3(.77f,.16f,.77f));return k;}
            k.Box(Vector3.zero,new Vector3(.21f,.18f,1.26f),side==0?"23528D":"29333B");
            for(int s=-1;s<=1;s+=2)
                k.Beam(new Vector3(0,0,.21f),new Vector3(.68f*s,.056f,-.39f),.22f,.087f,side==0?"8AD9FF":"F3F4F6");
            k.Box(new Vector3(0,0,-.71f),new Vector3(.127f,.122f,.26f),"FFF9DA");
            k.Box(new Vector3(0,0,-.894f),new Vector3(.067f,.065f,.22f),side==0?"66DFFF":"FFAC62");
            return k;
        }catch{k.Dispose();throw;}
    }
}
internal sealed class AirRun:IDisposable {
    internal readonly WingGame Game;
    internal Action<Player,string,float> Send;
    internal Action<Player> Seated;
    internal Action<string,int> Sound;
    internal void Arm(float time){
        last=start=time;carry=0;
        foreach(var v in views)if(v!=null)v.ResetDraw();
    }
    int nextSeat;
    int Rotate(){
        int first=nextSeat;
        nextSeat=(first+1)%views.Length;
        return first;
    }
    internal bool Pump(){
        bool ready=true;
        int startAt=Rotate();
        for(int k=0;k<views.Length;k++){
            var v=views[(startAt+k)%views.Length];
            if(v==null)continue;
            bool entering=!v.Active;
            ready&=v.Prepare();
            if(entering&&v.Active)Seated?.Invoke(v.P);
        }
        return ready;
    }
    internal int SeatOf(Player p)=>Find(p)?.Slot??-1;
    internal void PulsePressed(Player player){
        var view=Find(player);
        if(view==null||!view.Active||!view.Valid||!player.IsReady||Game.Ended||Game.Hp[view.Slot]<=0)return;
        if(Time.realtimeSinceStartup>=start)Command(player,"pulse",out _);
    }
    internal void SetMotion(Player p,int key,bool pressed)=>Find(p)?.motion.Key(key,pressed);
    internal void SetKeys(Player p,int keys){var s=Find(p);if(s!=null&&s.UsedKeys!=keys){s.UsedKeys=keys;s.Refresh=true;}}
    internal void Board(Player p,bool open,int page=0){var v=Find(p);if(v!=null){v.Score=open;v.Page=page;v.Refresh=true;}}
    internal void SeatLabel(Player p,string text){var v=Find(p);if(v!=null)v.Team=text;}
    readonly Aim[] aims;
    readonly View[] views;
    float start,last;
    double carry;
    bool night;
    internal string Status=>$"{Game.Width}v{Game.Width}　{Count} 人　{Game.Size-Count} AI　剩余 {Game.Remaining}s";
    internal int Count{
        get{int n=0;foreach(var v in views)if(v!=null)n++;return n;}
    }
    internal AirRun(int count,bool rain){
        Game=new WingGame(count){Rain=rain}; night=rain;
        aims=new Aim[count];views=new View[count];
        for(int i=0;i<count;i++)Game.Bots[i]=true;
    }
    View Find(Player p)=>Array.Find(views,s=>s!=null && s.P==p);
    internal bool Flying(Player p)=>Find(p)!=null;
    internal bool Join(Player p,int type,out string info,int reserved=-1){
        if(Flying(p)){info=Status;return false;}
        if(Game.Ended || !p.IsHuman || !(p.RoleBase is IFpcRole) || p.Camera==null || p.CurrentItem!=null || p.IsNoclipEnabled || (p.TryGetEffect(out Ensnared e)&&e.Intensity!=0)){
            info="请空手加入，解除移动限制后再准备。";return false;
        }
        int side=reserved>=0?reserved%2:Recon.Team(type),slot=-1;
        for(int i=side;i<views.Length;i+=2)
            if((reserved<0||reserved==i)&&views[i]==null && Game.Hp[i]>0){slot=i;break;}
        if(slot<0){info="这个阵营没有空位，换另一侧机型或等待下一局。";return false;}
        View view=new View(p,slot,type,Game.Size);
        try{view.Build(Game,night);}catch{view.Dispose();throw;}
        views[slot]=view;Game.Bots[slot]=false;Game.Models[slot]=type;
        Game.Names[slot]=WingGame.CleanName(p.Nickname,slot);
        Game.Jets[slot].PulseQueued=false;
        if(Count==1)last=start=Time.realtimeSinceStartup+3;
        info=Status+"　视角转向，准星对准黄框，变绿后点左键释放脉冲。";return true;
    }
    internal bool Command(Player p,string action,out string info){
        var s=Find(p);info="请先用 .fleet fly 试飞。";
        if(s==null)return false;
        if(action=="leave"){Leave(p,true);info="已返回观景台。";return true;}
        if(Time.realtimeSinceStartup<start){info="编队集合中";return false;}
        bool ok;
        int i=s.Slot;
        if(action=="pulse"){
            var pilot=Game.Jets[i];
            ok=Game.Act(i,Move.Pulse);
            info=ok?"脉冲已释放":Game.Hp[i]<=0?"观战中":pilot.PulseQueued?"本次已确认":
                FlightHud.Blocked(FlightHud.Lock(Game,i));
        }else if(action=="compact"){
            s.Compact=!s.Compact;info=s.Compact?"仪表已精简":"仪表已展开";ok=true;
        }else if(action=="skill"||action=="scan"){
            if(action=="scan"&&(!night||!Recon.Scout(s.Type))){info="仅雨夜侦察机可共享方位。";ok=false;}
            else ok=Game.Skill(i,out info);
            if(ok&&night&&Recon.Scout(s.Type))Sound?.Invoke("scan",i%2);
        }else if(action=="next"){
            ok=Game.Cycle(i);info=ok?"已切换关注":"当前没有其他可切换的飞机";
        }else{
            ok=(action=="boost"||action=="turn") && Game.Act(i,action=="boost"?Move.Burst:Move.Curve);
            info=ok?(action=="boost"?"翻滚":"急转"):"机动暂不可用";
        }
        s.Note=info;
        s.Missed=action=="pulse"&&!ok;
        s.NoteUntil=Game.Frame+(s.Missed?32:80);
        s.Refresh=true;return ok;
    }
    internal void Leave(Player p,bool restore){
        var seat=Find(p);if(seat==null)return;
        views[seat.Slot]=null;Game.TakeOver(seat.Slot);
        seat.Return=restore;seat.Dispose();
    }
    internal void Weather(bool wet){
        if(wet==night)return;
        var changes=new List<(View seat,Kit kit,VortexRig storm)>();
        try{
            foreach(var s in views)if(s!=null){
                var kit=AirSpace.Create(s.Center,wet,true,s.Stream);
                try{changes.Add((s,kit,wet?new VortexRig(s.Center,s.Stream):null));}
                catch{kit.Dispose();throw;}
            }
        }catch{foreach(var c in changes){c.kit.Dispose();c.storm?.Dispose();}throw;}
        foreach(var c in changes){
            c.seat.Sky.Dispose();c.seat.Sky=c.kit;
            c.seat.Tornado?.Dispose();c.seat.Tornado=c.storm;
        }
        night=wet;Game.Rain=wet;Game.Scan.Clear();
    }
    internal bool Update(){
        float now=Time.realtimeSinceStartup;
        int startAt=Rotate();
        for(int k=0;k<views.Length;k++){
            var s=views[(startAt+k)%views.Length];
            if(s==null)continue;
            try {
                if(!s.Valid){Leave(s.P,true);continue;}
                if(!s.Prepare()&&!s.Active)continue;
                aims[s.Slot]=s.Read(now,now>=start&&s.P.IsReady&&Game.Hp[s.Slot]>0);
            }catch(Exception ex){Log.Warn("[Fleet] Seat input "+ex.Message);Leave(s.P,true);}
        }
        if(Count==0 || now-start>140)return false;
        if(now>=start){
            carry+=Math.Min(.15,Math.Max(0,now-last));last=now;
            while(carry>=Match.Step && !Game.Ended){
                carry-=Match.Step;
                Game.Tick(aims);
            }
        }
        if(Game.Ended)return false;
        int stride=Count>8?4:3;
        foreach(var s in views)if(s!=null&&s.Active){
            try{s.Draw(Game,Send,aims[s.Slot],night,now,Math.Max(0,start-now),stride);}
            catch(Exception ex){Log.Error("[Fleet] View "+ex.Message);Leave(s.P,true);}
        }
        return Count>0;
    }
    // Only a completed match can defer destruction. Restore controls and
    // position immediately, then release whole seats in child-first order.
    static readonly Queue<View> retiring=new();
    internal void Retire(){
        foreach(var s in views)if(s!=null)s.Release(true);
        Array.Clear(views,0,views.Length);
        Drain();
    }
    internal static void Drain(int budget=4){
        while(budget-->0 && retiring.Count>0)retiring.Dequeue().ReleaseMeshes();
    }
    public void Dispose(){
        foreach(var s in views)if(s!=null){
            s.Dispose();
        }
        Array.Clear(views,0,views.Length);
    }
    sealed class View:IDisposable {
        internal readonly Player P;
        internal readonly int Slot,Type;
        internal readonly Vector3 Center;
        internal Kit Sky;
        internal bool Return=true;
        readonly Vector3 saved,gravity,seat;
        readonly Vector2 look;
        readonly bool god;
        readonly int life;
        bool secured,closed;
        float unavailable;
        Kit plane,anchor;
        FlightFx fx;
        internal VortexRig Tornado;
        internal readonly FlightMotion motion=new();
        bool tethered,slowOwned,inFlight;
        const byte Slow=86;
        float nextCorrection;
        internal bool Score,Compact,Refresh=true;
        int lastEvent=-1000,lastFocus=-1;
        FlightHud.LockState lastLock;
        internal bool Missed;
        bool counting;
        float earliest;
        internal readonly SeatStream Stream;
        internal bool Active=>secured;
        private readonly float started;
        private int nextDraw=-1, lastPilot=-1, nextWind=-1;
        private float nextHint,nextRain,nextPose;
        private const int Detailed=3;
        private readonly int[] binding,rank;
        private readonly int[] lastPose;
        internal void ResetDraw(){nextDraw=-1;nextHint=0;Refresh=true;}
        internal int NoteUntil,Page,UsedKeys;
        internal string Team="";
        readonly int[] contacts;
        readonly double[] distances;
        internal string Note="";
        Kit[] icons;
        internal View(Player p,int slot,int type,int size){
            Slot=slot;Type=type;P=p;life=p.LifeId;god=p.IsGodModeEnabled;
            Stream=new SeatStream(P.ConnectionToClient);
            started=Time.realtimeSinceStartup;
            saved=p.Position;gravity=p.Gravity;look=p.LookRotation;
            int cols=(int)Math.Ceiling(Math.Sqrt(size));
            int rows=(size+cols-1)/cols;
            Center=new Vector3((slot%cols-(cols-1)*.5f)*204,AirSpace.SeatHeight,(slot/cols-(rows-1)*.5f)*204);
            contacts=new int[Math.Min(9,size-1)];distances=new double[contacts.Length];
            binding=new int[contacts.Length];rank=new int[binding.Length];lastPose=new int[binding.Length];
            for(int k=0;k<binding.Length;k++)binding[k]=-1;
            float dy=p.Camera.position.y-p.Position.y;
            seat=Center-Vector3.up*(dy>.12f&&dy<1.56f?dy:.65f);
        }
        internal void Build(WingGame g,bool wet){
            anchor=new Kit(Center,stream:Stream,stationary:true);anchor.EnsureSeatOrigin(Center);
            Sky=AirSpace.Create(Center,wet,true,Stream);
            plane=AirSpace.Plane(Center,Type,Stream);
            icons=new Kit[contacts.Length];
            for(int i=0;i<icons.Length;i++)icons[i]=AirSpace.Marker(Center,i%2,Stream,i>=Detailed);
            fx=new FlightFx(Center,Stream,Type,plane);
            if(wet)Tornado=new VortexRig(Center,Stream);
            // The first snapshots already include visibility and tint. Do not
            // switch every icon on in the same network tick at the starting bell.
            Render(g,Slot,Center,true,4);
            lastPilot=Slot;
        }
        // Do not move a player into a half-loaded cockpit. Transfer all parent
        // identities before their children and wait for the last view to drain.
        internal bool Prepare(){
            if(!Valid)throw new InvalidOperationException("Seat unavailable");
            if(!Stream.Flush()){
                if(!secured && Time.realtimeSinceStartup-started>12)throw new TimeoutException("Seat setup timed out");
                return false;
            }
            if(!secured){
                secured=true;P.Gravity=Vector3.zero;P.IsGodModeEnabled=true;
                P.EnableEffect<Ensnared>(1,160,false);tethered=true;
                P.Position=seat;P.LookRotation=new Vector2(0,Slot%2*180);
            }
            return true;
        }
        internal bool Valid{
            get{
                if(closed||P.IsDestroyed||!P.IsAlive||P.Camera==null||P.LifeId!=life)return false;
                if(P.IsReady)unavailable=0;
                else if(unavailable==0)unavailable=Time.realtimeSinceStartup;
                return unavailable==0||Time.realtimeSinceStartup-unavailable<2;
            }
        }
        void Unlock(){
            if(tethered&&P.TryGetEffect(out Ensnared e)&&e.Intensity==1)P.DisableEffect<Ensnared>();
            tethered=false;
        }
        internal Aim Read(float now,bool live){
            if(live&&!inFlight){
                if(!P.TryGetEffect(out Slowness slow)||slow.Intensity==0){
                    P.EnableEffect<Slowness>(Slow,160,false);slowOwned=true;
                    Unlock();
                }
                inFlight=true;
            }
            var f=P.Camera.forward;
            var aim=new V(f.x,f.y,f.z).Bearing;
            var pos=P.Position;
            if((pos-seat).sqrMagnitude>.60f*.60f && now>=nextCorrection){
                P.Position=seat;nextCorrection=now+.41f;
                motion.Recenter(now);
            }
            if(!live){motion.Reset(!inFlight&&P.IsReady);return aim;}
            if(P.RoleBase is IFpcRole role&&role.FpcModule.Motor!=null){
                var received=role.FpcModule.Motor.ReceivedPosition;
                if(!received.OutOfRange)pos=received.Position;
            }
            return new Aim(aim.Heading,aim.Climb,motion.Read(pos.x,pos.z,aim.Heading,now));
        }
        static Quaternion Rotation(Pilot p)=>Quaternion.Euler(-(float)p.Nose.Climb,(float)p.Nose.Heading,(float)p.Roll);
        // A sort-order change should not turn into a different network object
        // for every neighbour. Preserve bindings inside each detail tier.
        void BindContacts(int count){
            for(int k=0;k<binding.Length;k++){
                int lo=k<Detailed?0:Detailed, hi=k<Detailed?Math.Min(Detailed,count):count;
                rank[k]=-1;
                for(int r=lo;r<hi;r++)if(contacts[r]==binding[k]){rank[k]=r;break;}
            }
            for(int r=0;r<count;r++){
                int lo=r<Detailed?0:Detailed,hi=r<Detailed?Math.Min(Detailed,rank.Length):rank.Length;
                int free=-1;
                for(int k=lo;k<hi;k++){
                    if(rank[k]==r){free=-1;break;}
                    if(rank[k]<0&&free<0)free=k;
                }
                if(free>=0){rank[free]=r;binding[free]=contacts[r];lastPose[free]=-100;}
            }
        }
        void Render(WingGame g,int i,Vector3 eye,bool first,int stride){
            bool down=i!=Slot;
            var p=g.Jets[i];int selected=g.Focus[i];
            var rot=Rotation(p);
            plane.Visible(!down);
            // Aim may turn instantly or look down while the aircraft banks or
            // returns to the arena. Keep the chase pivot in camera space and
            // let only the hull orientation and its attachments follow the nose.
            var camera=first&&g.Frame==0 ? Quaternion.Euler(0,Slot%2*180,0) : P.Camera.rotation;
            var origin=eye+FlightFx.ChaseOffset(p,camera);
            var hull=FlightFx.Hull(origin,camera);
            if(!down)plane.Set(hull,rot*Quaternion.Euler(0,180,0));
            Vector3 focus=eye;
            var sight=camera*Vector3.forward;
            int shown=g.Contacts(i,contacts,distances,new V(sight.x,sight.y,sight.z));
            BindContacts(shown);
            for(int k=0;k<icons.Length;k++){
                var icon=icons[k];int r=rank[k];
                if(r<0){icon.Visible(false);binding[k]=-1;continue;}
                int j=binding[k];
                // The arrow uses the actual bearing. The target mesh itself
                // doesn't need updates while entirely behind the camera.
                if(j==selected){
                    focus=eye+AirSpace.Project(g.Jets[j].P-p.P,p.Pull);
                    if(Vector3.Dot(focus-eye,sight)<0){
                        icon.Visible(false);lastPose[k]=-100;continue;
                    }
                }
                icon.Visible(true);
                string rim=g.Frame-g.LastLost[j]<22?"FFAB89":
                    g.Frame-g.Healed[j]<38?"94FFD5":g.Guarded(j)?"B0ECFF":
                    g.Frame-g.LastSkill[j]<27||g.Jets[j].Shield?"FFF5CD":
                    j%2==0?"8AD9FF":"F3F4F6";
                bool compact=k>=Detailed;
                if(compact)icon.Tint(rim);
                else{
                    icon.Tint(j%2==0?"23528D":"29333B",0,1);icon.Tint(rim,1,2);
                    icon.Tint(g.Jets[j].Accelerating?"FFFFFF":g.Models[j]>=4?"66DFFF":"FFAC62",4,1);
                }
                // Always update the focus and newly bound markers. Interleave
                // distant wings on this seat's normal batch. Use a larger dead
                // zone for the smallest markers, relative to their depth.
                float d2=(float)distances[r];
                bool priority=first||j==selected||lastPose[k]<0||d2<80*80;
                int period=compact?(d2>180*180?5:3):(d2>220*220?3:2);
                if(!priority && (g.Frame/stride+k+Slot)%period!=0 &&
                    g.Frame-lastPose[k]<period*stride)continue;
                var point=j==selected?focus:eye+AirSpace.Project(g.Jets[j].P-p.P,p.Pull);
                var q=Rotation(g.Jets[j]);
                if(compact)q*=Quaternion.Euler(0,45,0);
                if(priority)icon.Set(point,q);
                else icon.Set(point,q, (point-eye).magnitude*(compact?.003f:.0016f),
                    compact?.995f:.99965f);
                lastPose[k]=g.Frame;
            }
            if(Tornado!=null&&(first||g.Frame>=nextWind)&&g.Storm is Vortex field){
                Tornado.Draw(field,p.P,origin);
                nextWind=g.Frame+(first?1+Slot%6:6);
            }
            fx.Draw(g,i,eye,hull,rot,focus,(focus-eye).sqrMagnitude>.001f,down,camera);
        }
        internal void Draw(WingGame g,Action<Player,string,float> send,Aim camera,bool wet,float now,float countdown,int stride){
            bool down=g.Hp[Slot]<=0;
            int i=down?g.Focus[Slot]:Slot;
            bool first=lastPilot!=i;
            // Cruise at 12 Hz in large rooms. Preserve 15 Hz in a lock,
            // during manoeuvres and while a pulse or impact is visible.
            var jet=g.Jets[i];
            if(stride==4 && !jet.Tracking && !jet.Accelerating && jet.Progress<1 &&
                g.Frame-jet.PulseFrame>24 && g.Frame-g.LastLost[i]>24)stride=5;
            // The game clock is frozen at zero in countdown. Do not let that
            // reset every seat to the very same tick for the rest of the match.
            if(nextDraw<0)nextDraw=1+Slot%stride;
            if(countdown<=0 && stride==4 && nextDraw>g.Frame+3)nextDraw=g.Frame+3;
            bool update=first||(countdown>0?now>=nextPose:g.Frame>=nextDraw);
            int latest=g.EventFrame(Slot);
            var state=FlightHud.Lock(g,i);
            bool changed=lastFocus!=g.Focus[i]||lastLock!=state;
            bool refresh=Refresh||first||counting!=(countdown>0)||((latest!=lastEvent||changed)&&now>=earliest)
                ||((update||countdown>0)&&now>=nextHint);
            if(wet && (update || (countdown>0&&now>=nextRain))){
                RainPlugin.MoveSeatRain(Stream.Peer,now);
                nextRain=now+.05f;
            }
            if(update){
                if(countdown<=0)nextDraw=g.Frame+stride-(g.Frame+stride-1-Slot%stride)%stride;
                nextPose=now+(nextPose==0?1+Slot%stride:stride)/60f;
                lastPilot=i;
                var eye=P.Camera.position;if((eye-Center).sqrMagnitude>1)eye=Center;
                Render(g,i,eye,first,stride);
            }
            if(!refresh)return;
            // Larger meter templates update on a slower heartbeat. Actions and events
            // take the fast path above, independently of the scene draw interval.
            // Important changes still bypass this heartbeat. Align ordinary
            // updates with a pose batch, and spread the countdown across seats.
            nextHint=now+(countdown>0?.32f+.01f*(Slot%5):Score?.49f:
                state==FlightHud.LockState.Charging?.25f:Compact?.42f:.38f);
            Refresh=false;
            lastEvent=latest;counting=countdown>0;earliest=now+.095f;
            var p=g.Jets[i];int selected=g.Focus[i];
            lastLock=state;lastFocus=selected;
            if(Missed&&changed)NoteUntil=0;
            bool beaconOn=state!=FlightHud.LockState.Hidden;
            int tag=g.Scan.Read(g,i,wet);
            string line=beaconOn?(wet?"雨夜　":"晴昼　")+Recon.Direction(camera,g.Jets[selected].P-p.P)
                :"雨幕遮蔽";
            string shared=tag>=0?Recon.Direction(camera,g.Jets[tag].P-p.P):"";
            string wind=g.Storm is Vortex storm?Recon.Direction(camera,storm.Center-p.P):"";
            string hint=FlightHud.Text(g,Slot,i,line,Score,Compact,countdown,g.Frame<NoteUntil?Note:"",Page,Team,UsedKeys,shared,wind);
            if(send!=null)send(P,hint,.65f);
            else if(!P.IsDummy)P.SendHint(string.Format(hint,"J","K","V","R","L","M","退格","左键"),.65f);
        }
        public void Dispose()=>Release(false);
        internal void Release(bool defer){
            if(closed)return;closed=true;
            try{
                if(secured && !P.IsDestroyed){
                    if(P.LifeId==life){
                        P.IsGodModeEnabled=god;
                        P.Gravity=gravity;
                        Unlock();
                        if(slowOwned&&P.TryGetEffect(out Slowness slow)&&slow.Intensity==Slow)P.DisableEffect<Slowness>();
                        if(Return){P.Position=saved;P.LookRotation=look;}
                    }
                }
            }catch(Exception ex){Log.Warn("[Fleet] Return "+ex.Message);}
            finally{
                if(defer)retiring.Enqueue(this);
                else ReleaseMeshes();
            }
        }
        internal void ReleaseMeshes(){
            if(icons!=null)foreach(var k in icons)k?.Dispose();
            Tornado?.Dispose();fx?.Dispose();plane?.Dispose();Sky?.Dispose();anchor?.Dispose();
        }
    }
}
