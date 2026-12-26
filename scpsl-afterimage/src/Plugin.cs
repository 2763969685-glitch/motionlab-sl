using System;
using System.Collections.Generic;
using System.Linq;
using CommandSystem;
using Hints;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using PlayerRoles;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace Afterimage
{
    public sealed class Entrance : Plugin
    {
        public override string Name => "Afterimage";
        public override string Author => "Afterimage";
        public override string Description => "余像 · 九尾狐与混沌分裂者增援字幕";
        public override Version Version => new Version(1,2,1);
        public override Version RequiredApiVersion => new Version(1,1,7);
        internal static Entrance Current;
        sealed class Viewer
        {
            internal Player Player;
            internal RoleTypeId Role;
            internal float Start;
            internal int Frame = -1;
            internal float HeldUntil;
            internal bool Chaos;
            internal bool Gold;
        }
        readonly List<Viewer> viewers = new List<Viewer>();
        internal bool GoldWaves;
        CoroutineHandle? loop;
        public override void Enable()
        {
            Current=this;
            ServerEvents.WaveRespawned+=Wave;
            ServerEvents.WaitingForPlayers+=Stop;
            ServerEvents.RoundRestarted+=Stop;
            ServerEvents.RoundEnded+=End;
        }
        public override void Disable()
        {
            Current=null;
            ServerEvents.WaveRespawned-=Wave;
            ServerEvents.WaitingForPlayers-=Stop;
            ServerEvents.RoundRestarted-=Stop;
            ServerEvents.RoundEnded-=End;
            Stop();
            Film.Clear();
        }
        void End(RoundEndedEventArgs _) => Stop();
        void Stop()
        {
            if(loop.HasValue) Timing.KillCoroutines(loop.Value);
            loop=null;
            foreach(var viewer in viewers)CancelHold(viewer);
            viewers.Clear();
        }
        static bool Online(Player p) => p!=null && !p.IsDestroyed && !p.IsHost && !p.IsDummy && p.IsReady && p.IsAlive &&
            p.ConnectionToClient!=null && p.ConnectionToClient.isReady;
        void Wave(WaveRespawnedEventArgs e)
        {
            if(e.Players==null)return;
            // Let the built-in role card finish. Use the same clock for every viewer in the wave.
            float start=Time.realtimeSinceStartup+7.5f;
            foreach(var p in e.Players) Queue(p,start,GoldWaves);
        }
        internal bool Begin(Player p,float start) => Queue(p,start,false);
        internal bool BeginGold(Player p,float start) => Queue(p,start,true);
        bool Queue(Player p,float start,bool gold)
        {
            if(!Online(p) || (!p.IsNTF && !p.IsChaos))return false;
            Skip(p);
            viewers.Add(new Viewer { Player=p,Role=p.Role,Chaos=p.IsChaos,Gold=gold,Start=start });
            if(!loop.HasValue) loop=Timing.RunCoroutine(Animate());
            return true;
        }
        // A manual skip or replacement can interrupt a long title hold.
        // Leave other roles' Hint layers alone and never clear pending cues.
        static void CancelHold(Viewer v)
        {
            if(v.HeldUntil<=Time.realtimeSinceStartup)return;
            try
            {
                if(Online(v.Player) && v.Player.Role==v.Role)
                    v.Player.SendHint("<#00000000>.",Array.Empty<HintParameter>(),null,.04f);
            }
            catch(Exception ex) { Log.Error("[Afterimage] "+ex); }
        }
        internal bool Skip(Player p)
        {
            for(int i=viewers.Count-1;i>=0;i--)
            {
                if(viewers[i].Player!=p)continue;
                var v=viewers[i];
                viewers.RemoveAt(i);
                CancelHold(v);
                return true;
            }
            return false;
        }
        internal int Count => viewers.Count;
        IEnumerator<float> Animate()
        {
            yield return 0;
            while(viewers.Count>0)
            {
                float now=Time.realtimeSinceStartup;
                for(int i=viewers.Count-1;i>=0;i--)
                {
                    var v=viewers[i];
                    try
                    {
                        if(!Online(v.Player) || v.Player.Role!=v.Role) {viewers.RemoveAt(i);continue;}
                        if(now<v.Start)continue;
                        int tick=(int)((now-v.Start)*Film.Fps);
                        if(tick>=Film.Count) {viewers.RemoveAt(i);continue;}
                        int frame=Film.Sample(tick,v.Gold);
                        if(frame<0 || frame==v.Frame)continue;
                        var packet=Film.Get(v.Chaos,frame,v.Gold);
                        float duration=Film.Lifetime(tick,v.Gold);
                        v.Player.SendHint(packet.Body,packet.Parameters,null,duration);
                        v.HeldUntil=duration>.45f ? now+duration : 0;
                        v.Frame=frame;
                    }
                    catch(Exception ex) {viewers.RemoveAt(i); Log.Error("[Afterimage] "+ex);}
                }
                yield return 0;
            }
            loop=null;
        }
    }
    [CommandHandler(typeof(RemoteAdminCommandHandler))]
    public sealed class Cue : ICommand
    {
        public string Command => "afterimage";
        public string[] Aliases => Array.Empty<string>();
        public string Description => "afterimage <player id> [gold] | style gold|classic | status";
        public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response)
        {
            response="Permission denied";
            var plugin=Entrance.Current;
            if(plugin==null || !Misc.CheckPermission(sender,PlayerPermissions.ServerConfigs))return false;
            response=Description;
            if(args.Count<1 || args.Count>2)return false;
            string arg=args.Array[args.Offset];
            string style=args.Count==2?args.Array[args.Offset+1]:"classic";
            if(style!="classic" && style!="gold")return false;
            if(arg=="status" && args.Count==1){response="AFTERIMAGE_ACTIVE "+plugin.Count+" style="+(plugin.GoldWaves?"gold":"classic");return true;}
            if(arg=="style" && args.Count==2){plugin.GoldWaves=style=="gold";response="AFTERIMAGE_STYLE "+style;return true;}
            if(!int.TryParse(arg,out int id))return false;
            var p=Player.Get(id);
            float start=Time.realtimeSinceStartup+.32f;
            if(!(style=="gold"?plugin.BeginGold(p,start):plugin.Begin(p,start))){response="Expected live NTF or Chaos player.";return false;}
            response="AFTERIMAGE_CUE "+p.Role;
            return true;
        }
    }
    [CommandHandler(typeof(ClientCommandHandler))]
    public sealed class Dismiss : ICommand
    {
        public string Command => "skipintro";
        public string[] Aliases => Array.Empty<string>();
        public string Description => "跳过当前增援字幕";
        public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response)
        {
            bool ok=Entrance.Current?.Skip(Player.Get(sender))==true;
            response=ok?"已跳过":"没有正在播放的字幕";
            return ok;
        }
    }
}
