using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using static System.Math;

namespace TandemEntry;

internal sealed partial class CaptainStage
{
    private void BuildCabin()
    {
        const uint shell = 0x263440, rubber = 0x0D151E, frame = 0x495663, ice = 0xC8E6F5;
        const uint bronze = 0xBA864F, brass = 0xF9C870, cushion = 0x512D2E, red = 0xFF4826;
        var hull = new Rig(cabin, Eye - V(0, 1.56f, 0), null, 37);
        bay = hull.Handle;
        Fairing(hull);
        hull.Box(V(0, -.058f, 6.6f), V(5.82f, .116f, 11.8f), shell);
        hull.Box(V(0, 3.18f, 6.6f), V(5.75f, .21f, 11.85f), rubber);
        hull.Box(V(0, 1.55f, 12.52f), V(5.74f, 3.22f, .19f), rubber);
        hull.Box(V(0, 1.45f, 12.36f), V(3.4f, 2.88f, .23f), frame);
        hull.Box(V(0, 1.4f, 12.1f), V(2.83f, 2.8f, .41f), shell);
        for (int z = 0; z < 10; z++)
        {
            hull.Box(V(0, .004f, 1.26f + 1.12f * z), V(4.14f, .006f, .037f), rubber);
            hull.Box(V(0, .012f, 1.26f + 1.12f * z), V(.15f, .018f, .061f), bronze);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            // 铆接折角、中央导轨、两侧压条、折叠座椅与接缝。静态网格均无碰撞。
            hull.Box(V(2.75f * s, 1.56f, 6.6f), V(.18f, 3.18f, 11.86f), shell);
            hull.Box(V(2.39f * s, 2.79f, 6.6f), V(.85f, .19f, 11.85f), frame, V(0, 0, -43 * s));
            hull.Box(V(1.8f * s, 3, 6.6f), V(.1f, .1f, 11.82f), bronze);
            hull.Box(V(.48f * s, .009f, 6.6f), V(.12f, .018f, 11.83f), rubber);
            hull.Box(V(.48f * s, .019f, 6.6f), V(.026f, .018f, 11.82f), frame);
            hull.Box(V(2f * s, .013f, 6.6f), V(.062f, .03f, 11.82f), brass);
            hull.Box(V(2.39f * s, .42f, 7.5f), V(.55f, .17f, 8.68f), rubber);
            hull.Box(V(2.54f * s, .98f, 7.5f), V(.15f, .91f, 8.68f), cushion, V(0, 0, -7 * s));
            hull.Box(V(2.27f * s, 1.94f, 7.5f), V(.055f, .055f, 9.31f), frame);
            for (int i = 0; i < 5; i++)
            {
                float z = 2.24f + i * 2.28f;
                hull.Box(V(2.55f * s, 1.27f, z), V(.18f, 2.6f, .15f), frame);
                hull.Box(V(2.22f * s, 2.74f, z), V(1.03f, .16f, .14f), frame, V(0, 0, -43 * s));
                hull.Box(V(.91f * s, 2.99f, z), V(1.85f, .114f, .14f), frame);
                hull.Box(V(2.46f * s, 1.71f, z - .16f), V(.07f, .14f, .21f), bronze);
                signals.Add(hull.Box(V(2.27f * s, 2.51f, z + .75f), V(.11f, .1f, 1.31f), red));
                hull.Box(V(1.34f * s, 2.98f, z + .72f), V(.13f, .054f, .68f), ice);
                if (i is 0 or 3) lamps.Add(hull.Lamp(V(s * 1.67f, 2.21f, z + .75f), red, 5.7f, 1.8f));
            }
            // 分离式尾门，门叶与锁条共用一个活动根。上、下各自向外退让。
            var leaf = new Rig(cabin, V(0, 1.56f + s * .81f, 1.14f), bay.Transform, 42);
            iris[(s + 1) / 2] = leaf.Handle;
            leaf.Box(Vector3.zero, V(5.88f, 1.63f, .17f), shell);
            leaf.Box(V(0, -.67f * s, -.093f), V(5.66f, .184f, .064f), rubber);
            leaf.Box(V(0, -.762f * s, -.139f), V(5.65f, .028f, .034f), bronze);
            for (int k = -2; k <= 2; k++)
            {
                leaf.Box(V(.69f * k, 0, -.106f), V(.6f, .98f, .07f), frame);
                leaf.Box(V(.69f * k, 0, -.154f), V(.53f, .9f, .036f), shell);
                leaf.Box(V(.69f * k, -.67f * s, -.139f), V(.15f, .052f, .04f), k == 0 ? red : brass);
            }
        }
        // 高位冷轮廓光、近侧柔光，信号灯独立调色。
        hull.Lamp(V(0, 2.18f, 11.47f), 0x9FC5FF, 9, 2.52f);
        hull.Lamp(V(-1.27f, 2.02f, 1.37f), 0xE3F3FF, 6, 1.38f);
        hull.Lamp(V(1.26f, 1.29f, .46f), 0xFFBF78, 4, .69f);
        hull.Lamp(V(-.22f, 1.18f, -.12f), 0xA1C6FF, 2.4f, .58f);
    }

    private void Interior(float t)
    {
        // 摄影机路径取逆，整个舱体、灯光和演员同步进入相机局部空间。
        float open = Ease(t, 4.66f, 7.37f);
        float follow = Ease(t, 7.9f, 11.52f), pan = Ease(t, 9.87f, 12.67f);
        float low = Ease(t, 12.54f, 14.37f), hero = Ease(t, 14.37f, 17.55f);
        float retreat = Ease(t, 17.55f, 18.36f);
        float x = .47f * (follow - 1.58f * pan + .58f * low);
        float y = 1.565f - .11f * open - .38f * low + .12f * hero + 1.64f * retreat;
        float z = -.63f + .56f * open + 1.62f * follow - .91f * low - .52f * hero - 10.8f * retreat;
        z += (.25f + .06f * hero) * low * (1 - retreat);
        float pitch = .88f * open - 4.11f * low + 1.03f * hero + 7.7f * retreat;
        // 两次肩部近景。机位跟随演员脚下的行进曲线，不跟随步伐造成的上下晃动。
        float portrait = Ease(t, 9.46f, 10.31f) * (1 - Ease(t, 12.4f, 13.35f));
        float cross = Ease(t, 10.81f, 11.65f);
        float first = Depth(t, 1, 0), second = Depth(t, 2, 1);
        x += (-.481f + 1.014f * cross - x) * portrait;
        y += (1.52f - y) * portrait;
        z += (first + (second - first) * cross - .937f - z) * portrait;
        pitch += (.17f - pitch) * portrait;
        float roll = .73f * (pan - follow) * (1 - portrait) + (1.25f - 2.35f * cross) * portrait;
        var orientation = Quaternion.Euler(-pitch, 7.4f * x, roll);
        Vector3 origin = Eye - orientation * V(x, y, z);
        bay.Position = origin;
        bay.Rotation = orientation;
        JoinWings(t, origin, orientation);
        float aperture = open * (1 - Ease(t, 17.89f, 18.34f));
        for (int i = 0; i < 2; i++)
            iris[i].Position = V(0, 1.56f + (2 * i - 1) * (.81f + 1.75f * aperture), 1.14f);

        int state = t < 12.68f ? 0 : t < 14.37f ? 1 : 2;
        if (state != lightState)
        {
            lightState = state;
            Color color = Ink(state == 0 ? 0xFF4727u : state == 1 ? 0x39FF81u : 0x7BFDCBu);
            foreach (var light in lamps)
            {
                light.Color = color;
                light.Intensity = state switch { 0 => 1.91f, 1 => 2.36f, _ => 1.25f };
            }
            foreach (var strip in signals) strip.Color = color;
        }
        for (int i = 0; i < cast.Count; i++) Direct(cast[i], i, t, origin, orientation, x, y, z);
    }

    // 先匀加速、再稳步向前、最后收步。四人使用错开的步频和视线转折。
    private static float Walk(float t, float from, float to)
    {
        float p = Max(0, Min(1, (t - from) / (to - from)));
        const float s = .115f;
        if (p < s) return p * p / (2 * s * (1 - s));
        if (p > 1 - s) return 1 - (1 - p) * (1 - p) / (2 * s * (1 - s));
        return (p - s * .5f) / (1 - s);
    }

    private static float Depth(float t, int index, int slot)
    {
        float stride = Walk(t, 7.91f + slot * .32f, 13.65f + slot * .23f);
        float target = 3.14f + (index is 0 or 3 ? .32f : 0) + (index == 2 ? .11f : 0);
        return target + (6.46f + .16f * slot) * (1 - stride);
    }

    private static void Direct(Player actor, int index, float t, Vector3 origin, Quaternion orientation,
        float camX, float camY, float camZ)
    {
        if (actor.IsDestroyed || !actor.IsDummy || !actor.IsAlive || actor.Role != RoleTypeId.NtfCaptain ||
            actor.RoleBase is not IFpcRole role) throw new InvalidOperationException("演员状态变化。");

        int slot = index switch { 1 => 0, 2 => 1, 0 => 2, _ => 3 };
        float begin = 7.91f + slot * .32f, end = 13.65f + slot * .23f;
        float load = Ease(t, begin, begin + .52f) * (1 - Ease(t, end - .51f, end));
        float cycle = (t - begin) * (5.25f + .1f * index) + index * 1.47f;
        float lane = index - 1.5f;
        float span = .79f + .23f * Ease(t, begin + .8f, end);
        float x = lane * span + .035f * load * (float)Sin(cycle);
        float z = Depth(t, index, slot);
        float y = .979f + .026f * load * (float)Cos(cycle * 2f) + .004f * (float)Sin(t * 2.76 + index);
        float lookAt = Ease(t, 12.53f + .17f * slot, 14.25f);
        float yaw = 180 + 7.4f * camX + lookAt * (float)(Atan2(x - camX, z - camZ) * 180 / PI)
            + (1 - lookAt) * (index % 2 == 0 ? 11 : -9) * (float)Cos(t * 1.71 + slot * .22);
        float aim = (float)(Atan2(1.62f - camY, Max(.1f, z - camZ)) * 180 / PI);
        float pitch = (1 - lookAt) * (5.4f + 2.25f * (float)Sin(cycle * .66)) + aim * lookAt;
        var world = origin + orientation * V(x, y, z);
        if (!Fits(world)) throw new InvalidOperationException("演员坐标越界。");
        // 该版本只有四个移动档位，没有 Idle。落脚后撤销运动标志。
        if (load > .01f) role.FpcModule.CurrentMovementState = PlayerMovementState.Walking;
        actor.Position = world;
        role.FpcModule.Motor.MovementDetected = load > .01f;
        actor.LookRotation = new Vector2(pitch, yaw);
    }
}
