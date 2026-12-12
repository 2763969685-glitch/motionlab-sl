using System;
using LabApi.Events.Arguments.Scp049Events;
using LabApi.Events.Arguments.Scp0492Events;
using LabApi.Events.Arguments.Scp079Events;
using LabApi.Events.Arguments.Scp096Events;
using LabApi.Events.Arguments.Scp106Events;
using LabApi.Events.Arguments.Scp173Events;
using LabApi.Events.Arguments.Scp939Events;
using LabApi.Events.Arguments.Scp3114Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MotionLabSL.Core;
using PlayerRoles.PlayableScps.Scp096;

namespace MotionLabSL.Modules
{
    internal sealed class ScpAbilityEvents
    {
        private readonly Func<Player, PlayerMotionHost?> _getHost;

        public ScpAbilityEvents(Func<Player, PlayerMotionHost?> getHost) => _getHost = getHost;

        public void Enable()
        {
            Scp049Events.ResurrectedBody += OnResurrected;
            Scp049Events.UsedDoctorsCall += OnCall;
            Scp049Events.UsedSense += OnSense;
            Scp0492Events.StartedConsumingCorpse += OnConsuming;
            Scp0492Events.ConsumedCorpse += OnConsumed;
            Scp079Events.BlackedOutRoom += OnRoom;
            Scp079Events.BlackedOutZone += OnZone;
            Scp079Events.LeveledUp += OnLevel;
            Scp096Events.ChangedState += OnRage;
            Scp106Events.ChangedStalkMode += OnStalk;
            Scp106Events.UsedHunterAtlas += OnAtlas;
            Scp173Events.BreakneckSpeedChanged += OnSpeed;
            Scp173Events.Teleported += OnBlink;
            Scp939Events.Focused += OnFocus;
            Scp939Events.MimickedEnvironment += OnMimic;
            Scp3114Events.Disguised += OnDisguised;
            Scp3114Events.Revealed += OnRevealed;
        }

        public void Disable()
        {
            Scp049Events.ResurrectedBody -= OnResurrected;
            Scp049Events.UsedDoctorsCall -= OnCall;
            Scp049Events.UsedSense -= OnSense;
            Scp0492Events.StartedConsumingCorpse -= OnConsuming;
            Scp0492Events.ConsumedCorpse -= OnConsumed;
            Scp079Events.BlackedOutRoom -= OnRoom;
            Scp079Events.BlackedOutZone -= OnZone;
            Scp079Events.LeveledUp -= OnLevel;
            Scp096Events.ChangedState -= OnRage;
            Scp106Events.ChangedStalkMode -= OnStalk;
            Scp106Events.UsedHunterAtlas -= OnAtlas;
            Scp173Events.BreakneckSpeedChanged -= OnSpeed;
            Scp173Events.Teleported -= OnBlink;
            Scp939Events.Focused -= OnFocus;
            Scp939Events.MimickedEnvironment -= OnMimic;
            Scp3114Events.Disguised -= OnDisguised;
            Scp3114Events.Revealed -= OnRevealed;
        }

        private void Show(Player player, ScpSignal signal, string message, bool reverse = false)
        {
            var host = _getHost(player);
            if (host is null || host.Quality == MotionQuality.Off || host.Samsara.IsActive)
                return;
            host.ScpAbilities.Show(signal, message, reverse);
        }

        private void OnResurrected(Scp049ResurrectedBodyEventArgs ev) => Show(ev.Player, ScpSignal.Doctor, "复苏完成");
        private void OnCall(Scp049UsedDoctorsCallEventArgs ev) => Show(ev.Player, ScpSignal.Doctor, "召唤已发出");
        private void OnSense(Scp049UsedSenseEventArgs ev) => Show(ev.Player, ScpSignal.Doctor, "感知已启动");
        private void OnConsuming(Scp0492StartedConsumingCorpseEventArgs ev) => Show(ev.Player, ScpSignal.Revenant, "开始进食");
        private void OnConsumed(Scp0492ConsumedCorpseEventArgs ev) => Show(ev.Player, ScpSignal.Revenant, "进食完成");
        private void OnRoom(Scp079BlackedOutRoomEventArgs ev) => Show(ev.Player, ScpSignal.Terminal, "房间断电");
        private void OnZone(Scp079BlackedOutZoneEventArgs ev) => Show(ev.Player, ScpSignal.Terminal, "区域断电");
        private void OnLevel(Scp079LeveledUpEventArgs ev) => Show(ev.Player, ScpSignal.Terminal, "访问等级提升");

        private void OnRage(Scp096ChangedStateEventArgs ev)
        {
            string? message = ev.State switch
            {
                Scp096RageState.Docile => "恢复平静",
                Scp096RageState.Distressed => "情绪激化",
                Scp096RageState.Enraged => "进入狂暴",
                Scp096RageState.Calming => "狂暴消退",
                _ => null
            };
            if (message != null)
                Show(ev.Player, ScpSignal.Rage, message);
        }

        private void OnStalk(Scp106ChangedStalkModeEventArgs ev)
            => Show(ev.Player, ScpSignal.Stalk, ev.IsStalkActive ? "潜行开启" : "退出潜行", !ev.IsStalkActive);
        private void OnAtlas(Scp106UsedHunterAtlasEventArgs ev) => Show(ev.Player, ScpSignal.Stalk, "已使用猎手地图");
        private void OnSpeed(Scp173BreakneckSpeedChangedEventArgs ev)
            => Show(ev.Player, ScpSignal.Blink, ev.Active ? "加速开启" : "加速结束", !ev.Active);
        private void OnBlink(Scp173TeleportedEventArgs ev)
        {
            if (ev.IsAllowed)
                Show(ev.Player, ScpSignal.Blink, "瞬移完成");
        }
        private void OnFocus(Scp939FocusedEventArgs ev) => Show(ev.Player, ScpSignal.Echo, ev.FocusState ? "专注开启" : "专注结束");
        private void OnMimic(Scp939MimickedEnvironmentEventArgs ev) => Show(ev.Player, ScpSignal.Echo, "已模仿环境声");
        private void OnDisguised(Scp3114DisguisedEventArgs ev) => Show(ev.Player, ScpSignal.Mask, "伪装完成");
        private void OnRevealed(Scp3114RevealedEventArgs ev)
            => Show(ev.Player, ScpSignal.Mask, ev.Forced ? "伪装暴露" : "解除伪装", reverse: true);
    }
}
