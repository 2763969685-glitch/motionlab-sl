using System;
using System.Collections.Generic;
using System.Globalization;
using CommandSystem;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using Mirror;
using PlayerRoles.FirstPersonControl;
using UnityEngine;

namespace VioletGate
{
    public sealed class GatePlugin : Plugin
    {
        public override string Name { get { return "VioletGate"; } }
        public override string Author { get { return "Codex"; } }
        public override string Description { get { return "Animated violet portal surface for LabAPI."; } }
        public override Version Version { get { return new Version(1, 2, 0); } }
        public override Version RequiredApiVersion { get { return new Version(1, 1, 7); } }

        public override void Enable()
        {
            ServerEvents.RoundRestarted += Gate.Clear;
            ServerEvents.WaitingForPlayers += Gate.Clear;
        }

        public override void Disable()
        {
            ServerEvents.RoundRestarted -= Gate.Clear;
            ServerEvents.WaitingForPlayers -= Gate.Clear;
            Gate.Clear();
            Gate.ReleaseTemplate();
        }
    }

    [CommandHandler(typeof(RemoteAdminCommandHandler))]
    public sealed class PortalCommand : ICommand
    {
        public string Command { get { return "vportal"; } }
        public string[] Aliases { get { return new string[0]; } }
        public string Description { get { return "vportal [panel|off] 或 vportal light 0-80"; } }

        public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            if (!Misc.CheckPermission(sender, PlayerPermissions.FacilityManagement))
            {
                response = "需要 FacilityManagement 权限。";
                return false;
            }
            string mode = arguments.Count == 0 ? "" : arguments.Array[arguments.Offset].ToLowerInvariant();
            if (mode == "light" && arguments.Count == 2)
            {
                int intensity;
                if (!int.TryParse(arguments.Array[arguments.Offset + 1], NumberStyles.None,
                                  CultureInfo.InvariantCulture, out intensity) || intensity < 0 || intensity > 80)
                {
                    response = Description;
                    return false;
                }
                bool changed = Gate.SetLight(intensity);
                response = changed ? "光照强度已更新。" : "先执行 vportal 创建门面。";
                return changed;
            }
            if (arguments.Count > 1 || (mode != "" && mode != "panel" && mode != "off"))
            {
                response = Description;
                return false;
            }
            if (mode == "off")
            {
                Gate.Clear();
                response = "已移除传送门特效。";
                return true;
            }
            Player player = Player.Get(sender);
            if (player == null || player.IsHost || !(player.RoleBase is IFpcRole) || player.Camera == null)
            {
                response = "请用存活的第一人称角色在游戏内执行。";
                return false;
            }
            var rotation = Quaternion.Euler(0, player.Camera.eulerAngles.y, 0);
            var center = player.Position + rotation * Vector3.forward * 3f + Vector3.up * 0.4f;
            try
            {
                Gate.Show(center, rotation, mode != "panel", player);
                response = "已在前方 3 米生成紫色门面，仅视觉效果。用 vportal off 移除。";
                return true;
            }
            catch (Exception error)
            {
                Gate.Clear();
                response = "创建失败。" + error.Message;
                return false;
            }
        }
    }

    // Use Mirror's paired subscribe/unsubscribe helpers for our objects only.
    // This component must never register as the server's global interest manager.
    public sealed class GateAudience : CustomInterestManagement
    {
        protected override void OnEnable() { }

        public void SetVisible(NetworkConnectionToClient connection, AdminToy toy, bool show)
        {
            if (toy.IsDestroyed) return;
            var id = toy.Base.netIdentity;
            if (id.observers.ContainsKey(connection.connectionId) == show) return;
            if (show)
            {
                // The first subscriber gets a full spawn, including the current palette.
                if (id.observers.Count == 0) toy.Base.ClearAllDirtyBits();
                AddObserver(connection, id);
            }
            else RemoveObserver(connection, id);
        }
    }

    internal static class Gate
    {
        const float EnterRange = 28f, LeaveRange = 36f;
        // Each new observer receives a full text grid. Pace only that first snapshot.
        const double AdmissionInterval = 1.0 / 16.0;
        static readonly List<AdminToy> Toys = new List<AdminToy>(11);
        static CoroutineHandle? animation;
        static string frontTemplate;
        static Vector3 planeNormal;
        static PrimitiveObjectToy negativeCover, positiveCover;

        public static void ReleaseTemplate() { frontTemplate = null; }

        static void Spawn(AdminToy toy)
        {
            toy.Base.netIdentity.visible = Visibility.ForceHidden;
            toy.IsStatic = true;
            toy.Spawn();
        }

        static void SetGateVisible(GateAudience audience, NetworkConnectionToClient connection, bool show)
        {
            foreach (var toy in Toys)
                if (!ReferenceEquals(toy, negativeCover) && !ReferenceEquals(toy, positiveCover))
                    audience.SetVisible(connection, toy, show);
        }

        static void SetCover(GateAudience audience, NetworkConnectionToClient connection, float side)
        {
            // Leave the crossing clear, even for players approaching from the back.
            audience.SetVisible(connection, negativeCover, side > 1.15f);
            audience.SetVisible(connection, positiveCover, side < -1.15f);
        }

        static bool RefreshAudience(GateAudience audience, Vector3 center, NetworkIdentity face,
                                    Player opener = null)
        {
            // Re-select from live connections, so a pending player can move away, switch
            // spectated targets or disconnect without leaving a stale queue entry.
            NetworkConnectionToClient next = null;
            float best = float.PositiveInfinity, nextSide = 0f;
            int waiting = 0;
            // Use the concrete collection so its enumerator stays on the stack.
            foreach (var player in Player.Dictionary.Values)
            {
                if (player.IsHost || player.IsDummy) continue;
                var connection = player.ConnectionToClient;
                if (connection == null || !connection.isReady) continue;
                var viewer = player.CurrentlySpectating ?? player;
                bool visible = face.observers.ContainsKey(connection.connectionId);
                float range = visible ? LeaveRange : EnterRange;
                bool fpc = viewer.RoleBase is IFpcRole;
                var offset = fpc ? viewer.Position - center : Vector3.zero;
                float distance = offset.sqrMagnitude;
                if (!fpc || distance > range * range)
                {
                    if (visible)
                    {
                        SetGateVisible(audience, connection, false);
                        SetCover(audience, connection, 0f);
                    }
                    continue;
                }
                if (visible)
                {
                    SetCover(audience, connection, Vector3.Dot(offset, planeNormal));
                    continue;
                }
                waiting++;
                float rank = ReferenceEquals(player, opener) ? -1f : distance;
                if (rank >= best) continue;
                best = rank;
                next = connection;
                nextSide = Vector3.Dot(offset, planeNormal);
            }
            if (next != null)
            {
                SetGateVisible(audience, next, true);
                SetCover(audience, next, nextSide);
            }
            return waiting > 1;
        }

        public static void Clear()
        {
            if (animation.HasValue) Timing.KillCoroutines(animation.Value);
            animation = null;
            foreach (var toy in Toys)
                if (toy != null && !toy.IsDestroyed) toy.Destroy();
            Toys.Clear();
            negativeCover = positiveCover = null;
        }

        public static bool SetLight(int intensity)
        {
            bool changed = false;
            foreach (var toy in Toys)
            {
                var light = toy as LightSourceToy;
                if (light == null || light.IsDestroyed) continue;
                light.Intensity = intensity;
                changed = true;
            }
            return changed;
        }

        static PrimitiveObjectToy Block(Vector3 center, Quaternion rotation, Vector3 size, Color color)
        {
            var block = PrimitiveObjectToy.Create(center, rotation, size, null, false);
            Toys.Add(block);
            block.Type = PrimitiveType.Cube;
            block.Flags = AdminToys.PrimitiveFlags.Visible;
            block.Color = color;
            Spawn(block);
            return block;
        }

        static TextToy Face(Vector3 center, Quaternion rotation)
        {
            var scale = new Vector3(90f / PortalPattern.Width, 60.4f / PortalPattern.Height, 1f);
            var face = TextToy.Create(center, rotation, scale, null, false);
            Toys.Add(face);
            // Give the layout room and size the plane with the world transform.
            face.DisplaySize = new Vector2(100f, 100f);
            face.SyncInterval = 0.1f;
            if (frontTemplate == null) frontTemplate = PortalPattern.Format(false);
            face.TextFormat = frontTemplate;
            for (int k = 0; k < PortalPattern.Steps; k++)
                face.Arguments.Add(PortalPattern.ColorTag(k, 0));
            Spawn(face);
            return face;
        }

        public static void Show(Vector3 center, Quaternion rotation, bool frame, Player opener)
        {
            Clear();
            var normal = rotation * Vector3.forward;
            var right = rotation * Vector3.right;
            planeNormal = normal;
            var coverSize = new Vector3(2.20f, 2.7f, 0.012f);
            var coverColor = new Color(0.32f, 0.055f, 0.52f);
            negativeCover = Block(center - normal*0.018f, rotation, coverSize, coverColor);
            positiveCover = Block(center + normal*0.018f, rotation, coverSize, coverColor);
            if (frame)
            {
                var dark = new Color(0.18f, 0.07f, 0.30f);
                var violet = new Color(1.5f, 0.78f, 1.65f);
                foreach (int side in new[] { -1, 1 })
                {
                    Block(center + right * (1.21f * side), rotation, new Vector3(0.24f, 2.7f, 0.30f), dark);
                    Block(center + Vector3.up * (1.44f * side), rotation, new Vector3(2.66f, 0.2f, 0.30f), dark);
                    Block(center + right * (1.11f * side), rotation, new Vector3(0.05f, 2.7f, 0.32f), violet);
                }
            }
            var front = Face(center, rotation);
            // Illuminate each approach without per-tick light messages.
            foreach (int side in new[] { -1, 1 })
            {
                var glow = LightSourceToy.Create(center + normal * (0.7f * side), null, false);
                Toys.Add(glow);
                glow.Type = LightType.Point;
                glow.ShadowType = LightShadows.None;
                glow.Color = new Color(1f, 0.16f, 0.96f);
                glow.Intensity = 48f;
                glow.Range = 5.5f;
                Spawn(glow);
            }
            var audience = front.GameObject.AddComponent<GateAudience>();
            if (audience == null) throw new InvalidOperationException("Missing gate observer component.");
            bool pending = RefreshAudience(audience, center, front.Base.netIdentity, opener);
            animation = Timing.RunCoroutine(Animate(front, audience, center, pending));
        }

        static void Advance(SyncList<string> slots)
        {
            // One palette rotation, two SyncList deltas. Never resend the text grid.
            string first = slots[0];
            slots.RemoveAt(0);
            slots.Add(first);
        }

        // Drift by at most one frame under normal load. A hitch never releases a
        // backlog at once, and a long idle period never earns extra admissions.
        static double NextDeadline(double previous, double now, double interval)
        {
            return Math.Max(previous + interval, now + interval * 0.75);
        }

        static IEnumerator<float> Animate(TextToy front, GateAudience audience, Vector3 center, bool pending)
        {
            var identity = front.Base.netIdentity;
            double now = Time.realtimeSinceStartupAsDouble;
            double scan = now + (pending ? AdmissionInterval : 0.2);
            double paint = now + PortalPattern.FrameSeconds;
            while (true)
            {
                bool idle = identity.observers.Count == 0;
                double due = idle ? scan : Math.Min(scan, paint);
                yield return pending ? 0f : Timing.WaitForSeconds((float)Math.Max(0, due - now - 0.001));
                if (front.IsDestroyed || audience == null)
                {
                    animation = null;
                    Clear();
                    yield break;
                }
                now = Time.realtimeSinceStartupAsDouble;
                if (now + 0.001 >= scan)
                {
                    pending = RefreshAudience(audience, center, identity);
                    scan = pending ? NextDeadline(scan, now, AdmissionInterval)
                                   : now + (identity.observers.Count == 0 ? 0.5 : 0.2);
                }
                if (identity.observers.Count != 0 && now + 0.001 >= paint)
                {
                    Advance(front.Arguments);
                    paint = NextDeadline(paint, now, PortalPattern.FrameSeconds);
                }
            }
        }
    }
}
