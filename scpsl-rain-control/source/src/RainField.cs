using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using MapGeneration;
using UnityEngine;

namespace RainControl;

internal sealed class RainField
{
    private readonly System.Random random = new();
    private readonly List<Vector3> areas = new();
    private readonly List<RainGroup> groups = new();
    private readonly HashSet<Player> listeners = new();
    private readonly HashSet<Player> greeted = new();
    private readonly RainAmbience ambience;
    private int cursor;
    private int stableAreas;
    private float nextScan, nextMove, lastMove, shrinkAt, strength;
    internal int Count => groups.Count;

    internal RainField() => ambience = new RainAmbience(listeners);

    internal void Update(float now, Intensity level, Config config, float remaining)
    {
        if (now >= nextScan)
        {
            FindAreas(level, config.ShowCaption);
            nextScan = now + 0.25f;
            // 两人在合并边界来回走动时，保留已有物件片刻，避免反复销毁并重建。
            if (areas.Count == 0 || areas.Count >= stableAreas)
            {
                stableAreas = areas.Count;
                shrinkAt = 0f;
            }
            else if (shrinkAt == 0f) shrinkAt = now + 0.9f;
            else if (now >= shrinkAt)
            {
                stableAreas = areas.Count;
                shrinkAt = 0f;
            }
        }

        if (areas.Count == 0)
        {
            if (groups.Count > 0) Trim(0);
            ambience.Update(now, 0f, 0f, 0f);
            return;
        }

        if (now < nextMove) return;
        const float interval = 1f / 30f;
        nextMove = now - nextMove >= interval ? now + interval : nextMove + interval;
        float dt = groups.Count == 0 ? 0f : now - lastMove;
        lastMove = now;

        strength = groups.Count == 0 ? (float)level
            : strength + ((float)level - strength) * (1f - (float)Math.Exp(-dt / 0.3f));
        int perArea = (int)Math.Round(strength * 4f);
        int limit = Math.Max(4, Math.Min(48, config.MaxGroups));
        int target = Math.Min(stableAreas * perArea, limit);
        // 定时结束前逐渐收疏雨线，手动停雨仍立即生效。
        if (remaining < 1.2f)
            target = Math.Max(1, (int)Math.Ceiling(target * remaining / 1.2f));
        Trim(target);

        // 两种不同周期的阵风。每组在高处重置时才改变倾角，避免雨线在眼前整片转动。
        float gust = (float)(0.68 * Math.Sin(now * 0.47) + 0.32 * Math.Sin(now * 1.13 + 1.9));
        float tilt = 1.1f + 1.6f * strength + gust * (1.3f + 0.6f * strength);
        float speed = (4f + 2.5f * strength) * (1f + 0.06f * gust);
        ambience.Update(now, strength, config.SoundVolume, remaining);

        // 只在雨丝落完后更换区域，移动中的玩家不会拖着整片雨横移。
        for (int i = 0; i < groups.Count; i++)
        {
            RainGroup group = groups[i];
            if (group.Advance(speed * dt))
                group.Recycle(NextArea(), random, config.CheckRoofs, tilt);
        }

        // 逐帧扩容，避免在一帧内生成数百个网络物件。
        if (groups.Count < target)
        {
            var group = new RainGroup();
            groups.Add(group); // 初始化中途失败时也会由 Clear 回收。
            group.Create(NextArea(), random, config.CheckRoofs, groups.Count, tilt);
        }
    }

    private readonly HashSet<Player> present = new();
    private void FindAreas(Intensity level, bool showCaption)
    {
        areas.Clear();
        listeners.Clear();
        present.Clear();
        // 1.1.7 的 ReadyList 在枚举前就会读取 Connection.GetType()。
        // 断线过渡期间先排除连接已清空的玩家，避免打断整场降雨。
        foreach (Player player in Player.List)
        {
            if (player.IsDestroyed || player.Connection == null) continue;
            present.Add(player);
            if (player.IsHost || !player.IsPlayer || !player.IsReady || !player.IsAlive || player.Zone != FacilityZone.Surface)
                continue;

            listeners.Add(player);
            if (showCaption && !greeted.Contains(player) && RainCaption.Show(player, level))
                greeted.Add(player);
            Vector3 position = player.Position;
            bool covered = false;
            foreach (Vector3 center in areas)
            {
                if ((center - position).sqrMagnitude > 36f) continue;
                covered = true;
                break;
            }
            if (!covered) areas.Add(position);
        }
        if (greeted.Count > 0)
            greeted.RemoveWhere(p => !present.Contains(p));
    }

    // 轮流向每个区域分配落雨，即使全服组数达到上限，远处的玩家也能轮到。
    private Vector3 NextArea()
    {
        if (cursor >= areas.Count) cursor = 0;
        return areas[cursor++];
    }

    private void Trim(int target)
    {
        while (groups.Count > target)
        {
            int last = groups.Count - 1;
            groups[last].Destroy();
            groups.RemoveAt(last);
        }
    }

    internal void Clear()
    {
        ambience.Clear();
        listeners.Clear();
        greeted.Clear();
        Trim(0);
        areas.Clear();
        cursor = stableAreas = 0;
        shrinkAt = strength = nextScan = nextMove = lastMove = 0;
    }
}
