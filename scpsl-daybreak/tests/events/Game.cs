// 只用于模拟席位进出和错误恢复，不进入发行 DLL。
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CustomPlayerEffects;
using PlayerRoles.FirstPersonControl;
using UnityEngine;

namespace UnityEngine
{
    internal readonly record struct Vector3(float x, float y, float z)
    {
        internal static Vector3 zero => default;
        internal static Vector3 up => new(0, 1, 0);
        internal float sqrMagnitude => x*x+y*y+z*z;
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x-b.x, a.y-b.y, a.z-b.z);
        public static Vector3 operator *(Vector3 a, float k) => new(a.x*k, a.y*k, a.z*k);
    }
    internal readonly record struct Vector2(float x,float y);
    internal sealed class CameraStub
    {
        internal Vector3 position { get; set; }
    }
}
namespace PlayerRoles.FirstPersonControl
{
    internal interface IFpcRole { Movement FpcModule { get; } }
    internal sealed class Movement { internal readonly CharacterController CharController = new(); }
    internal sealed class Role : IFpcRole { public Movement FpcModule {get;} = new(); }
}
namespace LabApi.Features.Console
{
    internal static class Logger
    {
        internal static List<string> Warnings { get; } = new();
        internal static void Warn(string m) => Warnings.Add(m);
        internal static void Info(string m) {}
    }
}
namespace CustomPlayerEffects
{
    internal abstract class StatusEffectBase
    {
        internal byte Intensity {get;set;}
        internal float Duration {get;set;}
    }
    internal sealed class Ensnared : StatusEffectBase;
    internal sealed class Invisible : StatusEffectBase;
}
namespace LabApi.Features.Wrappers
{
    internal sealed class Item(Player owner)
    {
        internal Player CurrentOwner { get; set; } = owner;
        internal bool IsDestroyed { get; set; }
    }
    internal sealed partial class Player
    {
        internal bool IsDestroyed { get; set; }
        internal bool IsHost { get; set; }
        internal bool IsNoclipEnabled { get; set; }
        internal bool IsDisarmed { get; set; }
        internal bool IsHuman { get; set; } = true;
        internal bool IsReady { get; set; } = true;
        internal bool IsPlayer { get; set; } = true;
        internal bool IsDummy { get; set; }
        internal readonly List<string> Hints = new();
        internal bool HintBroken { get; set; }
        internal void SendHint(string text, float seconds)
        {
            if (HintBroken) throw new Exception("simulated hint failure");
            Hints.Add(text);
        }
        internal bool IsAlive { get; set; } = true;
        internal object? Connection { get; set; } = new();
        internal object RoleBase { get; set; } = new Role();
        internal int LifeId { get; set; } = 3;
        internal bool DenyStow { get; set; }
        internal bool DenyFreeze { get; set; }
        internal float Height { get; set; } = .625f;
        internal string? FailOnce { get; set; }
        internal Action<string>? OnWrite { get; set; }
        internal Action<string>? BeforeWrite { get; set; }
        internal int NumWrites { get; private set; }

        internal readonly Dictionary<Type,StatusEffectBase> Effects = new()
        {
            [typeof(Ensnared)]=new Ensnared(), [typeof(Invisible)]=new Invisible()
        };
        internal bool TryGetEffect<T>([NotNullWhen(true)] out T? result) where T : StatusEffectBase
        {
            result = Effects.TryGetValue(typeof(T),out var obj) ? obj as T : null;
            return result!=null;
        }
        internal void EnableEffect<T>(byte n, float time, bool add) where T : StatusEffectBase
        {
            if (typeof(T)==typeof(Ensnared) && DenyFreeze) return;
            BeforeWrite?.Invoke("Enable"+typeof(T).Name);
            Effects[typeof(T)].Intensity=n;
            Effects[typeof(T)].Duration=time;
            Change("Enable"+typeof(T).Name);
        }
        internal void DisableEffect<T>() where T : StatusEffectBase
        {
            Effects[typeof(T)].Intensity=0;
            Change("Disable"+typeof(T).Name);
        }
        private void Change([CallerMemberName] string field = "")
        {
            NumWrites++;
            if (FailOnce==field)
            {
                FailOnce=null;
                throw new InvalidOperationException("simulated failure " + field);
            }
            OnWrite?.Invoke(field);
        }
        private bool god, spectate=true;
        private Vector3 pos = new(12, 43, -7), g = new(1,-10,2);
        private Vector2 look = new(17, 124);
        private Item? active;
        internal bool IsGodModeEnabled { get=>god; set { god=value; Change(); } }
        internal bool IsSpectatable { get=>spectate; set { spectate=value; Change(); } }
        internal Item? CurrentItem
        {
            get => active;
            set
            {
                BeforeWrite?.Invoke(nameof(CurrentItem));
                if (value != null || !DenyStow) active = value;
                Change();
            }
        }
        internal Vector3 Position { get=>pos; set {pos=value; Change();} }
        internal Vector3 Gravity { get=>g; set {g=value; Change();} }
        internal Vector2 LookRotation { get=>look; set {look=value; Change();} }
        internal CameraStub Camera => new() {position=new Vector3(pos.x,pos.y+Height,pos.z)};
    }
}
