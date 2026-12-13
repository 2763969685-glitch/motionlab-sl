using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using Mirror;
using NetworkManagerUtils.Dummies;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using RelativePositioning;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace TandemEntry;

// 每个增援波次共用一个场景和一个时钟。重叠的小波占用另一处观察点。
internal sealed partial class CaptainStage
{
    internal readonly int Slot;
    private readonly Vector3 Eye;
    private AudioBus? sound;
    private readonly List<AdminToy> scenery = new();
    private readonly List<AdminToy> cabin = new();
    private readonly List<ReferenceHub> hubs = new(4);
    private readonly List<Player> cast = new(4);
    private WaypointToy? waypoint;
    private bool closed, audioStarted, wrap, waveIntro;
    private float start, previous;
    private int shotFrame = -1, captionFrame = -1;

    internal CaptainStage(int slot)
    {
        Slot = slot;
        Eye = new Vector3(267f + (slot % 4) * 160f, 323f + (slot / 4) * 96f, -249f);
    }

    internal void AdmitPreview(Player viewer, bool hsm, bool clearNative = false) =>
        Add(new Seat(viewer, Eye, hsm, false, clearNative));

    private static bool Fits(Vector3 pos)
    {
        var encoded = new RelativePosition(pos);
        return encoded.WaypointId != 0 && !encoded.OutOfRange && (encoded.Position - pos).sqrMagnitude < .0001f;
    }

    private bool FitsStudio() => Fits(Eye - Vector3.up) && Fits(Eye) && Fits(Eye + new Vector3(-2, -1, 3)) &&
        Fits(Eye + new Vector3(2, -1, 12)) && Fits(Eye + new Vector3(0, -1, 20));

    internal void Begin()
    {
        if (!FitsStudio())
        {
            // 座位与演员的工作范围都要能被 SL 的相对坐标编码。失败时不移动操作者。
            waypoint = WaypointToy.Create(Eye + new Vector3(0, 0, 9), Quaternion.identity, Vector3.one, null, false);
            if (waypoint == null) throw new InvalidOperationException("无法创建摄影棚坐标原点。");
            waypoint.BoundsSize = new Vector3(24, 16, 36);
            waypoint.PriorityBias = 2f;
            waypoint.VisualizeBounds = false;
            waypoint.IsStatic = false;
            waypoint.Spawn();
            if (!FitsStudio()) throw new InvalidOperationException("摄影棚坐标不能可靠同步。");
        }
        BuildExterior();
        Exterior(0);
        previous = Time.realtimeSinceStartup;
        start = previous + 1.12f;
    }

    internal bool Advance(float now, Config settings, AudioBus audio, HashSet<Player> minimal)
    {
        if (closed || now - previous > 2f || (waypoint != null && waypoint.IsDestroyed)) return false;
        previous = now;
        float t = now - start;
        if (t >= Sequence.Duration) return false;
        int frame = (int)Math.Floor(t * 30);
        if (frame != shotFrame)
        {
            for (int i = seats.Count - 1; i >= 0; --i)
            {
                var seat = seats[i];
                try { if (seat.Stay()) continue; }
                catch (Exception ex) { Log.Warn("[TandemEntry] 观察席状态异常。" + ex.Message); }
                Leave(seat.Player, !seat.Player.IsDestroyed);
            }
        }
        if (Count == 0) return false;
        if (t < 0)
        {
            if (waveIntro && frame != shotFrame)
            {
                shotFrame = frame;
                if (frame % 3 == 0)
                {
                    canvas.Begin();
                    canvas.Text(960, 898, 29, "九尾狐增援    /    控制台输入 .fogin stop 可单独跳过", "DFEEFF", .96);
                    foreach (var seat in seats) Safe(() => seat.Display.Present(canvas));
                }
            }
            return true;
        }
        if (!audioStarted)
        {
            sound = audio;
            audioStarted = true;
            if (settings.VolumePercent > 0)
                foreach (var seat in seats)
                    audio.Join(seat.Player, start, Math.Min(100, settings.VolumePercent) / 100f);
        }
        if (frame != shotFrame)
        {
            shotFrame = frame;
            if (t < 3f) Exterior(t);
            else if (t < 18.36f)
            {
                if (cabin.Count == 0)
                {
                    // 在闭合的门板后准备演员，避免角色出生时出现在镜头中央。
                    BuildCabin();
                    aircraft.Position = Eye + new Vector3(0, -44, 0);
                }
                int requested = Math.Min(4, Math.Max(0, 1 + (int)Math.Floor((t - 3.12f) / .19f)));
                while (cast.Count < requested) SpawnCaptain(cast.Count);
                Interior(t);
            }
            else
            {
                if (!wrap)
                {
                    wrap = true;
                    RemoveCast();
                    Strike(cabin);
                }
                Exterior(t);
            }
        }
        int caption = (int)(t * Math.Max(8, Math.Min(12, settings.FramesPerSecond)));
        if (caption != captionFrame)
        {
            captionFrame = caption;
            Present(t, settings, minimal);
        }
        return Count != 0;
    }

    private void SpawnCaptain(int n)
    {
        var hub = DummyUtils.SpawnDummy("NTF   /   " + Sequence.CodeNames[n]);
        if (hub == null || !hub.IsDummy) throw new InvalidOperationException("服务器未能生成假人演员。");
        hubs.Add(hub);
        var actor = Player.Get(hub);
        if (actor == null || !actor.IsDummy)
            throw new InvalidOperationException("新建对象的假人身份未通过检查。");
        actor.SetRole(RoleTypeId.NtfCaptain, RoleChangeReason.RemoteAdmin, RoleSpawnFlags.None);
        if (actor.Role != RoleTypeId.NtfCaptain || actor.RoleBase is not IFpcRole)
            throw new InvalidOperationException("九尾狐指挥官角色不可用。");
        actor.IsGodModeEnabled = true;
        actor.IsSpectatable = false;
        actor.ClearInventory(true, true);
        actor.Gravity = Vector3.zero;
        cast.Add(actor);
    }

    private void RemoveCast()
    {
        // 严格回收本场景生成的 ReferenceHub，不调用 DestroyAllDummies。
        for (int i = hubs.Count - 1; i >= 0; i--)
        {
            var hub = hubs[i];
            if (hub == null || hub.gameObject == null) continue;
            try
            {
                var conn = hub.networkIdentity?.connectionToClient as DummyNetworkConnection;
                try { NetworkServer.Destroy(hub.gameObject); }
                catch (Exception ex)
                {
                    Log.Warn("[TandemEntry] 重试移除假人。" + ex.Message);
                    if (hub != null && hub.gameObject != null) NetworkServer.Destroy(hub.gameObject);
                }
                if (conn != null && NetworkServer.connections.TryGetValue(conn.connectionId, out var existing) &&
                    ReferenceEquals(existing, conn)) NetworkServer.RemoveConnection(conn.connectionId);
            }
            catch (Exception ex)
            {
                Log.Warn("[TandemEntry] 未能回收假人，请检查 RA 玩家列表。" + ex.Message);
            }
        }
        cast.Clear();
        hubs.Clear();
    }

    private static void Safe(Action action)
    {
        try { action(); }
        catch (Exception ex) { Log.Warn("[TandemEntry] 摄影棚清理遇到异常。" + ex.Message); }
    }

    // 仅用于可重复写入的快照值，避免临时错误让观众滞留在拍摄位置。
    private static void Restore(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Log.Warn("[TandemEntry] 重试恢复观察席。" + ex.Message);
            Safe(action);
        }
    }

    private static void Strike(List<AdminToy> toys)
    {
        for (int i = toys.Count - 1; i >= 0; i--)
        {
            var part = toys[i];
            if (part == null || part.IsDestroyed) continue;
            try { part.Destroy(); }
            catch (Exception ex)
            {
                Log.Warn("[TandemEntry] 重试移除舞台物件。" + ex.Message);
                Safe(() => { if (!part.IsDestroyed) part.Destroy(); });
            }
        }
        toys.Clear();
    }

    internal void Dispose()
    {
        if (closed) return;
        closed = true;
        while (seats.Count > 0) Leave(seats[seats.Count - 1].Player, true);
        Safe(RemoveCast);
        Safe(() => Strike(cabin));
        Safe(() => Strike(scenery));
        Safe(() => { if (waypoint != null && !waypoint.IsDestroyed) waypoint.Destroy(); });
    }
}
