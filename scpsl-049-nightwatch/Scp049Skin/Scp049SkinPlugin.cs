using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using PlayerRoles;
using UnityEngine;

namespace Scp049Skin
{
    public sealed class Scp049SkinPlugin : Plugin<Config>
    {
        private readonly List<Rig> rigs = new List<Rig>();
        private readonly Dictionary<int, HatStyle> hats = new Dictionary<int, HatStyle>();
        private CoroutineHandle loop;

        public override string Name { get { return "SCP-049 Skin"; } }
        public override string Description { get { return "原版 SCP-049 的窄版风衣，保留原版脸部和手套"; } }
        public override string Author { get { return "local"; } }
        public override Version Version { get { return new Version(1, 12, 1); } }
        public override Version RequiredApiVersion { get { return new Version(1, 1, 7); } }

        internal static Scp049SkinPlugin Instance { get; private set; }

        public override void Enable()
        {
            Instance = this;
            PlayerEvents.ChangedRole += OnRole;
            PlayerEvents.Left += OnLeft;
            ServerEvents.RoundRestarted += Clear;
            ServerEvents.WaitingForPlayers += Clear;
            loop = Timing.RunCoroutine(Tick(), Segment.Update);
            foreach (Player player in Player.List) AddRoleSkin(player);
        }

        public override void Disable()
        {
            Timing.KillCoroutines(loop);
            PlayerEvents.ChangedRole -= OnRole;
            PlayerEvents.Left -= OnLeft;
            ServerEvents.RoundRestarted -= Clear;
            ServerEvents.WaitingForPlayers -= Clear;
            Clear();
            Instance = null;
        }

        public string TogglePreview(Player player)
        {
            if (player.Role != RoleTypeId.Scp049 || !player.IsAlive)
                return "这件风衣按 SCP-049 的体型制作，请切换到 SCP-049 再试穿。";
            if (Find(player) != null)
            {
                Remove(player);
                return "已收起风衣。";
            }
            AddSkin(player);
            return "已穿上风衣。再输入一次收起。";
        }

        public string SetHat(Player player, bool hat)
        {
            return SetHat(player, hat ? HatStyle.Black : HatStyle.Hood);
        }

        public string SetHat(Player player, HatStyle hat)
        {
            hats[player.PlayerId] = hat;
            Rig existing = Find(player);
            string name = hat == HatStyle.Round ? "黑色圆帽" : hat == HatStyle.Black ? "黑色宽檐帽" : "兜帽";
            if (existing == null) return "下次穿风衣时使用" + name + "。";
            existing.Rebuild(hat);
            return "已换成" + name + "。";
        }

        private void OnRole(PlayerChangedRoleEventArgs ev)
        {
            Player player = ev.Player;
            if (player == null) return;
            Remove(player);
            AddRoleSkin(player);
        }

        private void AddRoleSkin(Player player)
        {
            if (Config.EnableForScp049 && player.Role == RoleTypeId.Scp049) AddSkin(player);
        }

        private void AddSkin(Player player)
        {
            HatStyle hat;
            if (!hats.TryGetValue(player.PlayerId, out hat)) hat = Config.StartWithHat ? HatStyle.Black : HatStyle.Hood;
            rigs.Add(new Rig(player, hat));
        }

        private void OnLeft(PlayerLeftEventArgs ev)
        {
            Remove(ev.Player);
            hats.Remove(ev.Player.PlayerId);
        }

        private void Clear()
        {
            for (int i = rigs.Count - 1; i >= 0; i--) rigs[i].Destroy();
            rigs.Clear();
        }

        private IEnumerator<float> Tick()
        {
            while (true)
            {
                float dt = Time.deltaTime;
                for (int i = rigs.Count - 1; i >= 0; i--)
                {
                    Rig rig = rigs[i];
                    Player player = rig.Player;
                    if (player == null || player.GameObject == null || !player.IsAlive || player.Role != RoleTypeId.Scp049)
                    {
                        rig.Destroy();
                        rigs.RemoveAt(i);
                        continue;
                    }
                    rig.Tick(dt);
                }
                yield return Timing.WaitForOneFrame;
            }
        }

        private Rig Find(Player player)
        {
            if (player == null) return null;
            for (int i = 0; i < rigs.Count; i++)
            {
                if (rigs[i].Player != null && rigs[i].Player.PlayerId == player.PlayerId) return rigs[i];
            }
            return null;
        }

        private void Remove(Player player)
        {
            if (player == null) return;
            for (int i = rigs.Count - 1; i >= 0; i--)
            {
                if (rigs[i].Player == null || rigs[i].Player.PlayerId != player.PlayerId) continue;
                rigs[i].Destroy();
                rigs.RemoveAt(i);
            }
        }
    }
}
