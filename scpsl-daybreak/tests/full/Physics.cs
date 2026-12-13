// 只模拟两名观众之间的碰撞标志。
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

