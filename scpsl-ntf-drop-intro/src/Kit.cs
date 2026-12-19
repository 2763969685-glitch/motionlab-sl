using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace NtfDropIntro;

/// <summary>
/// Manages SL 15.0 / LabAPI 2.0 AdminToys (WaypointToy, PrimitiveObjectToy, dynamic LightSourceToy)
/// with offline compatibility compilation and runtime Northwood.SCPSL contract binding.
/// </summary>
internal sealed class Kit
{
    // SpeakerToy also derives from AdminToy. The stage allowance includes its waypoint.
    internal const int MaxStageToys = 650 - 1;

    private static class Native
    {
        private static PropertyInfo Property(Type t, string name) =>
            t.GetProperty(name) ?? throw new MissingMemberException(t.FullName, name);

        private static readonly PropertyInfo Kind = Property(typeof(PrimitiveObjectToy), "Type");
        private static readonly PropertyInfo Flags = Property(typeof(PrimitiveObjectToy), "Flags");
        private static readonly object[] Shapes =
        {
            Enum.Parse(Kind.PropertyType, "Cube"),
            Enum.Parse(Kind.PropertyType, "Cylinder"),
            Enum.Parse(Kind.PropertyType, "Sphere")
        };
        private static readonly object Visible = Enum.Parse(Flags.PropertyType, "Visible");
        private static readonly object Hidden = Enum.Parse(Flags.PropertyType, "None");
        private static readonly Type Point = Flags.PropertyType.Assembly.GetType("RelativePositioning.RelativePosition", true)!;
        private static readonly ConstructorInfo Encode = Point.GetConstructor(new[] { typeof(Vector3) })
            ?? throw new MissingMethodException(Point.FullName, ".ctor(Vector3)");
        private static readonly PropertyInfo Decode = Property(Point, "Position");
        private static readonly FieldInfo Id = Point.GetField("WaypointId")
            ?? throw new MissingFieldException(Point.FullName, "WaypointId");
        private static readonly FieldInfo? Clipped = Point.GetField("OutOfRange");

        internal static void Validate()
        {
            if (Point.Assembly.GetName().Name != "Northwood.SCPSL" ||
                typeof(Player).Assembly.GetName().Version.Major != 2 || !Kind.CanWrite || !Flags.CanWrite)
                throw new NotSupportedException("NtfDropIntro requires SCP:SL 15.0 and LabAPI 2.0.");
        }

        internal static bool Fits(Vector3 p)
        {
            object point = Encode.Invoke(new object[] { p });
            return Id.GetValue(point) is byte id && id != 0 && !(Clipped?.GetValue(point) is true)
                && Decode.GetValue(point) is Vector3 back && (back - p).sqrMagnitude < 0.0001f;
        }

        internal static void Configure(PrimitiveObjectToy toy, byte shape, bool show)
        {
            Kind.SetValue(toy, Shapes[shape]);
            Flags.SetValue(toy, show ? Visible : Hidden);
        }
    }

    private readonly List<AdminToy> _owned = new(MaxStageToys);
    private int _cursor, _attempts;
    private WaypointToy? _waypoint;

    internal static void Preflight() => Native.Validate();
    internal static bool Fits(Vector3 eye) => Native.Fits(eye) && Native.Fits(eye - Vector3.up * 1.5f);
    internal static bool Live(AdminToy t) => !t.IsDestroyed && t.IsNetworkSpawned;
    internal bool OriginLive => _waypoint == null || Live(_waypoint);

    private T Own<T>(T? toy) where T : AdminToy
    {
        if (toy == null) throw new InvalidOperationException($"无法创建第 {_owned.Count} 个舞台物件 {typeof(T).Name}。");
        _owned.Add(toy);
        return toy;
    }

    private void Spawn(AdminToy toy, bool stationary)
    {
        if (_owned.Count > MaxStageToys) throw new InvalidOperationException("舞台物件超过同步预算。");
        toy.IsStatic = stationary;
        toy.SyncInterval = stationary ? 0.05f : 0f;
        toy.MovementSmoothing = 0;
        toy.Spawn();
        if (!Live(toy)) throw new InvalidOperationException($"舞台物件 {_owned.Count - 1} ({toy.GetType().Name}) 未同步。");
    }

    internal void PlaceOrigin(Vector3 eye)
    {
        _waypoint = Own(WaypointToy.Create(eye, Quaternion.identity, Vector3.one, null, false));
        _waypoint.BoundsSize = Vector3.one * 7f;
        _waypoint.PriorityBias = 2f;
        _waypoint.VisualizeBounds = false;
        Spawn(_waypoint, false);
    }

    internal PrimitiveObjectToy Root(Vector3 position, Quaternion rotation, Vector3 scale, Transform? parent = null)
    {
        var root = Own(PrimitiveObjectToy.Create(position, rotation, scale, null, false));
        if (parent != null) root.Parent = parent;
        Native.Configure(root, 0, false);
        Spawn(root, false);
        return root;
    }

    internal void Mount(PrimitiveObjectToy root, Stage.Part part)
    {
        var size = part.Size;
        if (part.Kind == 1) size.y *= 0.5f;
        // Create takes world coordinates. Parent retains the supplied local transform.
        var toy = Own(PrimitiveObjectToy.Create(part.Position, part.Rotation, size, null, false));
        toy.Parent = root.Transform;
        Native.Configure(toy, part.Kind, true);
        toy.Color = part.Color;
        Spawn(toy, true);
    }

    internal LightSourceToy DynamicLight(Vector3 position, Color color, float range, float intensity)
    {
        var lamp = Own(LightSourceToy.Create(position, Quaternion.identity, Vector3.one, null, false));
        lamp.Type = LightType.Point;
        lamp.ShadowType = LightShadows.None;
        lamp.Range = Math.Max(0.1f, range);
        lamp.Intensity = Math.Max(0f, intensity);
        lamp.Color = color;
        Spawn(lamp, false);
        return lamp;
    }

    internal void Check(int budget = int.MaxValue)
    {
        int count = Math.Min(budget, _owned.Count);
        while (count-- > 0)
        {
            if (!Live(_owned[_cursor]))
                throw new InvalidOperationException($"舞台物件 {_cursor} ({_owned[_cursor].GetType().Name}) 已被移除。");
            _cursor = (_cursor + 1) % _owned.Count;
        }
    }

    private static void Release(AdminToy toy)
    {
        if (toy.IsDestroyed) return;
        if (toy.IsNetworkSpawned) toy.Destroy();
        else UnityEngine.Object.Destroy(toy.GameObject);
    }

    internal bool Remove(int budget)
    {
        while (_owned.Count > 0 && budget-- > 0)
        {
            int index = _owned.Count - 1;
            var toy = _owned[index];
            try { Release(toy); }
            catch (Exception ex)
            {
                if (++_attempts < 3) continue;
                Log.Warn($"[NtfDrop] 舞台物件 {index} ({toy.GetType().Name}) 连续三次回收失败。{ex.Message}");
            }
            _attempts = 0;
            _owned.RemoveAt(index);
        }
        return _owned.Count == 0;
    }
}
