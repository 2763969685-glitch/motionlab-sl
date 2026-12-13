using System;

namespace UnityEngine;

internal static class Time { internal static float realtimeSinceStartup; }
internal sealed class Transform;
internal enum PrimitiveType { Cube }
internal readonly record struct Color(float r, float g, float b, float a);
internal readonly record struct Color32(byte r, byte g, byte b, byte a)
{
    public static implicit operator Color(Color32 c) => new(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
}
internal readonly record struct Vector3(float x, float y, float z)
{
    internal static Vector3 zero => default;
    internal static Vector3 one => new(1, 1, 1);
    internal static Vector3 up => new(0, 1, 0);
    internal float sqrMagnitude => x*x + y*y + z*z;
    public static Vector3 operator +(Vector3 l, Vector3 r) => new(l.x + r.x, l.y + r.y, l.z + r.z);
    public static Vector3 operator -(Vector3 l, Vector3 r) => new(l.x - r.x, l.y - r.y, l.z - r.z);
    public static Vector3 operator *(Vector3 v, float s) => new(v.x * s, v.y * s, v.z * s);
}
internal readonly record struct Quaternion
{
    internal static Quaternion identity => default;
    internal static Quaternion Euler(float x, float y, float z) => default;
}
internal enum QueryTriggerInteraction { Ignore }
internal static class LayerMask { internal static int GetMask(params string[] layers) => 1; }
internal static class Physics
{
    internal static bool Roof;
    internal static bool Raycast(Vector3 origin, Vector3 direction, float distance, int mask,
        QueryTriggerInteraction triggers) => Roof;
}
