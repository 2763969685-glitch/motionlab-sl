using System;
using System.Collections.Generic;
using System.Linq;
using CommandSystem;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using UnityEngine;
using UserSettings.ServerSpecific;
using Logger = LabApi.Features.Console.Logger;

namespace Nocturne
{
    public sealed class Settings
    {
        public int BatterySeconds { get; set; } = 120;
        public int RechargeSeconds { get; set; } = 60;
        public byte Intensity { get; set; } = 25;
        public float SoundVolume { get; set; } = .76f;
        public bool ShowHud { get; set; } = true;
        public bool UseModel { get; set; } = true;
        public bool PreloadModel { get; set; } = true;
        public int ModelNodesPerSecond { get; set; } = StreamBudget.DefaultRate;
        public bool RequireFlashlight { get; set; } = false;
    }

    public sealed class NightPlugin : Plugin<Settings>
    {
        public override string Name => Variant.Name;
        public override string Description => Variant.Description;
        public override string Author => "Nocturne";
        public override Version Version => new Version(1, 10, 1);
        public override Version RequiredApiVersion => new Version(1, 1, 7);
        public override string ConfigFileName => Variant.Name;
        internal static NightPlugin Instance;
        readonly Dictionary<Player, Goggles> devices = new Dictionary<Player, Goggles>();
        // Only the hidden geometry survives a role change. The effect,
        // equipment, charge, HUD, and cycle are owned by the individual life.
        readonly Dictionary<Player,OpticalRig> parked = new Dictionary<Player,OpticalRig>();
        readonly List<Goggles> snapshot = new List<Goggles>();
        readonly Dictionary<Player,double> pending = new Dictionary<Player,double>();
        readonly List<Player> due = new List<Player>();
        readonly List<Goggles> urgent = new List<Goggles>(), background = new List<Goggles>();
        readonly StreamBudget bandwidth = new StreamBudget();
        int front, back;
        double checkPending;
        bool refreshActive;
        Sound sound;
        internal AnimationCurve Charge {get; private set;}
        CoroutineHandle? loop;
        SSKeybindSetting key;
        internal Settings Options { get; private set; }

        const string Channel="SL.QuadOptics.Switch.v1.";
        internal static Func<Player,int> Peer => AppDomain.CurrentDomain.GetData(Channel+Variant.Peer) as Func<Player,int>;
        // 0 free, 1 releasing, 2 already waiting on the requesting device.
        int YieldToPeer(Player wearer)
        {
            if(!devices.TryGetValue(wearer,out var g) || g.Stowed)return 0;
            if(g.Waiting)return 2;
            g.RequestRemoval();
            return 1;
        }
        public override void Enable()
        {
            Options = Config ?? new Settings();
            Options.ModelNodesPerSecond=Mathf.Clamp(Options.ModelNodesPerSecond,256,2400);
            Options.BatterySeconds = Mathf.Clamp(Options.BatterySeconds, 10, 3600);
            Charge=AnimationCurve.Linear(0,100.49999f,Options.BatterySeconds,.49999f);
            Options.RechargeSeconds = Mathf.Clamp(Options.RechargeSeconds, 5, 3600);
            Options.Intensity = (byte)Math.Max(1, (int)Options.Intensity);
            Options.SoundVolume = float.IsNaN(Options.SoundVolume) ? 0 : Mathf.Clamp01(Options.SoundVolume);
            sound = new Sound();
            Instance = this;
            AppDomain.CurrentDomain.SetData(Channel+Variant.Name,(Func<Player,int>)YieldToPeer);
            PlayerEvents.Left += Left;
            PlayerEvents.Death += Died;
            PlayerEvents.ChangedRole += Switched;
            ServerEvents.RoundRestarted += Reset;
            ServerEvents.WaitingForPlayers += Reset;
            ServerEvents.RoundEnded += Ended;
            var all = ServerSpecificSettingsSync.DefinedSettings ?? Array.Empty<ServerSpecificSettingBase>();
            int id = Variant.KeyId;
            while (all.Any(s => s != null && s.SettingId == id)) id++;
            #if VESPER
            const KeyCode suggested=KeyCode.J;
#else
            const KeyCode suggested=KeyCode.H;
#endif
            key = new SSKeybindSetting(id, Variant.Title+"  /  佩戴 · 摘下", suggested, true, false,
                (Options.RequireFlashlight ? "人类携带手电筒时可用。" : "人类可使用。") +
                "收起后自动充电，按另一款的键切换。控制台 ."+Variant.Command+"。", 1);
            ServerSpecificSettingsSync.DefinedSettings = all.Concat(new[]{ key }).ToArray();
            ServerSpecificSettingsSync.ServerOnSettingValueReceived += Input;
            if (Mirror.NetworkServer.active) ServerSpecificSettingsSync.SendToAll();
            foreach(var p in Player.ReadyList) if(Eligible(p))Prepare(p);
        }
        public override void Disable()
        {
            if(Instance==this)AppDomain.CurrentDomain.SetData(Channel+Variant.Name,null);
            Instance = null;
            ServerSpecificSettingsSync.ServerOnSettingValueReceived -= Input;
            PlayerEvents.Left -= Left;
            PlayerEvents.Death -= Died;
            PlayerEvents.ChangedRole -= Switched;
            ServerEvents.RoundRestarted -= Reset;
            ServerEvents.WaitingForPlayers -= Reset;
            ServerEvents.RoundEnded -= Ended;
            Reset();
            Display.Clear();
            var all = ServerSpecificSettingsSync.DefinedSettings;
            if (all != null && key != null) {
                ServerSpecificSettingsSync.DefinedSettings = all.Where(s => !ReferenceEquals(s, key)).ToArray();
                if (Mirror.NetworkServer.active) ServerSpecificSettingsSync.SendToAll();
            }
            key = null;
        }
        void Reset()
        {
            if (loop.HasValue) Timing.KillCoroutines(loop.Value);
            loop = null;
            foreach (var pair in devices) pair.Value.Close(true);
            devices.Clear();
            foreach (var rig in parked.Values) rig.Close();
            parked.Clear();
            snapshot.Clear();
            pending.Clear();due.Clear();urgent.Clear();background.Clear();
            bandwidth.Reset();front=back=0;checkPending=0;
            refreshActive = false;
            sound?.Stop();
            OpticalRig.Reset();
        }
        void Ended(RoundEndedEventArgs e) => Reset();
        void Left(PlayerLeftEventArgs e)
        {
            Forget(e.Player, false);
            if(e.Player!=null && parked.TryGetValue(e.Player,out var rig)){
                parked.Remove(e.Player);
                rig.Close();
            }
        }
        void Died(PlayerDeathEventArgs e) => Forget(e.Player, false, true);
        void Switched(PlayerChangedRoleEventArgs e)
        {
            Forget(e.Player, false, true);
            Prepare(e.Player);
        }
        internal OpticalRig Acquire(Player player)
        {
            if(parked.TryGetValue(player,out var rig)){
                parked.Remove(player);
                if(rig.Reusable)return rig;
                rig.Close();
            }
            return new OpticalRig(player);
        }
        void Wake(){
            refreshActive=true;
            if(!loop.HasValue)loop=Timing.RunCoroutine(Tick());
        }
        void Prepare(Player p)
        {
            if(!Options.ShowHud || !Options.UseModel || !Options.PreloadModel || p==null ||
                p.IsDummy || p.IsHost)return;
            // Allow role, inventory and the game's own spawn stream to settle.
            pending[p]=Time.realtimeSinceStartup+3.0;
            Wake();
        }
        void StartDue(double now)
        {
            if(pending.Count==0 || now<checkPending)return;
            checkPending=now+.12;
            due.Clear();
            foreach(var item in pending)if(item.Value<=now)due.Add(item.Key);
            foreach(var p in due){
                pending.Remove(p);
                try{
#if VESPER
                    // The default model gets the join-time budget when both are installed.
                    if(Peer!=null)continue;
#endif
                    if(Eligible(p) && Equipped(p) && !devices.ContainsKey(p)){
                        devices.Add(p,new Goggles(p,this,sound));
                        refreshActive=true;
                    }
                }catch(Exception ex){Logger.Warn("["+Variant.Name+"] Skipping model preload: "+ex.Message);}
            }
            due.Clear();
        }
        void Forget(Player p, bool restore, bool retain=false)
        {
            if(p!=null)pending.Remove(p);
            if (p == null || !devices.TryGetValue(p, out var device)) return;
            devices.Remove(p);
            refreshActive = true;
            var rig=device.Close(restore,retain);
            if(rig!=null)parked[p]=rig;
        }
        void Input(ReferenceHub hub, ServerSpecificSettingBase setting)
        {
            if (setting is SSKeybindSetting k && key != null && k.SettingId == key.SettingId && k.SyncIsPressed)
                TryUse(Player.Get(hub), out _);
        }
        internal static bool Eligible(Player p) => p != null && p.IsReady && !p.IsHost && !p.IsDummy && p.IsAlive && p.IsHuman;
        internal bool Equipped(Player p) => !Options.RequireFlashlight || p.Items.Any(item => item.Type == ItemType.Flashlight);
        internal bool TryUse(Player p, out string reply)
        {
            reply = "只有存活的人类角色能使用夜视仪。";
            if (!Eligible(p)) return false;
            try {
                if (!Equipped(p)) {
                    reply = "携带手电筒才能使用夜视仪。";
                    p.SendHint(reply, 1.6f);
                    return false;
                }
                if (!devices.TryGetValue(p, out var device)) {
                    pending.Remove(p);
                    device = new Goggles(p, this, sound);
                    devices.Add(p, device);
                }
                bool changed = device.Select(Time.realtimeSinceStartup, out reply);
                if (changed) Wake();
                return changed;
            }
            catch (Exception e) {
                Forget(p, true);
                Logger.Error("["+Variant.Name+"] Input failed: " + e);
                reply = "夜视仪暂不可用。";
                return false;
            }
        }
        // Do not let simultaneous first presses each claim a private burst.
        // A complete pass distributes one batch per player, rotating the start
        // point when the server quota ends in the middle of a pass.
        void Stream(double now)
        {
            int n=0,cold=0,index=0;
            foreach(var g in snapshot)if(g.JustToggled){
                n++;
                if(g.CanStream)cold++;
            }
            urgent.Clear();background.Clear();
            bool hold=false, handoff=false, mass=false;
            foreach(var g in snapshot) {
                if(g.JustToggled)g.AssignSlot(index++,n,cold);
                if(!g.CanStream || !g.ValidOwner)continue;
                if(g.Urgent(now)) {
                    urgent.Add(g);
                    mass |= g.Crowded;
                }
                else if(g.HoldDetails(now))hold=true;
                else if(!g.CheckingMeter(now)){
                    background.Add(g);
                    handoff |= g.Waiting;
                }
            }
            bool hot=urgent.Count>0;
            bool busy=mass || urgent.Count>=StreamBudget.Crowd;
            var queue=hot?urgent:background;
            int batch=StreamBudget.BatchSize(busy,handoff && !hot,queue.Count);
            // After the outgoing power cut, use the rest of its lift for
            // the next lens. A blocked queue never accumulates credit.
            int rate=busy?StreamBudget.BusyRate:hot?StreamBudget.UrgentRate:
                handoff?Math.Max(Options.ModelNodesPerSecond,StreamBudget.HandoffRate):Options.ModelNodesPerSecond;
            int credits=bandwidth.Take(now,rate,batch);
            if(queue.Count==0 || (!hot && hold))return;
            int cursor=(hot?front:back)%queue.Count;
            int limit=Math.Min(credits,queue.Count*(StreamBudget.MaxNodesPerTick/batch));
            for(int i=0;i<limit;i++){
                var g=queue[cursor];
                cursor=(cursor+1)%queue.Count;
                try {
                    if(busy && !g.Urgent(now))continue;
                    if(!g.StreamBatch(batch) || !g.NeedsModel)refreshActive=true;
                }catch(Exception ex){
                    Logger.Warn("["+Variant.Name+"] Stream error: "+ex.Message);
                    Forget(g.Owner,true);
                }
            }
            if(hot)front=cursor;
            else back=cursor;
        }
        IEnumerator<float> Tick()
        {
            while (true) {
                yield return Timing.WaitForOneFrame;
                double now = Time.realtimeSinceStartup;
                StartDue(now);
                if (refreshActive) {
                    refreshActive = false;
                    snapshot.Clear();
                    foreach (var pair in devices)
                        if (!pair.Value.Stowed || pair.Value.NeedsModel) snapshot.Add(pair.Value);
                }
                if (snapshot.Count == 0) {
                    if(pending.Count==0)break;
                    continue;
                }
                Stream(now);
                foreach (var device in snapshot) {
                    try {
                        if(device.Stowed){
                            if(!device.ValidOwner)Forget(device.Owner,false);
                            else if(!device.NeedsModel)refreshActive=true;
                            continue;
                        }
                        if (!device.Update(now)) Forget(device.Owner, true);
                        else if (device.Stowed) refreshActive = true;
                    }
                    catch (Exception e) {
                        Forget(device.Owner, true);
                        Logger.Error("["+Variant.Name+"] Equipment reset: " + e);
                    }
                }
            }
            bandwidth.Reset();urgent.Clear();background.Clear();
            loop = null;
        }
    }

    [CommandHandler(typeof(ClientCommandHandler))]
    public sealed class NightCommand : ICommand
    {
        public string Command => Variant.Command;
        public string[] Aliases => new[] { Variant.Alias };
        public string Description => "佩戴或摘下夜视仪";
        public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
        {
            response = "用法 ."+Variant.Command;
            return args.Count == 0 && NightPlugin.Instance != null &&
                NightPlugin.Instance.TryUse(Player.Get(sender), out response);
        }
    }
}
