// 这里只验证控制器、命令与席位。真实几何和音频另测。
using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using UnityEngine;

namespace UnityEngine
{
    internal sealed class CharacterController;

    internal static class Physics
    {
        private static readonly HashSet<(CharacterController, CharacterController)> ignored = new();
        internal static int Count => ignored.Count;
        internal static bool FailOnce;
        internal static bool GetIgnoreCollision(CharacterController a, CharacterController b) =>
            ignored.Contains((a, b)) || ignored.Contains((b, a));
        internal static void IgnoreCollision(CharacterController a, CharacterController b, bool ignore)
        {
            if (ignore) ignored.Add((a, b));
            else { ignored.Remove((a, b)); ignored.Remove((b, a)); }
            if (FailOnce) { FailOnce = false; throw new Exception("injected collision failure"); }
        }
    }
}

namespace Daybreak
{
    internal sealed class Stage : IDisposable
    {
        internal const float Duration = 18f;
        internal static readonly Vector3 Eye = new(204, 384, -174);
        internal static int Spawned, Destroyed;
        internal static bool FailBuild, FailFrame, Stall, FailInit;
        internal static Stage? Latest;
        internal bool Lite { get; }
        private int Target => Lite ? 360 : 527;
        internal bool Ready => !Closed && !Hidden && Count == Target;
        internal int Count { get; private set; }
        internal int LastAllowance, TotalFrames, DisposeSteps;
        internal float LastTime = -1;
        internal bool Hidden, Closed;
        internal Stage(bool lite = false)
        {
            if (FailInit) throw new Exception("injected constructor failure");
            Lite = lite;
            Spawned++;
            Latest = this;
        }
        internal void Build(int allowance)
        {
            if (Closed || Hidden || FailBuild) throw new Exception("injected stage failure");
            LastAllowance = allowance;
            if (Stall) return;
            Count = Count == 0 ? 1 : Math.Min(Count + allowance, Target);
        }
        internal void Animate(float t)
        {
            if (Closed || !Ready || !(t >= 0 && t < Duration) || t <= LastTime || FailFrame)
                throw new Exception("invalid scene state");
            LastTime = t;
            TotalFrames++;
        }
        internal void HideAll() => Hidden = true;
        internal bool DisposeStep(int allowance)
        {
            if (Closed) return true;
            Hidden = true;
            DisposeSteps++;
            Count = Math.Max(0, Count - Math.Max(1, allowance));
            if (Count == 0)
            {
                Closed = true;
                Destroyed++;
            }
            return Closed;
        }
        public void Dispose()
        {
            if (Closed) throw new Exception("double disposal");
            Closed = true;
            Hidden = true;
            Count = 0;
            Destroyed++;
        }
    }

    internal sealed class EntrySound
    {
        internal static readonly HashSet<Player> Playing = new();
        internal static bool Enabled, Fail;
        internal static int Calls;
        internal static float LastStart, LastVolume;
        internal void Enable() => Enabled = true;
        internal void Disable() { Enabled = false; Playing.Clear(); }
        internal void Play(Player p, float scheduledStart, float volume = .45f)
        {
            if (Fail || !Enabled) throw new Exception("audio unavailable");
            Playing.Add(p);
            Calls++;
            LastStart = scheduledStart;
            LastVolume = volume;
        }
        internal void Stop(Player p) => Playing.Remove(p);
        internal void Clear() => Playing.Clear();
    }
}
