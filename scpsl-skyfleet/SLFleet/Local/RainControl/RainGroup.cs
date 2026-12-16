using System;
using Logger = LabApi.Features.Console.Logger;
using LabApi.Features.Wrappers;
using Mirror;
using UnityEngine;
using PrimitiveFlags = AdminToys.PrimitiveFlags;
#if SL15
using PrimitiveType = AdminToys.PrimitiveToyType;
#endif
using Random = System.Random;

namespace RainControl;

// 每组只同步一个移动父物件。雨丝的本地坐标、尺寸和颜色在创建后保持不变。
internal sealed class RainGroup
{
    private const int DropCount = 12;
    private const float Top = 5.4f, Travel = 8.4f;
    private static readonly int RoofMask = LayerMask.GetMask("Default", "Door", "Glass");
    private readonly PrimitiveObjectToy[] drops = new PrimitiveObjectToy[DropCount];
    private readonly Vector3[] offsets = new Vector3[DropCount];
    private PrimitiveObjectToy root = null!;
    private Vector3 center;
    private float distance, speedFactor, drift, reach;

    private SeatStream? stream;
    internal NetworkConnectionToClient? Owner=>stream?.Peer;
    internal void Flush()=>stream?.Flush();
    internal float LastMove;

    internal void Create(Vector3 area, Random random, bool checkRoofs, int index, float tilt,NetworkConnectionToClient? owner=null)
    {
        if(owner!=null)stream=new SeatStream(owner);
        distance = (index * 0.618034f % 1f) * Travel;
        speedFactor = 0.91f + Next(random) * 0.18f;
        Quaternion angleOfFall = SetTrajectory(area, random, tilt);
        root = PrimitiveObjectToy.Create(Position(), angleOfFall, Vector3.one, null, false)
            ?? throw new InvalidOperationException("Could not create rain group");
        root.Type = PrimitiveType.Cube;
        root.Flags = PrimitiveFlags.None;
        root.IsStatic = false;
        root.SyncInterval = 0f;
        // 瞬移回高处时不能插值，否则玩家会看到雨丝倒飞。
        root.MovementSmoothing = 0;
        SpawnVerified(root);

        double angle = Next(random) * Math.PI * 2;
        for (int i = 0; i < DropCount; i++)
        {
            // 分散到同心圆环，错开高度和长度，留出不同的景深。
            angle += 2.39996323 + Next(random) * 0.35;
            float radius = 7.5f * (float)Math.Sqrt((i + 0.25f + Next(random) * 0.75f) / DropCount);
            offsets[i] = new Vector3((float)Math.Cos(angle) * radius, Next(random) * 3.6f - 1.8f,
                (float)Math.Sin(angle) * radius);
            // 近处是短而清晰的银线，远处的蓝灰雨幕更细淡。偶尔留一线暖色反光。
            float depth = radius / 7.5f;
            float width = 0.0135f + 0.012f * depth + 0.004f * Next(random);
            float length = (0.21f + 0.20f * depth + 0.31f * Next(random)) * speedFactor;
            var size = new Vector3(width, length, width);
            var drop = PrimitiveObjectToy.Create(offsets[i], Quaternion.identity,
                size, root.Transform, false) ?? throw new InvalidOperationException("Could not create raindrop");
            drops[i] = drop;
#if SL15
            drop.Transform.SetLocalPositionAndRotation(offsets[i],Quaternion.identity);
#endif
            drop.Type = PrimitiveType.Cube;
            drop.Flags = Visibility(i, checkRoofs);
            byte alpha = (byte)(153f - 68f * depth + random.Next(-18, 26));
            drop.Color = random.Next(0, 16) == 0
                ? new Color32(209, 202, 185, alpha)
                : new Color32((byte)(202 - 58 * depth), (byte)(219 - 45 * depth),
                    (byte)(228 - 32 * depth), alpha);
            drop.IsStatic = true;
            drop.MovementSmoothing = 0;
            SpawnVerified(drop);
        }
    }

    internal bool Advance(float meters)
    {
        distance += meters * speedFactor;
        if (distance >= Travel)
        {
            distance %= Travel;
            return true;
        }
        root.Position = Position();
        return false;
    }

    internal void Recycle(Vector3 area, Random random, bool checkRoofs, float tilt)
    {
        root.Rotation = SetTrajectory(area, random, tilt);
        for (int i = 0; i < drops.Length; i++)
        {
            var flags = Visibility(i, checkRoofs);
            if (drops[i].Flags != flags) drops[i].Flags = flags;
        }
        root.Position = Position();
    }

    private static float Next(Random random) => (float)random.NextDouble();

    private Quaternion SetTrajectory(Vector3 area, Random random, float tilt)
    {
        center = area + new Vector3(Next(random) * 3f - 1.5f, 0f, Next(random) * 3f - 1.5f);
        float degrees = tilt + Next(random) * 1.1f - 0.55f;
        double radians = degrees * Math.PI / 180;
        drift = (float)Math.Tan(radians);
        reach = (float)(1 / Math.Cos(radians));
        return Quaternion.Euler(0f, 0f, degrees);
    }

    private Vector3 Position()
    {
        float y = Top - distance;
        return center + new Vector3(-drift * y, y, 0f);
    }

    private PrimitiveFlags Visibility(int i, bool checkRoofs)
    {
        if (!checkRoofs) return PrimitiveFlags.Visible;

        // 以玩家所在高度近似雨线的落点，忽略触发器。只在重用时检测一次。
        Vector3 offset = offsets[i];
        Vector3 origin = center + new Vector3(offset.x * reach, 0f, offset.z);
        return Physics.Raycast(origin, Vector3.up, 12f, RoofMask, QueryTriggerInteraction.Ignore)
            ? PrimitiveFlags.None : PrimitiveFlags.Visible;
    }

    internal void Destroy()
    {
        // 先清理子物件，兼顾生成中途失败和回合切换时已被游戏销毁的情况。
        foreach (var drop in drops) Remove(drop);
        Remove(root);
    }

    private static bool Live(PrimitiveObjectToy toy)
    {
        if (toy.IsDestroyed) return false;
        var obj = toy.Base;
        uint id = obj.netId;
        return id != 0 && NetworkServer.spawned.TryGetValue(id, out var identity) &&
            ReferenceEquals(identity, obj.netIdentity);
    }

    private void SpawnVerified(PrimitiveObjectToy toy)
    {
        if(stream==null)toy.Spawn();else stream.Spawn(toy);
        if (!Live(toy)) throw new InvalidOperationException("雨丝物件未成功入网。");
    }

    private static void Remove(PrimitiveObjectToy? toy)
    {
        try
        {
            if (toy == null || toy.IsDestroyed) return;
            if (Live(toy)) toy.Destroy();
            else UnityEngine.Object.Destroy(toy.GameObject);
        }
        catch (Exception error)
        {
            Logger.Warn("[RainControl] 回收雨丝时遇到异常：" + error.Message);
        }
    }
}
