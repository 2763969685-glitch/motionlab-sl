using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp079Events;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Events.Handlers;
using LabApi.Features;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using MotionLabSL.Api;
using MotionLabSL.Core;
using MotionLabSL.Modules;
using PlayerRoles;

namespace MotionLabSL
{
    /// <summary>
    /// MotionLabSL — 官方 LabAPI 1.1.7 物理微动效插件 &amp; 公共动效服务底座。
    /// 自动检测 HintServiceMeow（零冲突多插件共存）；未安装 HSM 时自动无缝降级为内置原生 TMP 合成器。
    /// </summary>
    public sealed class MotionLabPlugin : Plugin<Config>, IMotionService
    {
        public static MotionLabPlugin? Instance { get; private set; }

        public override string Name => "MotionLabSL";
        public override string Description => "LabAPI 物理微动效 HUD 引擎与公共插件接口（支持 HSM 自动对接与原生降级）。";
        public override string Author => "MotionLabSL";
        public override Version Version => new(1, 5, 0);
        public override Version RequiredApiVersion => LabApiProperties.CurrentVersion;

        public string ActiveBackendName => _hintBackend.BackendName;
        public event Action<Player, MotionQuality>? PlayerQualityChanged;

        private readonly Dictionary<string, PlayerMotionHost> _hosts = new();
        private IHintBackend _hintBackend = new NativeLabApiHintBackend();
        private CoroutineHandle _tickCoroutine;
        private float _statusSyncAccum;
        private ItemActionEvents? _itemActionEvents;
        private ScpAbilityEvents? _scpAbilityEvents;

        public override void Enable()
        {
            Instance = this;
            if (!Config.IsEnabled)
            {
                Logger.Info("[MotionLabSL] 配置中 IsEnabled=false，插件保持休眠。");
                return;
            }

            _hintBackend = CreateBestHintBackend();
            if (Config.EnableScpAbilityHud)
            {
                _scpAbilityEvents = new ScpAbilityEvents(GetHost);
                _scpAbilityEvents.Enable();
            }

            if (Config.EnableItemActionHud)
            {
                _itemActionEvents = new ItemActionEvents(player =>
                {
                    var host = GetHost(player);
                    return host is not null && host.Quality != MotionQuality.Off ? host : null;
                });
                _itemActionEvents.Enable();
            }

            PlayerEvents.Joined += OnPlayerJoined;
            PlayerEvents.Left += OnPlayerLeft;
            PlayerEvents.ChangedRole += OnPlayerChangedRole;
            PlayerEvents.Hurt += OnPlayerHurt;
            PlayerEvents.Death += OnPlayerDeath;
            PlayerEvents.InteractedDoor += OnPlayerInteractedDoor;

            ServerEvents.RoundStarted += OnRoundStarted;
            ServerEvents.RoundRestarted += OnRoundRestarted;
            ServerEvents.WaveRespawned += OnWaveRespawned;
            ServerEvents.LczDecontaminationStarting += OnLczDecontaminationStarting;

            WarheadEvents.Started += OnWarheadStarted;
            WarheadEvents.Stopped += OnWarheadStopped;
            WarheadEvents.Detonated += OnWarheadDetonated;

            Scp079Events.BlackedOutRoom += OnScp079BlackedOutRoom;
            Scp079Events.BlackedOutZone += OnScp079BlackedOutZone;

            foreach (Player player in Player.ReadyList)
                EnsureHost(player);

            _tickCoroutine = Timing.RunCoroutine(TickLoop());
            Logger.Info($"[MotionLabSL] v{Version} 已启用（渲染后端：{_hintBackend.BackendName}，上限 {Config.MaxFps} Hz）。");
        }

        public override void Disable()
        {
            _scpAbilityEvents?.Disable();
            _scpAbilityEvents = null;
            _itemActionEvents?.Disable();
            _itemActionEvents = null;
            if (_tickCoroutine.IsRunning)
                Timing.KillCoroutines(_tickCoroutine);

            PlayerEvents.Joined -= OnPlayerJoined;
            PlayerEvents.Left -= OnPlayerLeft;
            PlayerEvents.ChangedRole -= OnPlayerChangedRole;
            PlayerEvents.Hurt -= OnPlayerHurt;
            PlayerEvents.Death -= OnPlayerDeath;
            PlayerEvents.InteractedDoor -= OnPlayerInteractedDoor;

            ServerEvents.RoundStarted -= OnRoundStarted;
            ServerEvents.RoundRestarted -= OnRoundRestarted;
            ServerEvents.WaveRespawned -= OnWaveRespawned;
            ServerEvents.LczDecontaminationStarting -= OnLczDecontaminationStarting;

            WarheadEvents.Started -= OnWarheadStarted;
            WarheadEvents.Stopped -= OnWarheadStopped;
            WarheadEvents.Detonated -= OnWarheadDetonated;

            Scp079Events.BlackedOutRoom -= OnScp079BlackedOutRoom;
            Scp079Events.BlackedOutZone -= OnScp079BlackedOutZone;

            foreach (Player player in Player.ReadyList)
                _hintBackend.Clear(player);

            _hosts.Clear();
            Instance = null;
            Logger.Info("[MotionLabSL] 已卸载。");
        }

        private static IHintBackend CreateBestHintBackend()
        {
#if HAS_HSM
            bool hasHsm = AppDomain.CurrentDomain
                .GetAssemblies()
                .Any(a => a.GetName().Name?.StartsWith("HintServiceMeow", StringComparison.OrdinalIgnoreCase) == true);

            if (hasHsm)
            {
                try
                {
                    return CreateHsmBackendNoInline();
                }
                catch (Exception ex)
                {
                    Logger.Warn($"[MotionLabSL] 检测到 HintServiceMeow 但初始化失败，已自动降级为原生合成器：{ex.Message}");
                }
            }
#endif
            return new NativeLabApiHintBackend();
        }

#if HAS_HSM
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IHintBackend CreateHsmBackendNoInline() => new HintServiceMeowBackend();
#endif

        // ==================== IMotionService 对外插件接口实现 ====================

        public PlayerMotionHost? GetHost(Player? player)
        {
            if (player is null || player.IsNpc || string.IsNullOrEmpty(player.UserId))
                return null;
            return _hosts.TryGetValue(player.UserId, out var host) ? host : null;
        }

        public void PushIsland(Player player, IslandState style, string title, string subtitle = "", float durationSeconds = 3.2f)
            => EnsureHost(player)?.Island.PushEvent(style, title, subtitle, durationSeconds);

        public void BroadcastIsland(IslandState style, string title, string subtitle = "", float durationSeconds = 3.2f)
        {
            foreach (var host in _hosts.Values)
                host.Island.PushEvent(style, title, subtitle, durationSeconds);
        }

        public void ShowScanFeedback(Player player, bool success, string label)
            => EnsureHost(player)?.KeycardScan.Trigger(success, label);

        public void ShowRoleBriefing(Player player, string title, string accentHex, string[] objectives, string briefing = "")
            => EnsureHost(player)?.RoleReveal.Trigger(title, accentHex, objectives ?? Array.Empty<string>(), briefing ?? string.Empty);

        public void ShowToast(Player player, string message, string accentHex = "#38BDF8", float durationSeconds = 2.6f)
            => EnsureHost(player)?.ToastDeck.Push(message, accentHex, durationSeconds);

        public void BroadcastToast(string message, string accentHex = "#38BDF8", float durationSeconds = 2.6f)
        {
            foreach (var host in _hosts.Values)
                host.ToastDeck.Push(message, accentHex, durationSeconds);
        }

        public void ShowProgress(Player player, string id, string label, float progress01, string fillHex = "#38BDF8", float autoHideSeconds = 1.0f)
            => EnsureHost(player)?.Progress.SetProgress(id, label, progress01, fillHex, autoHideSeconds);

        public void ClearProgress(Player player, string? id = null)
            => GetHost(player)?.Progress.Clear(id);

        public void TriggerVitalsShake(Player player)
        {
            var host = GetHost(player);
            if (host is null || !player.IsAlive) return;
            host.Vitals.SyncVitals(player.Health, player.MaxHealth, player.ArtificialHealth, triggerDamageShake: true);
        }

        public MotionQuality GetPlayerQuality(Player player)
            => GetHost(player)?.Quality ?? Config.DefaultQuality;

        public void SetPlayerQuality(Player player, MotionQuality quality)
        {
            var host = EnsureHost(player);
            if (host is null) return;
            host.SetQuality(quality);
            PlayerQualityChanged?.Invoke(player, quality);
        }

        public bool RegisterCustomWidget(Player player, IMotionWidget widget)
            => EnsureHost(player)?.RegisterCustomWidget(widget) ?? false;

        public bool UnregisterCustomWidget(Player player, string slotId)
            => GetHost(player)?.UnregisterCustomWidget(slotId) ?? false;

        public void StartSamsaraCinematic(Player player, SamsaraStage startStage = SamsaraStage.Assembly, string codename = "IRANTU", int iteration = 43)
            => EnsureHost(player)?.Samsara.StartAuto(startStage, codename, iteration);

        public void SyncSamsaraFrame(Player player, SamsaraStage stage, float stageSeconds, float customMetric01 = -1f, string? codename = null, int iteration = 0)
            => EnsureHost(player)?.Samsara.SyncExternal(stage, stageSeconds, customMetric01, codename, iteration);

        public void StopSamsaraCinematic(Player player)
            => GetHost(player)?.Samsara.Stop();

        // ==================== 自适应帧率协程 ====================

        private float GetAdaptiveInterval()
        {
            int count = Server.PlayerCount;
            int fps = Config.MaxFps;
            if (count > Config.HighLoadPlayers) fps = Math.Min(fps, 6);
            else if (count > Config.MediumLoadPlayers) fps = Math.Min(fps, 8);
            return 1f / Math.Max(4, fps);
        }

        private IEnumerator<float> TickLoop()
        {
            while (true)
            {
                float dt = GetAdaptiveInterval();
                _statusSyncAccum += dt;

                if (_statusSyncAccum >= 1.0f)
                {
                    _statusSyncAccum = 0f;
                    SyncCompactStatusAndVitals();
                }

                foreach (var host in _hosts.Values)
                {
                    try
                    {
                        host.Tick(dt);
                    }
                    catch (Exception ex)
                    {
                        if (Config.Debug)
                            Logger.Warn($"[MotionLabSL] Tick 异常: {ex.Message}");
                    }
                }

                yield return Timing.WaitForSeconds(dt);
            }
        }

        private void SyncCompactStatusAndVitals()
        {
            int aliveCount = Player.ReadyList.Count(p => !p.IsNpc && p.IsAlive);
            string compact;

            if (!Round.IsRoundInProgress)
            {
                compact = $"等待开局  |  在线 {Server.PlayerCount}";
            }
            else if (Warhead.IsDetonationInProgress)
            {
                compact = $"[核弹] 倒计时 {Warhead.DetonationTime:00}s  |  存活 {aliveCount}";
            }
            else
            {
                TimeSpan dur = Round.Duration;
                compact = $"{(int)dur.TotalMinutes:00}:{dur.Seconds:00}  |  存活 {aliveCount}";
            }

            foreach (Player player in Player.ReadyList)
            {
                var host = GetHost(player);
                if (host is null) continue;

                host.Island.CompactStatus = compact;
                host.Vitals.SetVisible(player.IsAlive);
                if (player.IsAlive)
                {
                    host.Vitals.SyncVitals(player.Health, player.MaxHealth, player.ArtificialHealth, triggerDamageShake: false);
                }
            }
        }

        internal PlayerMotionHost? EnsureHost(Player? player)
        {
            if (player is null || player.IsNpc || string.IsNullOrEmpty(player.UserId))
                return null;

            if (!_hosts.TryGetValue(player.UserId, out var host))
            {
                host = new PlayerMotionHost(player, _hintBackend, Config);
                _hosts[player.UserId] = host;
            }
            return host;
        }

        // ==================== LabAPI 事件桥接 ====================

        private void OnPlayerJoined(PlayerJoinedEventArgs ev)
        {
            var host = EnsureHost(ev.Player);
            host?.Island.PushEvent(
                IslandState.Reinforcement,
                "欢迎接入 Site-02 动效终端",
                "控制台输入 .motion 可切换动效档位",
                3.6f);
        }

        private void OnPlayerLeft(PlayerLeftEventArgs ev)
        {
            if (ev.Player is null || string.IsNullOrEmpty(ev.Player.UserId))
                return;

            if (_hosts.TryGetValue(ev.Player.UserId, out var host))
            {
                host.ClearDisplay();
                _hosts.Remove(ev.Player.UserId);
            }
        }

        private void OnPlayerChangedRole(PlayerChangedRoleEventArgs ev)
        {
            var host = EnsureHost(ev.Player);
            if (host is null) return;

            RoleTypeId role = ev.NewRole.RoleTypeId;
            bool isAliveRole = role is not RoleTypeId.Spectator and not RoleTypeId.Overwatch and not RoleTypeId.None and not RoleTypeId.Filmmaker;

            host.ChaosEntry.Stop();
            host.FactionEntry.Stop();
            host.ScpAbilities.Stop();
            host.ResetItemHud();
            host.RoleReveal.Stop();
            host.Vitals.SetVisible(isAliveRole);
            if (isAliveRole)
            {
                host.Vitals.Snap(ev.Player.Health, ev.Player.MaxHealth, ev.Player.ArtificialHealth);
                if (Config.EnableChaosEntry && host.Quality != MotionQuality.Off &&
                    role is (RoleTypeId.ChaosConscript or RoleTypeId.ChaosMarauder or RoleTypeId.ChaosRepressor or RoleTypeId.ChaosRifleman))
                {
                    host.ChaosEntry.Start(role);
                }
                else if (Config.EnableRoleReveal &&
                    (!Config.EnableFactionEntrances || host.Quality == MotionQuality.Off || !host.FactionEntry.StartForRole(role)))
                {
                    (string title, string hex, string[] objs, string brief) = GetRolePreset(role);
                    host.RoleReveal.Trigger(title, hex, objs, brief);
                }
            }
        }

        private void OnPlayerHurt(PlayerHurtEventArgs ev)
        {
            var host = GetHost(ev.Player);
            if (host is null || !ev.Player.IsAlive) return;

            host.Vitals.SyncVitals(ev.Player.Health, ev.Player.MaxHealth, ev.Player.ArtificialHealth, triggerDamageShake: true);
        }

        private void OnPlayerDeath(PlayerDeathEventArgs ev)
        {
            var victimHost = GetHost(ev.Player);
            victimHost?.Vitals.SetVisible(false);
            victimHost?.ChaosEntry.Stop();
            victimHost?.FactionEntry.Stop();
            victimHost?.ScpAbilities.Stop();
            victimHost?.ResetItemHud();

            if (ev.Attacker is not null && ev.Attacker != ev.Player)
            {
                PushIsland(
                    ev.Attacker,
                    IslandState.KillConfirmed,
                    $"[OK] 目标已清除 · {ev.Player.Nickname}",
                    $"原身份：{GetRoleShortName(ev.OldRole)}",
                    2.4f);
            }
        }

        private void OnPlayerInteractedDoor(PlayerInteractedDoorEventArgs ev)
        {
            if (!Config.EnableKeycardScan || ev.Player is null) return;

            var host = GetHost(ev.Player);
            if (host is null) return;

            string doorLabel = ev.Door.DoorName.ToString();
            if (!ev.CanOpen)
            {
                host.KeycardScan.Trigger(granted: false, $"{doorLabel} · 需要更高权限");
            }
            else if (doorLabel.Contains("Gate") || doorLabel.Contains("Checkpoint") || doorLabel.Contains("Nuke") || doorLabel.Contains("Armory") || doorLabel.Contains("Intercom"))
            {
                host.KeycardScan.Trigger(granted: true, doorLabel);
            }
        }

        private void OnRoundStarted()
            => BroadcastIsland(IslandState.Reinforcement, "收容失效演习开始", "所有部门立即进入战备状态", 3.2f);

        private void OnRoundRestarted()
        {
            foreach (var host in _hosts.Values)
            {
                host.Vitals.SetVisible(false);
                host.ChaosEntry.Stop();
                host.FactionEntry.Stop();
                host.ScpAbilities.Stop();
                host.ResetItemHud();
                host.Dashboard.Stop();
            }
        }

        private void OnWaveRespawned(WaveRespawnedEventArgs ev)
        {
            Team team = ev.Players.Count > 0 ? ev.Players[0].Team : Team.FoundationForces;
            if (team == Team.ChaosInsurgency)
                BroadcastIsland(IslandState.KillConfirmed, "混沌分裂者已渗透设施", $"增援人数：{ev.Players.Count} 名", 3.8f);
            else
                BroadcastIsland(IslandState.Reinforcement, "九尾狐特遣队 · Epsilon-11 已抵达", $"增援人数：{ev.Players.Count} 名", 3.8f);
        }

        private void OnLczDecontaminationStarting(LczDecontaminationStartingEventArgs ev)
            => BroadcastIsland(IslandState.WarheadAlert, "[!] 轻收容区净化程序启动", "请所有人员立即撤离轻收容区", 4.0f);

        private void OnWarheadStarted(WarheadStartedEventArgs ev)
            => BroadcastIsland(IslandState.WarheadAlert, "[!] ALPHA 核弹引爆程序已激活", "立即前往地表避难区撤离", 4.5f);

        private void OnWarheadStopped(WarheadStoppedEventArgs ev)
            => BroadcastIsland(IslandState.Reinforcement, "[OK] 核弹引爆程序已中止", "设施恢复常规警戒状态", 3.0f);

        private void OnWarheadDetonated(WarheadDetonatedEventArgs ev)
            => BroadcastIsland(IslandState.WarheadAlert, "[核弹] ALPHA 核弹已引爆", "地下设施已彻底净化", 4.5f);

        private void OnScp079BlackedOutRoom(Scp079BlackedOutRoomEventArgs ev)
        {
            foreach (Player p in Player.ReadyList)
            {
                if (p.IsAlive && p.Room == ev.Room)
                    PushIsland(p, IslandState.Scp079Breach, "079 ACCESS OVERRIDE", "当前区域电力已被 SCP-079 切断", 2.8f);
            }
        }

        private void OnScp079BlackedOutZone(Scp079BlackedOutZoneEventArgs ev)
            => BroadcastIsland(IslandState.Scp079Breach, "079 ZONE BLACKOUT", $"{ev.Zone} 区域陷入全面断电", 3.4f);

        // ==================== 阵营中文简报预设 ====================

        private static string GetRoleShortName(RoleTypeId role) => role switch
        {
            RoleTypeId.ClassD => "D级人员",
            RoleTypeId.Scientist => "科学家",
            RoleTypeId.FacilityGuard => "设施警卫",
            RoleTypeId.NtfCaptain => "九尾狐指挥官",
            RoleTypeId.NtfSergeant => "九尾狐中士",
            RoleTypeId.NtfPrivate => "九尾狐列兵",
            RoleTypeId.NtfSpecialist => "九尾狐收容专家",
            RoleTypeId.ChaosConscript or RoleTypeId.ChaosMarauder or RoleTypeId.ChaosRepressor or RoleTypeId.ChaosRifleman => "混沌分裂者",
            _ => role.ToString()
        };

        private static (string Title, string Hex, string[] Objectives, string Brief) GetRolePreset(RoleTypeId role)
        {
            return role switch
            {
                RoleTypeId.ClassD => (
                    "D级人员 [CLASS-D]", "#F59E0B",
                    new[] { "搜寻门禁卡并升级权限", "避开安保与 SCP 实体，逃离至地表" },
                    "机密频道 // 记住，混沌分裂者是你的盟友。"),
                RoleTypeId.Scientist => (
                    "基金会科学家 [SCIENTIST]", "#FDE047",
                    new[] { "利用门禁卡快速撤离轻收容区", "配合设施警卫与九尾狐安全逃生" },
                    "CASSIE // 优先保障高价值研究数据安全。"),
                RoleTypeId.FacilityGuard => (
                    "设施安保警卫 [GUARD]", "#94A3B8",
                    new[] { "深入轻收容区护送科学家撤离", "拦截武装 D级人员并侦查异常动向" },
                    "CASSIE // 增援特遣队正在赶来。"),
                RoleTypeId.NtfCaptain or RoleTypeId.NtfSergeant or RoleTypeId.NtfPrivate or RoleTypeId.NtfSpecialist => (
                    $"{GetRoleShortName(role)} [NTF-E11]", "#38BDF8",
                    new[] { "护送所有设施科学家撤离至地表", "收容或清除设施内全部异常实体" },
                    "CASSIE // 加密战术链路已接通，祝行动顺利。"),
                RoleTypeId.ChaosConscript or RoleTypeId.ChaosMarauder or RoleTypeId.ChaosRepressor or RoleTypeId.ChaosRifleman => (
                    "混沌分裂者 [CHAOS]", "#10B981",
                    new[] { "营救并护送 D级人员逃离设施", "瓦解九尾狐特遣队与基金会防线" },
                    "加密电台 // 基金会控制已崩溃，自由行动。"),
                _ => (
                    $"异常实体 [{role}]", "#F43F5E",
                    new[] { "阻止人类阵营逃离设施", "与其他 SCP 协同掌控关键通道" },
                    "收容警报 // 设施封锁失效，狩猎开始。")
            };
        }
    }
}
