using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using Flags = AdminToys.PrimitiveFlags;
using static System.Math;

namespace TandemEntry;

internal sealed partial class CaptainStage
{
    private PrimitiveObjectToy aircraft = null!, wings = null!, bay = null!, weather = null!;
    private readonly List<PrimitiveObjectToy> rotors = new(4);
    private readonly PrimitiveObjectToy[] iris = new PrimitiveObjectToy[2];
    private readonly List<PrimitiveObjectToy> signals = new();
    private readonly List<LightSourceToy> lamps = new();
    private int lightState = -1;
    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static Color Ink(uint rgb, byte alpha = 255) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);
    private static float Ease(float t, float a, float b)
    {
        float x = Max(0f, Min(1f, (t - a) / (b - a)));
        return x * x * (3 - 2 * x);
    }

    // 除座位坐标点外，场景只含无碰撞网格和无阴影点光源。
    // 一个活动刚体只同步一个根节点，结构、灯带和细节均在本地坐标下拼装。
    private sealed class Rig
    {
        private readonly List<AdminToy> inventory;
        internal readonly PrimitiveObjectToy Handle;
        internal Rig(List<AdminToy> parts, Vector3 local, Transform? parent = null, byte smooth = 55)
        {
            inventory = parts;
            Handle = PrimitiveObjectToy.Create(local, Quaternion.identity, Vector3.one, parent, false)
                ?? throw new InvalidOperationException("无法创建场景根节点。");
            parts.Add(Handle);
            Handle.Type = PrimitiveType.Cube;
            Handle.Flags = Flags.None;
            Handle.IsStatic = false;
            Handle.SyncInterval = 0;
            Handle.MovementSmoothing = smooth;
            Handle.Spawn();
        }

        internal PrimitiveObjectToy Box(Vector3 p, Vector3 scale, uint rgb, Vector3 angle = default,
            PrimitiveType shape = PrimitiveType.Cube, byte alpha = 255)
        {
            var obj = PrimitiveObjectToy.Create(p, Quaternion.Euler(angle), scale, Handle.Transform, false)
                ?? throw new InvalidOperationException("舞台几何件不可用。");
            inventory.Add(obj);
            obj.Flags = Flags.Visible;
            obj.Type = shape;
            obj.Color = Ink(rgb, alpha);
            obj.IsStatic = true;
            obj.SyncInterval = 1f / 30;
            obj.MovementSmoothing = 0;
            obj.Spawn();
            return obj;
        }
        internal void Ball(Vector3 p, Vector3 scale, uint rgb, byte opacity = 255) =>
            Box(p, scale, rgb, default, PrimitiveType.Sphere, opacity);

        internal LightSourceToy Lamp(Vector3 p, uint rgb, float range, float power)
        {
            var light = LightSourceToy.Create(p, Handle.Transform, false)
                ?? throw new InvalidOperationException("无法创建摄影棚灯光。");
            inventory.Add(light);
            light.Type = LightType.Point;
            light.ShadowType = LightShadows.None;
            light.Color = Ink(rgb);
            light.Intensity = power;
            light.Range = range;
            light.IsStatic = true;
            light.Spawn();
            return light;
        }
    }

    private void BuildExterior()
    {
        const uint silver = 0x8697A5, slate = 0x405261, deep = 0x192635, ivory = 0xE7F0ED;
        var sky = new Rig(scenery, Eye);
        // 远景由天幕、海面和独立的港岛剪影构成，在机尾拉远时露出。
        sky.Box(V(0, 47, 0), V(112, 1, 112), 0x6F9AC6);
        sky.Box(V(0, -10, 0), V(112, 1, 112), 0x466F8A);
        for (int i = 0; i < 4; i++)
        {
            var facing = Quaternion.Euler(0, i * 90, 0);
            sky.Box(facing * V(0, 19, i % 2 == 0 ? 47 : 71), V(146, 63, 1), 0x98BBD6, V(0, i * 90, 0));
        }
        sky.Ball(V(-14, 12.4f, 43), V(5.2f, 5.2f, 5.2f), 0xFFE3AE);
        sky.Lamp(V(-3, 4, -2), 0xE4F6FF, 35, 2.5f);
        sky.Lamp(V(9, 10, 26), 0xFFE8C0, 55, 3.2f);
        sky.Lamp(V(-8, -2, 35), 0xCDE7FF, 37, 2.3f);
        for (int i = -8; i <= 8; i++)
        {
            float high = 1.1f + ((i * i + 5 * i + 24) % 7) * .78f + (i is -3 or 1 ? 1.41f : 0);
            sky.Box(V(i * 1.79f, -9.4f + high * .5f, 35 + (i * i % 6)), V(1.4f + (i * i % 5) * .38f, high, 2.41f),
                i % 2 == 0 ? 0x728899u : 0x536F87u);
        }
        var wind = new Rig(scenery, Eye);
        weather = wind.Handle;
        // 斜向云堤，用重叠的冷暖层保持机鼻附近的轮廓清晰。
        for (int i = 0; i < 7; i++)
        {
            float x = (i - 3) * 7.6f, z = 20.5f + i * 1.84f;
            float y = -4.5f + .41f * i - .45f * (i % 3);
            wind.Ball(V(x, y, z), V(13, 2.76f, 7), 0xABBFD1);
            wind.Ball(V(x + 1, y + .63f, z + 1), V(10.63f, 2.83f + (i % 2), 5.2f), 0xE1EAF0);
        }
        for (int i = 0; i < 3; i++)
            wind.Ball(V(13 + 4 * i, 5.6f + 1.73f * i, 18 + 3 * i), V(12, 2.6f, 6.21f), 0xD4E2E9);

        wind.Ball(V(-17, 5.75f, 20), V(12.5f, 3.1f, 7.65f), 0xCCDDE7);
        wind.Ball(V(-20, 7.5f, 23), V(10, 3.7f, 8.6f), 0xE1EBEF);
        var plane = new Rig(scenery, Eye + V(0, 0, 23), null, 36);
        aircraft = plane.Handle;
        var wing = new Rig(scenery, Eye + V(0, 0, 23), null, 36);
        wings = wing.Handle;
        plane.Ball(V(0, 0, 0), V(1.66f, 1.81f, 6.28f), slate);
        plane.Ball(V(0, -.25f, -.1f), V(1.58f, 1.46f, 5.45f), silver);
        plane.Ball(V(0, .16f, -2.12f), V(1.49f, 1.24f, 2.08f), slate);
        plane.Ball(V(0, -.078f, -2.751f), V(1.16f, .75f, .93f), deep);
        plane.Ball(V(0, .242f, -2.59f), V(1.31f, .86f, 1.04f), slate);
        plane.Box(V(0, .398f, -2.9f), V(.86f, .296f, .21f), slate, V(19,0,0));
        plane.Box(V(0, .241f, -3.162f), V(.76f, .016f, .025f), 0xE19A46);
        plane.Box(V(0, .374f, -3.111f), V(.073f, .278f, .08f), silver, V(21, 0, 0));
        plane.Box(V(0, 1.14f, 2.41f), V(.16f, 2, 1), slate, V(24, 0, 0));
        plane.Box(V(0, 1.97f, 2.8f), V(2.94f, .085f, .5f), silver);
        plane.Box(V(0, 2.07f, 2.82f), V(.16f, .12f, .74f), 0xED993B);
        for (int s = -1; s <= 1; s += 2)
        {
            plane.Box(V(s * .197f, .38f, -3.075f), V(.37f, .242f, .079f), 0x10283C, V(21, -s * 11, 0));
            plane.Box(V(s * .49f, .383f, -2.906f), V(.267f, .221f, .065f), 0x172C41, V(25, -s * 48, 0));
            plane.Box(V(s * .195f, .49f, -3.037f), V(.386f, .013f, .091f), 0x8FB4C7, V(21, -s * 11, 0));
            plane.Ball(V(s * .592f, -.056f, -2.795f), V(.113f, .113f, .194f), ivory);
            plane.Box(V(s * .399f, .373f, -3.011f), V(.024f, .256f, .032f), silver, V(25, -s * 24, -s * 8));
            wing.Box(V(s * 2.72f, .57f, -.03f), V(5.11f, .185f, 1.12f), silver, V(0, -6 * s, -2.6f * s));
            wing.Box(V(s * 2.59f, .528f, -.45f), V(4.84f, .154f, .36f), slate, V(0, -7 * s, -2.6f * s));
            wing.Box(V(s * 4.88f, .478f, .18f), V(.19f, .2f, 1.12f), ivory, V(0, -6 * s, -2.6f * s));
            wing.Box(V(s * 5.23f, .54f, .22f), V(.073f, .43f, .85f), deep, V(8, 0, 0));
            wing.Ball(V(s * 5.24f, .67f, -.15f), Vector3.one * .13f, s == 1 ? 0x53FFC7u : 0xFF6756u);
            plane.Ball(V(s * .66f, -.18f, -.23f), V(.45f, .54f, 2.56f), deep);
            plane.Box(V(s * .695f, .32f, 0), V(.08f, .09f, 2.95f), ivory);
            for (int k = 0; k < 2; k++)
            {
                float x = s * (1.58f + k * 1.71f), z = -.55f + .2f * k, y = .29f - k * .08f;
                wing.Ball(V(x, y, z), V(.66f, .65f, 1.72f), slate);
                wing.Ball(V(x, y, z - .6f), V(.57f, .57f, .58f), deep);
                var shaft = new Rig(scenery, V(x, y, z - .94f), wing.Handle.Transform, 28);
                rotors.Add(shaft.Handle);
                for (int blade = 0; blade < 3; blade++)
                {
                    float a = 120 * blade;
                    Vector3 offset = Quaternion.Euler(0, 0, a) * V(0, .45f, 0);
                    shaft.Box(offset, V(.081f, .604f, .035f), deep, V(0, 0, a - s * 4));
                    shaft.Box(offset * 1.57f, V(.086f, .055f, .044f), ivory, V(0, 0, a - s * 4));
                }
                wing.Ball(V(x, y, z - .94f), V(.33f, .33f, .46f), silver);
                wing.Ball(V(x, y, z - 1.15f), Vector3.one * .133f, 0xFFD966);
            }
        }
        plane.Lamp(V(1.91f, .85f, -3.52f), 0xD9F6FF, 5.5f, 1.75f);
    }

    private void Exterior(float t)
    {
        // 固定机位，机首在真实纵深里沿 Z 轴向前。两个停顿的纵向位移严格为零。
        bool end = t >= 18.36f;
        float rise = end ? Ease(t, 18.36f, 20.97f) : 0;
        float d = end ? 6.8f + 15.25f * (float)(1 - Pow(1 - Min(1f, (t - 18.36f) / 2.83f), 2.4)) :
            24f - 3.5f * Ease(t, 0, .48f) - 13.90f * Ease(t, .93f, 1.32f)
            - 2.64f * Ease(t, 1.82f, 2.34f) - .60f * Ease(t, 2.68f, 2.99f);
        float drift = end ? rise : 1f - .36f * Ease(t, 0, .48f) - .64f * Ease(t, .93f, 1.32f);
        aircraft.Position = Eye + V(drift * -.65f, end ? -.38f + 2f * rise : .85f * drift - .077f * Ease(t, 1.82f, 2.34f), d);
        aircraft.Rotation = Quaternion.Euler(end ? -5f * rise : 0, end ? 180f : 0, -8f * drift);
        wings.Position = aircraft.Position;
        wings.Rotation = aircraft.Rotation;
        if (end && wings.Scale.x > 1.01f) wings.Scale = Vector3.one;
        Spin(t);
        weather.Position = Eye + V(.79f * t % 6, end ? -2.2f - rise * 2f : 0, end ? -rise * 6f : -t * .44f);
    }

    // 外景翼组与机舱共用。高速拉远前重新定位同一个根，避免再生成一套四轴桨叶。
    private void JoinWings(float t, Vector3 origin, Quaternion facing)
    {
        if (wings.Scale.x < 2f) wings.Scale = Vector3.one * 3.28f;
        wings.Position = origin + facing * V(0, 2.23f, 9.3f);
        wings.Rotation = facing * Quaternion.Euler(0, 180, 0);
        Spin(t);
    }

    private static void Fairing(Rig deck)
    {
        const uint skin = 0x526573, rim = 0x354653, band = 0xD09549;
        deck.Box(V(0, 3.73f, 5.12f), V(5.46f, 1.03f, 9.31f), rim);
        deck.Box(V(0, -.55f, 5.12f), V(5.46f, 1.03f, 9.31f), rim);
        for (int s = -1; s <= 1; s += 2)
        {
            deck.Ball(V(s * 3.21f, 1.55f, 6.12f), V(1.03f, 4.31f, 12.2f), skin);
            deck.Box(V(s * 2.63f, 3.37f, 4.8f), V(1.32f,.81f,8.75f), rim, V(0,0,-s*42));
            deck.Box(V(s * 2.63f,-.29f, 4.8f), V(1.32f,.81f,8.75f), rim, V(0,0, s*42));
            deck.Box(V(s * 2.88f, 1.54f, .64f), V(.28f,3.46f,.54f), skin);
            deck.Box(V(s * 2.86f, 1.94f, .36f), V(.27f,.22f,.04f), band);
        }
        deck.Box(V(0, 6.09f, 2.54f), V(.35f, 4.95f, 2.62f), skin, V(-28,0,0));
        deck.Box(V(0, 8.28f, 1.27f), V(10.4f,.21f,1.71f), skin);
        deck.Box(V(0, 8.5f, 1.12f), V(.36f,.29f,2.12f), band);
    }

    private void Spin(float t)
    {
        for (int i = 0; i < rotors.Count; i++)
            rotors[i].Rotation = Quaternion.Euler(0, 0, (i < 2 ? 1 : -1) * (t * (747 + 27 * i) + 29 * i));
    }
}
