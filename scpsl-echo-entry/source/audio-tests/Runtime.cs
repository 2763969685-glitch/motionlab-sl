using System;
using System.Collections.Generic;
using System.Linq;
namespace LabApi.Features.Console
{
    internal static class Logger { internal static void Warn(string message) {} }
}
namespace LabApi.Features.Wrappers { internal sealed class Player; }
namespace UnityEngine
{
    internal static class Time { internal static float realtimeSinceStartup; }
    internal sealed class Transform;
    internal readonly struct Vector3 { internal static Vector3 zero => default; }
}
namespace MEC
{
    internal enum Segment { Update }
    internal readonly record struct CoroutineHandle(int Id);
    internal static class Timing
    {
        private static int id;
        private static readonly Dictionary<CoroutineHandle, IEnumerator<float>> Routines = new();
        internal static int Count => Routines.Count;
        internal const float WaitForOneFrame = 0;
        internal static CoroutineHandle RunCoroutine(IEnumerator<float> action, Segment segment)
        {
            var h = new CoroutineHandle(++id);
            if (action.MoveNext()) Routines.Add(h, action);
            return h;
        }
        internal static void KillCoroutines(CoroutineHandle h) => Routines.Remove(h);
        internal static void Advance(float dt)
        {
            UnityEngine.Time.realtimeSinceStartup += dt;
            foreach (var (h, action) in Routines.ToArray())
                if (!action.MoveNext()) Routines.Remove(h);
        }
    }
}
