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
    private readonly List<Mirror.NetworkConnectionToClient> areaOwners=new();
    private readonly Dictionary<Mirror.NetworkConnectionToClient,int> privateCounts=new();
    internal bool PrivateSeats;
    private float seatSpeed,seatTilt;
    private bool checkSeatRoofs;
    // Use the cockpit's existing update instead of a second outbound cadence.
    internal void MoveFor(Mirror.NetworkConnectionToClient peer,float now)
    {
        if(!PrivateSeats)return;
        int area=areaOwners.IndexOf(peer);
        if(area<0)return;
        foreach(var group in groups){
            if(group.Owner!=peer)continue;
            float elapsed=Math.Min(.2f,Math.Max(0,now-group.LastMove));
            group.LastMove=now;
            if(group.Advance(seatSpeed*elapsed))
                group.Recycle(areas[area],random,checkSeatRoofs,seatTilt);
        }
    }
    private readonly HashSet<Player> listeners = new();
    private readonly HashSet<Player> greeted = new();
    private readonly RainAmbience ambience;
    private int cursor;
    private int stableAreas;
    private float nextScan, nextMove, lastMove, shrinkAt, strength;
    internal int Count => groups.Count;
    internal Func<Player,bool>? Participant;
    internal Vector3? TestArea;

    internal RainField() => ambience = new RainAmbience(listeners);

    internal void Update(float now, Intensity level, Config config, float remaining)
    {
        if (now >= nextScan)
        {
            FindAreas(level, config.ShowCaption);
            if(PrivateSeats){
                for(int i=groups.Count-1;i>=0;i--){
                    var owner=groups[i].Owner;
                    if(owner==null||!areaOwners.Contains(owner)){
                        groups[i].Destroy();groups.RemoveAt(i);
                    }
                }
            }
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

        if(PrivateSeats)foreach(var g in groups)g.Flush();
        if (now < nextMove) return;
        float interval = Participant==null ? 1f/30f : 1f/20f;
        nextMove = now - nextMove >= interval ? now + interval : nextMove + interval;
        float dt = groups.Count == 0 ? 0f : now - lastMove;
        lastMove = now;

        strength = groups.Count == 0 ? (float)level
            : strength + ((float)level - strength) * (1f - (float)Math.Exp(-dt / 0.3f));
        int perArea = (int)Math.Round(strength * (Participant==null ? 4f : 3f));
        int limit = Math.Max(4, Math.Min(48, config.MaxGroups));
        // Every separate cockpit gets at least one local rain group.
        if (Participant!=null) limit=Math.Max(limit,areas.Count);
        int target = Math.Min(stableAreas * perArea, limit);
        // 定时结束前逐渐收疏雨线，手动停雨仍立即生效。
        if (remaining < 1.2f)
            target = Math.Max(1, (int)Math.Ceiling(target * remaining / 1.2f));
        if(PrivateSeats){
            // A group never changes recipients. Keep a fair share per connection
            // when the number of pilots changes, even if the budget is full.
            privateCounts.Clear();
            for(int i=0;i<groups.Count;i++){
                var owner=groups[i].Owner!;
                int k=areaOwners.IndexOf(owner);
                privateCounts.TryGetValue(owner,out int n);
                if(k<0||n>=Quota(k,target)){
                    groups[i].Destroy();groups.RemoveAt(i--);
                }else privateCounts[owner]=n+1;
            }
        }else Trim(target);

        // 两种不同周期的阵风。每组在高处重置时才改变倾角，避免雨线在眼前整片转动。
        float gust = (float)(0.68 * Math.Sin(now * 0.47) + 0.32 * Math.Sin(now * 1.13 + 1.9));
        float tilt = 1.1f + 1.6f * strength + gust * (1.3f + 0.6f * strength);
        float speed = (4f + 2.5f * strength) * (1f + 0.06f * gust);
        ambience.Update(now, strength, config.SoundVolume, remaining);

        // 只在雨丝落完后更换区域，移动中的玩家不会拖着整片雨横移。
        if(PrivateSeats){
            seatSpeed=speed;seatTilt=tilt;checkSeatRoofs=config.CheckRoofs;
        }
        else for (int i = 0; i < groups.Count; i++)
        {
            RainGroup group = groups[i];
            if (group.Advance(speed * dt))
                group.Recycle(AreaFor(i),random,config.CheckRoofs,tilt);
        }

        // 逐帧扩容，避免在一帧内生成数百个网络物件。
        if (groups.Count < target)
        {
            int k=PrivateSeats?NextPrivate(target):-1;
            if(PrivateSeats&&k<0)return;
            var group = new RainGroup{LastMove=now};
            groups.Add(group); // 初始化中途失败时也会由 Clear 回收。
            group.Create(PrivateSeats?areas[k]:AreaFor(groups.Count-1), random, config.CheckRoofs, groups.Count, tilt,
                PrivateSeats?areaOwners[k]:null);
        }
    }

    private int Quota(int k,int target)=>target/areas.Count+(k<target%areas.Count?1:0);
    private int NextPrivate(int target){
        int chosen=-1,min=int.MaxValue;
        for(int k=0;k<areas.Count;k++){
            privateCounts.TryGetValue(areaOwners[k],out int n);
            if(n<Quota(k,target)&&n<min){chosen=k;min=n;}
        }
        return chosen;
    }

    private readonly HashSet<Player> present = new();
    private void FindAreas(Intensity level, bool showCaption)
    {
        areas.Clear();areaOwners.Clear();privateCounts.Clear();
        if (TestArea is Vector3 sample) areas.Add(sample);
        listeners.Clear();
        present.Clear();
        // 1.1.7 的 ReadyList 在枚举前就会读取 Connection.GetType()。
        // 断线过渡期间先排除连接已清空的玩家，避免打断整场降雨。
        foreach (Player player in Player.List)
        {
            if (player.IsDestroyed || player.Connection == null) continue;
            present.Add(player);
            if (player.IsHost || !player.IsPlayer || !player.IsReady || !player.IsAlive)
                continue;
            if (Participant!=null ? !Participant(player) : player.Zone!=FacilityZone.Surface)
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
            if (!covered){
                areas.Add(position);
                if(PrivateSeats)areaOwners.Add(player.ConnectionToClient);
            }
        }
        if (greeted.Count > 0)
            greeted.RemoveWhere(p => !present.Contains(p));
    }

    // 轮流向每个区域分配落雨，即使全服组数达到上限，远处的玩家也能轮到。
    private Vector3 AreaFor(int index)=> Participant!=null && index<areas.Count ? areas[index] : NextArea();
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
        areas.Clear();areaOwners.Clear();privateCounts.Clear();
        cursor = stableAreas = 0;
        shrinkAt = strength = nextScan = nextMove = lastMove = 0;
    }
}
