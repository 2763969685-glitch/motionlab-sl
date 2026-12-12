using System;
using System.Collections.Generic;

namespace Scp049Skin
{
    public enum HatStyle
    {
        Hood,
        Black,
        Round
    }

    public enum Slot
    {
        Body,
        Cape,
        HemLeft,
        HemRight,
        TailLeft,
        TailRight,
        Eyes,
        Hat
    }

    public sealed class Piece
    {
        public string Name;
        public Slot Slot;
        public bool Sphere;
        public bool Cylinder;
        public float X, Y, Z, SX, SY, SZ, Pitch, Yaw, Roll;
        public string Tint;
    }

    // Per-wearer motion. Each successive section follows the previous one with
    // more delay, so the coat can stop before the free hem settles.
    public sealed class CapeMotion
    {
        private float speed, phase, upper, middle, tail, lateral;

        private static float Follow(float value, float target, float rate, float dt)
        {
            return target + (value - target) * (float)Math.Exp(-rate * dt);
        }

        public void Advance(float dt, float distance, float sideways)
        {
            if (dt <= 0f) return;
            if (distance > 1.5f || dt > 0.35f)
            {
                speed = phase = upper = middle = tail = lateral = 0f;
                return;
            }
            // Use a short integration step even when the server ticks slowly.
            int count = Math.Max(1, (int)Math.Ceiling(dt * 90f));
            float step = dt / count;
            float sample = Math.Min(distance / dt, 8f);
            float side = Math.Max(-1f, Math.Min(1f, sideways / (dt * 3.2f)));
            for (int i = 0; i < count; ++i)
            {
                speed = Follow(speed, sample, 18f, step);
                float wind = Math.Min(1f, Math.Max(0f, (speed - 0.08f) / 3.25f));
                phase = (phase + step * Math.Min(9.8f, speed * 3.12f)) % (float)(Math.PI * 2);
                upper = Follow(upper, wind, 13f, step);
                middle = Follow(middle, upper, 10f, step);
                tail = Follow(tail, middle, 8f, step);
                lateral = Follow(lateral, side, 7.5f, step);
            }
            if (distance == 0f && tail < 0.001f && speed < 0.001f)
                speed = upper = middle = tail = lateral = 0f;
        }

        public void Pose(Slot slot, out float pitch, out float roll)
        {
            pitch = roll = 0f;
            float side = slot == Slot.HemLeft || slot == Slot.TailLeft ? -1f : 1f;
            switch (slot)
            {
                case Slot.Cape:
                    pitch = upper * (6.5f + 0.85f * (float)Math.Sin(phase * 2f));
                    roll = upper * (float)Math.Sin(phase) - 2.2f * lateral;
                    break;
                case Slot.HemLeft:
                case Slot.HemRight:
                    pitch = middle * (11f + 3.2f * side * (float)Math.Sin(phase - 0.58f));
                    roll = middle * (0.55f * side + 1.4f * (float)Math.Sin(phase - 0.5f)) - 3.2f * lateral;
                    break;
                case Slot.TailLeft:
                case Slot.TailRight:
                    pitch = tail * (12f + 5.5f * side * (float)Math.Sin(phase - 1.27f)
                        + 1.6f * (float)Math.Sin(2f * phase - 1.7f));
                    roll = tail * (1.15f * side + 1.8f * (float)Math.Sin(phase - 1.1f)) - 4.5f * lateral;
                    break;
            }
        }
    }

    public static class Shell
    {
        // The stock 049 third-person prefab is offset from the player root by 0.97 m.
        public const float ModelOffsetY = -0.97f;
        public const float CapePivotY = 1.335f;
        public const float CapePivotZ = -0.222f;
        public const float HemPivotY = 0.763f;
        public const float HemPivotZ = -0.224f;
        public const float TailPivotY = 0.425f;
        public const float TailPivotZ = -0.248f;
        public const float HoodCrownY = 1.772f;
        public const float RoundBrimY = 1.701f;
        public const float WideBrimY = 1.693f;
        public const float WideBrimZ = -0.029f;
        public const float WidePitch = -5.4f;
        public const float RoundBrimZ = -0.025f;
        public const float EyeY = 1.665f;
        public const float LeftEyeX = -0.037f;
        public const float RightEyeX = 0.032f;
        public const float BeltY = 0.973f;
        public const float PendantY = 1.216f;
        public const float PendantZ = 0.146f;

        public static Slot ClothParent(Slot slot)
        {
            switch (slot)
            {
                case Slot.TailLeft: return Slot.HemLeft;
                case Slot.TailRight: return Slot.HemRight;
                case Slot.HemLeft:
                case Slot.HemRight: return Slot.Cape;
                default: return Slot.Body;
            }
        }

        public static void ClothPivot(Slot slot, out float y, out float z)
        {
            switch (slot)
            {
                case Slot.Cape: y = CapePivotY; z = CapePivotZ; break;
                case Slot.HemLeft:
                case Slot.HemRight: y = HemPivotY; z = HemPivotZ; break;
                case Slot.TailLeft:
                case Slot.TailRight: y = TailPivotY; z = TailPivotZ; break;
                default: y = z = 0f; break;
            }
        }

        public static Piece[] Build(HatStyle hat)
        {
            var pieces = new List<Piece>(172);
            // Seam centerlines follow the stock mesh cross-sections in meters.
            for (int side = -1; side <= 1; side += 2)
            {
                AddFront(pieces, side);
                AddCape(pieces, side);
            }

            for (int i = 0; i < 6; i++)
            {
                Add(pieces, "flat-button", Slot.Body, 0.015f, 1.046f - i * 0.106f - (i > 0 ? 0.041f : 0f), 0.132f + Math.Max(0, i - 3) * 0.004f,
                    0.013f, 0.013f, 0.006f, "clasp").Sphere = true;
            }

            Add(pieces, "mantle-clasp", Slot.Body, 0f, 1.356f, -0.244f,
                0.029f, 0.029f, 0.012f, "brass").Sphere = true;
            Add(pieces, "mantle-enamel", Slot.Body, 0f, 1.356f, -0.249f,
                0.021f, 0.021f, 0.008f, "enamel").Sphere = true;
            AddAccessories(pieces);
            Add(pieces, "eye-glint-left", Slot.Eyes, LeftEyeX, EyeY, 0.037f,
                0.005f, 0.0045f, 0.004f, "eye-glint").Sphere = true;
            Add(pieces, "eye-glint-right", Slot.Eyes, RightEyeX, EyeY, 0.037f,
                0.005f, 0.0045f, 0.004f, "eye-glint").Sphere = true;
            AddHat(pieces, hat);
            return pieces.ToArray();
        }

        internal static void AddHat(List<Piece> pieces, HatStyle hat)
        {
            if (hat == HatStyle.Hood) return;
            int first = pieces.Count;
            if (hat == HatStyle.Round)
            {
                AddRoundHat(pieces);
                PlaceHat(pieces, first, RoundBrimY, RoundBrimZ, -4.5f);
            }
            else
            {
                AddWideHat(pieces);
                PlaceHat(pieces, first, WideBrimY, WideBrimZ, WidePitch);
            }
        }

        private static void AddWideHat(List<Piece> pieces)
        {
            // All sections are concentric in the brim plane. Allow 75 mm of
            // overhang at both the forehead and nape, 106 mm at each side.
            Add(pieces, "hat-liner", Slot.Hat, 0f, -0.001f, 0f,
                0.246f, 0.021f, 0.298f, "felt-edge").Sphere = true;
            Add(pieces, "brim", Slot.Hat, 0f, 0f, 0f,
                0.464f, 0.005f, 0.452f, "felt-edge").Cylinder = true;
            Add(pieces, "brim-facing", Slot.Hat, 0f, 0.001f, 0f,
                0.455f, 0.006f, 0.443f, "hat-felt").Cylinder = true;
            Add(pieces, "brim-roll", Slot.Hat, 0f, 0.001f, 0f,
                0.448f, 0.015f, 0.436f, "hat-felt").Sphere = true;

            // A soft shoulder joins the broader block to the narrower crown.
            Add(pieces, "crown", Slot.Hat, 0f, 0.018f, 0f,
                0.252f, 0.036f, 0.302f, "hat-felt").Cylinder = true;
            Add(pieces, "crown-shoulder", Slot.Hat, 0f, 0.039f, 0f,
                0.250f, 0.078f, 0.300f, "hat-felt").Sphere = true;
            Add(pieces, "upper-crown", Slot.Hat, 0f, 0.0685f, 0f,
                0.239f, 0.061f, 0.286f, "hat-felt").Cylinder = true;
            Add(pieces, "crown-roll", Slot.Hat, 0f, 0.099f, 0f,
                0.239f, 0.044f, 0.286f, "hat-felt").Sphere = true;

            Add(pieces, "leather-hatband", Slot.Hat, 0f, 0.022f, 0f,
                0.258f, 0.026f, 0.308f, "hat-leather").Cylinder = true;
            for (int side = -1; side <= 1; side += 2)
                Add(pieces, "band-welt", Slot.Hat, 0f, 0.022f + 0.011f * side, 0f,
                    0.260f, 0.0018f, 0.310f, "hat-stitch").Cylinder = true;

            // Build the buckle in the tangent plane of the oval band.
            BandDetail(pieces, "strap-end", 67f, 0f, 0f, 0.001f, 0.044f, 0.018f, 0.004f, "leather");
            BandDetail(pieces, "keeper", 71f, 0f, 0f, 0.003f, 0.007f, 0.026f, 0.004f, "hat-leather");
            for (int side = -1; side <= 1; side += 2)
            {
                BandDetail(pieces, "buckle-rail", 55f, 0f, side * 0.0105f, 0.003f,
                    0.038f, 0.003f, 0.004f, side > 0 ? "gold-edge" : "brass");
                BandDetail(pieces, "buckle-end", 55f, side * 0.0175f, 0f, 0.003f,
                    0.003f, 0.019f, 0.004f, "brass");
            }
            BandDetail(pieces, "buckle-tongue", 55f, -0.005f, 0f, 0.004f, 0.026f, 0.0025f, 0.003f, "brass");
        }

        private static void BandDetail(List<Piece> pieces, string name, float angle, float along, float up,
            float outset, float width, float height, float depth, string tint)
        {
            const double rx = 0.129, rz = 0.154;
            double a = angle * Math.PI / 180.0;
            double yaw = Math.Atan2(rz * Math.Sin(a), rx * Math.Cos(a));
            float x = (float)(rx * Math.Sin(a) + along * Math.Cos(yaw) + outset * Math.Sin(yaw));
            float z = (float)(rz * Math.Cos(a) - along * Math.Sin(yaw) + outset * Math.Cos(yaw));
            Add(pieces, name, Slot.Hat, x, 0.022f + up, z, width, height, depth, tint).Yaw =
                (float)(yaw * 180.0 / Math.PI);
        }

        private static void AddRoundHat(List<Piece> pieces)
        {
            const float barrel = 0.043f, dome = 0.042f, band = 0.017f;
            const float xSize = 0.245f, zSize = 0.302f, width = 0.399f, depth = 0.364f;
            Add(pieces, "hat-liner", Slot.Hat, 0f, -0.001f, 0f,
                xSize - 0.004f, 0.020f, zSize - 0.004f, "felt-edge").Sphere = true;
            Add(pieces, "low-round-brim", Slot.Hat, 0f, 0f, 0f,
                width, 0.005f, depth, "felt-edge").Cylinder = true;
            Add(pieces, "brim-roll", Slot.Hat, 0f, 0.0015f, 0f,
                width - 0.005f, 0.011f, depth - 0.005f, "felt").Sphere = true;
            Add(pieces, "fitted-round-crown", Slot.Hat, 0f, barrel * 0.5f, 0f,
                xSize, barrel, zSize, "felt").Cylinder = true;
            Add(pieces, "round-crown-edge", Slot.Hat, 0f, barrel, 0f,
                xSize, 2f * dome, zSize, "felt").Sphere = true;
            Add(pieces, "woven-hatband", Slot.Hat, 0f, 0.004f + band * 0.5f, 0f,
                xSize + 0.005f, band, zSize + 0.005f, "hatband").Cylinder = true;
            Add(pieces, "band-piping", Slot.Hat, 0f, 0.004f + band, 0f,
                xSize + 0.006f, 0.0025f, zSize + 0.006f, "leather-edge").Cylinder = true;

            // A small flattened brass pin sits toward the temple, off the face.
            double azimuth = 56.0 * Math.PI / 180.0;
            float pinX = (xSize + 0.005f) * 0.5f * (float)Math.Sin(azimuth);
            float pinZ = (zSize + 0.005f) * 0.5f * (float)Math.Cos(azimuth);
            float pinY = 0.004f + band * 0.5f;
            Add(pieces, "pin-rim", Slot.Hat, pinX, pinY, pinZ,
                0.013f, 0.014f, 0.014f, "brass").Sphere = true;
            Add(pieces, "pin-enamel", Slot.Hat, pinX + 0.004f, pinY, pinZ + 0.002f,
                0.008f, 0.008f, 0.008f, "enamel").Sphere = true;
        }

        private static void PlaceHat(List<Piece> pieces, int first, float brimY, float brimZ, float pitch)
        {
            double angle = pitch * Math.PI / 180.0;
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            for (int i = first; i < pieces.Count; i++)
            {
                Piece part = pieces[i];
                float y = part.Y, z = part.Z;
                part.Y = brimY + c * y - s * z;
                part.Z = brimZ + s * y + c * z;
                part.Pitch = pitch;
                if (part.Yaw == 0f) continue;

                // Convert Rx(pitch) Ry(local yaw) to Unity's Z-X-Y Euler order.
                double yaw = part.Yaw * Math.PI / 180.0;
                const double deg = 180.0 / Math.PI;
                part.Pitch = (float)(Math.Asin(s * Math.Cos(yaw)) * deg);
                part.Yaw = (float)(Math.Atan2(Math.Sin(yaw), c * Math.Cos(yaw)) * deg);
                part.Roll = (float)(Math.Atan2(s * Math.Sin(yaw), c) * deg);
            }
        }

        private static void AddAccessories(List<Piece> pieces)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Strip(pieces, "pendant-cord", Slot.Body, side, 0.071f, 1.342f, 0.141f,
                    0.004f, 1.255f, 0.144f, 0.004f, 0.004f, 10f, "metal");
                Add(pieces, "cord-stud", Slot.Body, side * 0.071f, 1.342f, 0.142f,
                    0.012f, 0.012f, 0.008f, "brass").Sphere = true;
                Add(pieces, "belt-loop", Slot.Body, side * 0.093f, BeltY, 0.125f,
                    0.015f, 0.046f, 0.022f, "leather-edge").Yaw = side * 12f;
            }

            Add(pieces, "pendant-bail", Slot.Body, 0f, PendantY + 0.042f, PendantZ,
                0.015f, 0.016f, 0.010f, "brass").Sphere = true;
            Add(pieces, "pendant-inlay", Slot.Body, 0f, PendantY + 0.042f, PendantZ + 0.005f,
                0.007f, 0.008f, 0.004f, "enamel").Sphere = true;
            Add(pieces, "cross-upright-rim", Slot.Body, 0f, PendantY, PendantZ - 0.003f,
                0.016f, 0.081f, 0.007f, "brass");
            Add(pieces, "cross-arm-rim", Slot.Body, 0f, PendantY + 0.012f, PendantZ - 0.002f,
                0.057f, 0.015f, 0.007f, "brass");
            Add(pieces, "cross-upright", Slot.Body, 0f, PendantY, PendantZ + 0.002f,
                0.011f, 0.076f, 0.005f, "cross-glow");
            Add(pieces, "cross-arms", Slot.Body, 0f, PendantY + 0.012f, PendantZ + 0.003f,
                0.052f, 0.010f, 0.005f, "cross-glow");

            // Continuous oval under the front facing, also used to locate the bottle straps.
            Add(pieces, "belt-wrap", Slot.Body, 0f, BeltY, BeltCenterZ,
                BeltRadiusX * 2f, 0.036f, BeltRadiusZ * 2f, "leather").Cylinder = true;
            Add(pieces, "belt-front", Slot.Body, 0f, BeltY, 0.120f,
                0.202f, 0.037f, 0.023f, "leather");
            for (int side = -1; side <= 1; side += 2)
            {
                Add(pieces, "buckle-bar", Slot.Body, 0f, BeltY + side * 0.015f, 0.136f,
                    0.046f, 0.005f, 0.008f, side > 0 ? "gold-edge" : "brass");
                Add(pieces, "belt-rivet", Slot.Body, side * 0.093f, BeltY, 0.136f,
                    0.008f, 0.008f, 0.005f, "gold-edge").Sphere = true;
                Add(pieces, "buckle-side", Slot.Body, side * 0.022f, BeltY, 0.136f,
                    0.005f, 0.030f, 0.008f, "brass");
                for (int hem = -1; hem <= 1; hem += 2)
                {
                    Add(pieces, "belt-stitch", Slot.Body, side * 0.063f, BeltY + hem * 0.013f, 0.132f,
                        0.053f, 0.002f, 0.002f, "leather-edge");
                }
            }
            for (int hole = 0; hole < 3; hole++)
                Add(pieces, "belt-hole", Slot.Body, 0.039f + hole * 0.015f, BeltY, 0.132f,
                    0.005f, 0.005f, 0.002f, "leather-shadow").Sphere = true;
            Add(pieces, "buckle-pin", Slot.Body, 0.008f, BeltY, 0.140f,
                0.027f, 0.003f, 0.004f, "brass");

            Strip(pieces, "tool-strap", Slot.Body, -1, 0.149f, BeltY, 0.065f,
                0.149f, BeltY - 0.028f, 0.116f, 0.020f, 0.011f, 0f, "leather");
            Add(pieces, "tool-loop", Slot.Body, -0.147f, BeltY - 0.028f, 0.116f,
                0.105f, 0.026f, 0.023f, "leather").Yaw = -17f;
            Add(pieces, "scalpel-handle", Slot.Body, -0.116f, BeltY - 0.066f, 0.137f,
                0.014f, 0.073f, 0.013f, "metal").Roll = -9f;
            Add(pieces, "scalpel-cover", Slot.Body, -0.123f, BeltY - 0.111f, 0.137f,
                0.022f, 0.046f, 0.019f, "leather").Roll = -9f;
            Add(pieces, "forceps-shaft", Slot.Body, -0.158f, BeltY - 0.081f, 0.128f,
                0.013f, 0.097f, 0.012f, "metal").Roll = 6f;
            for (int finger = 0; finger < 2; finger++)
            {
                float x = -0.173f + finger * 0.018f;
                Add(pieces, "forceps-grip", Slot.Body, x, BeltY - 0.025f, 0.128f,
                    0.021f, 0.024f, 0.012f, "metal").Sphere = true;
                Add(pieces, "forceps-grip-inset", Slot.Body, x, BeltY - 0.025f, 0.134f,
                    0.011f, 0.014f, 0.002f, "leather").Sphere = true;
            }
            Add(pieces, "probe-shaft", Slot.Body, -0.190f, BeltY - 0.065f, 0.107f,
                0.009f, 0.088f, 0.010f, "metal").Roll = 13f;

            AddVial(pieces, 0.076f, BeltY - 0.078f, 0.142f, 0.032f, 0.061f, "amber");
            AddVial(pieces, 0.117f, BeltY - 0.071f, 0.130f, 0.031f, 0.053f, "green-glass");
            AddVial(pieces, 0.153f, BeltY - 0.081f, 0.113f, 0.029f, 0.052f, "amber");
        }

        private const float BeltRadiusX = 0.190f;
        private const float BeltRadiusZ = 0.156f;
        private const float BeltCenterZ = -0.026f;

        private static void AddVial(List<Piece> pieces, float x, float y, float z, float diameter, float height, string tint)
        {
            float u = x / BeltRadiusX;
            float anchor = BeltCenterZ + BeltRadiusZ * (float)Math.Sqrt(1f - u * u);
            Strip(pieces, "vial-hanger", Slot.Body, 1, x, BeltY + 0.005f, anchor - 0.004f,
                x, y - 0.008f, z - diameter * 0.44f, 0.012f, 0.009f, 0f, "leather");
            Add(pieces, "vial-body", Slot.Body, x, y - 0.003f, z, diameter, height - 0.009f, diameter, tint).Cylinder = true;
            Add(pieces, "vial-shoulder", Slot.Body, x, y + height * 0.5f - 0.010f, z,
                diameter, 0.021f, diameter, tint).Sphere = true;
            Add(pieces, "vial-neck", Slot.Body, x, y + height * 0.5f, z,
                diameter * 0.53f, 0.014f, diameter * 0.53f, tint).Cylinder = true;
            Add(pieces, "vial-cap", Slot.Body, x, y + height * 0.5f + 0.008f, z,
                diameter * 0.66f, 0.010f, diameter * 0.66f, "brass").Cylinder = true;
            Add(pieces, "vial-tie", Slot.Body, x, y - 0.007f, z,
                diameter + 0.002f, 0.010f, diameter + 0.002f, "leather").Cylinder = true;
            Add(pieces, "glass-lip", Slot.Body, x, y + height * 0.5f + 0.002f, z,
                diameter * 0.68f, 0.003f, diameter * 0.68f, "leather-shadow").Cylinder = true;
            Add(pieces, "glass-catch", Slot.Body, x - diameter * 0.30f, y + 0.010f, z + diameter * 0.395f,
                0.0025f, height * 0.33f, 0.003f, tint == "amber" ? "honey" : "sea-glass").Sphere = true;
            Add(pieces, "vial-label", Slot.Body, x, y + 0.005f, z + diameter * 0.48f,
                diameter * 0.53f, 0.009f, 0.003f, "paper");
        }

        private static void AddFront(List<Piece> pieces, int side)
        {
            // Recess the facing into the concave chest below the stock shoulder mantle.
            Strip(pieces, "lapel-facing", Slot.Body, side, 0.094f, 1.332f, 0.107f,
                0.026f, 1.083f, 0.115f, 0.036f, 0.032f, 15f, "robe");
            Strip(pieces, "lapel", Slot.Body, side, 0.098f, 1.347f, 0.125f,
                0.026f, 1.079f, 0.129f, 0.039f, 0.011f, 14f, "lapel");
            Strip(pieces, "lapel-edge", Slot.Body, side, 0.077f, 1.328f, 0.135f,
                0.011f, 1.087f, 0.139f, 0.003f, 0.003f, 14f, "cloth-edge");
            Strip(pieces, "collar-leaf", Slot.Body, side, 0.126f, 1.391f, 0.093f,
                0.057f, 1.319f, 0.144f, 0.038f, 0.023f, 23f, "binding").Sphere = true;
            Strip(pieces, "lapel-return", Slot.Body, side, 0.101f, 1.334f, 0.129f,
                0.036f, 1.090f, 0.133f, 0.013f, 0.009f, 32f, "binding").Sphere = true;
            Strip(pieces, "collar-edge", Slot.Body, side, 0.105f, 1.379f, 0.116f,
                0.065f, 1.339f, 0.146f, 0.004f, 0.004f, 23f, "cloth-edge").Sphere = true;
            // Continue the facing along the stock robe, opening at the front vent.
            Strip(pieces, "placket", Slot.Body, side, 0.023f, 1.103f, 0.124f,
                0.017f, 0.652f, 0.124f, 0.034f, 0.013f, 9f, "robe");
            Strip(pieces, "skirt-facing", Slot.Body, side, 0.017f, 0.656f, 0.124f,
                0.031f, 0.214f, 0.133f, 0.032f, 0.012f, 10f, "robe");
            Strip(pieces, "placket-cord", Slot.Body, side, 0.037f, 1.075f, 0.129f,
                0.031f, 0.656f, 0.129f, 0.003f, 0.003f, 9f, "piping");
            Strip(pieces, "skirt-cord", Slot.Body, side, 0.031f, 0.657f, 0.129f,
                0.044f, 0.216f, 0.138f, 0.003f, 0.003f, 10f, "piping");
            Strip(pieces, "skirt-crease", Slot.Body, side, 0.082f, 0.836f, 0.099f,
                0.114f, 0.229f, 0.101f, 0.030f, 0.018f, 23f, "coat-shadow").Sphere = true;
            Strip(pieces, "pocket-mouth", Slot.Body, side, 0.132f, 0.857f, 0.087f,
                0.078f, 0.779f, 0.108f, 0.020f, 0.009f, 26f, "binding");
            Strip(pieces, "pocket-lip", Slot.Body, side, 0.126f, 0.859f, 0.096f,
                0.072f, 0.781f, 0.116f, 0.004f, 0.004f, 26f, "piping");
            // End the facing inside the sleeve head. The inner part of the
            // stock shoulder projects further forward than the outer edge.
            Strip(pieces, "shoulder-facing", Slot.Body, side, 0.100f, 1.406f, 0.095f,
                0.152f, 1.366f, 0.095f, 0.021f, 0.013f, 21f, "binding").Sphere = true;
            Add(pieces, "shoulder-button", Slot.Body, side * 0.118f, 1.392f, 0.102f,
                0.012f, 0.012f, 0.007f, "clasp").Sphere = true;
        }

        private static void AddCape(List<Piece> pieces, int side)
        {
            // Anchor the mantle, its piping and clasp to the coat. Only the cloth
            // below it moves. The adjacent sections overlap at each bend.
            Strip(pieces, "shoulder-yoke", Slot.Body, side, -0.009f, 1.378f, -0.228f,
                0.153f, 1.307f, -0.213f, 0.075f, 0.024f, -9f, "binding");
            Strip(pieces, "mantle-fold", Slot.Body, side, 0.008f, 1.383f, -0.233f,
                0.144f, 1.321f, -0.220f, 0.048f, 0.024f, -10f, "cape-fold").Sphere = true;
            Strip(pieces, "yoke-piping", Slot.Body, side, -0.001f, 1.340f, -0.241f,
                0.139f, 1.279f, -0.228f, 0.005f, 0.005f, -9f, "piping");
            Add(pieces, "mantle-stud", Slot.Body, side * 0.118f, 1.314f, -0.235f,
                0.014f, 0.014f, 0.009f, "clasp").Sphere = true;

            Slot hem = side < 0 ? Slot.HemLeft : Slot.HemRight;
            Slot tail = side < 0 ? Slot.TailLeft : Slot.TailRight;
            Drape(pieces, Slot.Cape, side, 1.370f, 0.166f, -0.225f, 0.727f, 0.210f, -0.229f);
            Drape(pieces, hem, side, 0.806f, 0.204f, -0.226f, 0.391f, 0.251f, -0.253f);
            Drape(pieces, tail, side, 0.468f, 0.242f, -0.247f, 0.158f, 0.305f, -0.288f);
        }

        private static void Drape(List<Piece> pieces, Slot slot, int side,
            float y0, float w0, float z0, float y1, float w1, float z1)
        {
            bool end = slot == Slot.TailLeft || slot == Slot.TailRight;
            bool upper = slot == Slot.Cape;
            float w = Math.Max(w0, w1);
            float inset = upper ? 0.048f : 0f;
            float fall = end ? 0.024f : 0f;
            Strip(pieces, "cape-center", slot, side, w0 * 0.155f, y0, z0,
                w1 * 0.155f, y1 + fall * 0.35f, z1, w * 0.40f, 0.014f, -5f, "cape");
            Strip(pieces, "cape-fold", slot, side, w0 * 0.481f, y0 - inset * 0.5f, z0 + 0.010f,
                w1 * 0.481f, y1, z1 + 0.012f, w * 0.39f, 0.014f, -11f, "cape-fold");
            Strip(pieces, "cape-side", slot, side, w0 * 0.811f, y0 - inset, z0 + 0.031f,
                w1 * 0.811f, y1 + fall, z1 + 0.039f, w * 0.406f, 0.014f, -20f, "cape");
            Strip(pieces, "raised-fold", slot, side, w0 * 0.305f, y0 - 0.008f, z0 + 0.002f,
                w1 * 0.305f, y1 + 0.007f, z1 + 0.002f, w * 0.21f, 0.030f, -8f, "cape-ridge").Sphere = true;
            Strip(pieces, "recessed-fold", slot, side, w0 * 0.654f, y0 - inset, z0 + 0.010f,
                w1 * 0.654f, y1 + fall, z1 + 0.013f, w * 0.080f, 0.014f, -14f, "cape-shadow").Sphere = true;
            Strip(pieces, "cape-binding", slot, side, w0 * 0.974f, y0 - inset, z0 + 0.035f,
                w1 * 0.974f, y1 + fall + 0.008f, z1 + 0.048f, 0.012f, 0.009f, -20f, "cape-seam");
            if (!upper)
                Strip(pieces, "lining-return", slot, side, w0 * 0.945f, y0, z0 + 0.053f,
                    w1 * 0.970f, y1 + fall + 0.006f, z1 + 0.064f, 0.026f, 0.009f, -20f, "lining");
        }

        private static Piece Strip(List<Piece> pieces, string name, Slot slot, int side,
            float topX, float topY, float topZ, float bottomX, float bottomY, float bottomZ,
            float width, float thickness, float yaw, string tint)
        {
            float dx = (topX - bottomX) * side;
            float dy = topY - bottomY;
            float dz = topZ - bottomZ;
            Piece piece = Add(pieces, name, slot, (topX + bottomX) * 0.5f * side,
                (topY + bottomY) * 0.5f, (topZ + bottomZ) * 0.5f,
                width, (float)Math.Sqrt(dx * dx + dy * dy + dz * dz), thickness, tint);
            piece.Yaw = yaw * side;
            double angle = piece.Yaw * Math.PI / 180.0;
            double localX = dx * Math.Cos(angle) - dz * Math.Sin(angle);
            double localZ = dx * Math.Sin(angle) + dz * Math.Cos(angle);
            piece.Roll = (float)(-Math.Atan2(localX, Math.Sqrt(dy * dy + localZ * localZ)) * 180.0 / Math.PI);
            piece.Pitch = (float)(Math.Atan2(localZ, dy) * 180.0 / Math.PI);
            return piece;
        }

        private static Piece Add(List<Piece> pieces, string name, Slot slot,
            float x, float y, float z, float width, float height, float depth, string tint)
        {
            var piece = new Piece
            {
                Name = name, Slot = slot, X = x, Y = y, Z = z,
                SX = width, SY = height, SZ = depth, Tint = tint
            };
            pieces.Add(piece);
            return piece;
        }
    }
}
