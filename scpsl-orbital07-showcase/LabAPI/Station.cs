using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace Orbital07;

// The running 15.0 server supplies the primitive enums. Bind names, never raw bits.
internal static class PrimitiveTypes
{
    private static readonly PropertyInfo Flags = typeof(PrimitiveObjectToy).GetProperty("Flags")!;
    private static readonly PropertyInfo Kind = typeof(PrimitiveObjectToy).GetProperty("Type")!;
    private static readonly object Visible = Enum.Parse(Flags.PropertyType, "Visible");
    private static readonly object Hidden = Enum.Parse(Flags.PropertyType, "None");
    private static readonly Dictionary<string, object> Shapes = new();

    internal static void Bind()
    {
        foreach (string shape in new[] { "Cube", "Cylinder", "Sphere" })
            Shapes[shape] = Enum.Parse(Kind.PropertyType, shape);
    }

    internal static void Set(PrimitiveObjectToy toy, string? shape)
    {
        Kind.SetValue(toy, Shapes[shape ?? "Cube"]);
        Flags.SetValue(toy, shape == null ? Hidden : Visible);
    }
}

internal sealed class Display : IDisposable
{
    private const int Batch = 16;
    private readonly string name;
    private readonly List<PrimitiveObjectToy> toys = new();
    private readonly Part[] parts;
    private readonly Vector3 origin, course;
    private readonly Quaternion basis;
    private readonly float scale;
    private PrimitiveObjectToy? core, pod;
    private int built, checkCursor;
    private double started, duration, nextUpdate, nextVerify;
    private float from, target, current;
    internal bool Loading => built < parts.Length;
    internal string Status => name + " · " + (Loading ? $"装配中 {built}/{parts.Length}" :
        (current == target ? target == 0 ? "已对接" : "已分离" : target == 0 ? "回收中" : "分离中") +
        $" · {toys.Count} 件 · 比例 {scale:0.00}");

    internal Display(Exhibit model, Vector3 center, Quaternion face, float ratio)
    {
        parts = model.Parts;
        name = model.Name;
        origin = center;
        scale = ratio;
        basis = face;
        course = face * model.Stroke * ratio;
    }

    private static bool IsLive(PrimitiveObjectToy toy) => !toy.IsDestroyed && toy.IsNetworkSpawned;

    private PrimitiveObjectToy Add(Vector3 position, Quaternion rotation, Vector3 size,
        PrimitiveObjectToy? parent, string? shape, Color32 color, bool moving = false)
    {
        var toy = PrimitiveObjectToy.Create(position, rotation, size, parent?.Transform, false)
            ?? throw new InvalidOperationException("Primitive creation failed.");
        toys.Add(toy);
        // Explicit local pose after parenting is required by some LabAPI 2 builds.
        toy.Position = position;
        toy.Rotation = rotation;
        toy.Scale = size;
        PrimitiveTypes.Set(toy, shape);
        if (shape != null) toy.Color = color;
        toy.MovementSmoothing = moving ? (byte)60 : (byte)0;
        toy.SyncInterval = moving ? .033f : .1f;
        toy.IsStatic = !moving;
        toy.Spawn();
        if (!IsLive(toy)) throw new InvalidOperationException("Primitive spawn failed.");
        return toy;
    }

    private void Verify(double now)
    {
        if (now < nextVerify) return;
        nextVerify = now + .5;
        if (core == null || pod == null || !IsLive(core) || !IsLive(pod))
            throw new InvalidOperationException("展示根节点已被外部回收。");
        int sample = Math.Min(16, toys.Count);
        for (int i = 0; i < sample; ++i)
        {
            if (checkCursor >= toys.Count) checkCursor = 0;
            if (!IsLive(toys[checkCursor++]))
                throw new InvalidOperationException("展示子物件已被外部回收。");
        }
    }

    internal void Step(double now)
    {
        if (Loading)
        {
            core ??= Add(origin, basis, Vector3.one, null, null, default);
            pod ??= Add(origin, basis, Vector3.one, null, null, default, true);
            int end = Math.Min(parts.Length, built + Batch);
            while (built < end)
            {
                var part = parts[built];
                Add(part.Position * scale, part.Orientation, part.Size * scale,
                    part.Pod ? pod : core, part.Shape, part.Color);
                built++;
            }
            if (!Loading) nextVerify = now;
            return;
        }

        Verify(now);
        if (current == target || now < nextUpdate) return;
        nextUpdate = now + 1d/30;
        float t = (float)Math.Min(1, Math.Max(0, (now - started) / duration));
        current = t == 1 ? target : from + (target - from) * (t * t * (3f - 2f * t));
        pod!.Position = origin + course * current;
    }

    internal bool Move(bool separate, double now, out string response)
    {
        if (Loading) { response = Status; return false; }
        float end = separate ? 1f : 0f;
        if (end != target)
        {
            from = current;
            target = end;
            started = nextUpdate = now;
            duration = Math.Max(.25, Math.Abs(target - from) * 2.4);
        }
        response = Status;
        return true;
    }

    public void Dispose()
    {
        for (int i = toys.Count - 1; i >= 0; --i)
        {
            var toy = toys[i];
            try
            {
                if (toy.IsDestroyed) continue;
                if (IsLive(toy)) toy.Destroy();
                else UnityEngine.Object.Destroy(toy.GameObject);
            }
            catch (Exception ex) { Log.Error("[Orbital07] 清理物件失败 " + ex.Message); }
        }
        toys.Clear();
    }
}
