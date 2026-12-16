using UnityEngine;

namespace SkyDuel;

// Flight-only trim. Patterns stays generated from the original Lite schematics.
internal static class Airframe
{
    internal const int PartCount = 14;

    // Coordinates precede the rig's .19 scale and 180 degree turn. The axis of
    // each exhaust points along +Z. Keep the effect just clear of the last disc.
    private readonly struct Exhaust
    {
        internal readonly Vector3[] Origins;
        internal readonly float Diameter, StartZ;

        internal Exhaust(float x, float y, float startZ, float endZ, float diameter)
        {
            Origins = x == 0
                ? new[] { new Vector3(0, y, endZ) }
                : new[] { new Vector3(-x, y, endZ), new Vector3(x, y, endZ) };
            Diameter = diameter;
            StartZ = startZ;
        }
    }

    // S02 and S04 need longer sleeves to clear their elliptical housings.
    // On the four-port models only the large outer pair carries trails.
    private static readonly Exhaust[] Ports =
    {
        new(1.165f,  .056f, 3.88f, 4.55f, 1.18f), // S01
        new(1.290f,  .055f, 2.36f, 3.46f, 1.05f), // S02
        new(2.238f,  .019f, 3.12f, 3.98f, 1.36f), // S03
        new(1.497f, -.105f, 3.29f, 4.56f, 1.14f), // S04
        new(0,      -.032f, 2.88f, 3.66f, 1.66f), // G01
        new(1.722f,  .055f, 4.70f, 5.32f, 1.12f), // G02
        new(3.526f, -.122f, 3.47f, 4.24f, 1.66f), // G03
        new(0,       .080f, 4.96f, 5.64f, 1.19f), // G04
    };

    // Shared between seats. Consumers transform copies of the local positions.
    internal static Vector3[] Nozzles(int model) => Ports[model].Origins;

    private static void Sleeves(Kit k, Exhaust port, bool goc)
    {
        var axis = new Vector3(90, 0, 0);
        float d = port.Diameter;
        foreach (var p in port.Origins)
        {
            // Unity cylinders are two units tall. Overlap the rings slightly
            // along their axis so the layered face stays solid at oblique angles.
            float depth = (p.z - .19f - port.StartZ) * .5f;
            k.Cylinder(p - Vector3.forward * (.19f + depth), new Vector3(d, depth, d),
                goc ? "559dc8" : "98a0a6", axis);
            k.Cylinder(p - Vector3.forward * .15f, new Vector3(.86f*d, .06f, .86f*d),
                goc ? "07192b" : "11161d", axis);
            k.Cylinder(p - Vector3.forward * .07f, new Vector3(.63f*d, .04f, .63f*d),
                goc ? "5cf3ff" : "f3fbff", axis);
        }
    }

    private static void Canopy(Kit k, bool goc, float y, float z, float w, float h, float length)
    {
        // The dark canopy in Patterns forms the lower seal. A bright forward
        // band and a smaller smoked lens leave that seal exposed at the back.
        k.Cylinder(new Vector3(0, y + .14f*h, z - .10f*length),
            new Vector3(w, .037f*length, 1.16f*h), goc ? "91daff" : "e2e6e7", new Vector3(90, 0, 0));
        k.Ball(new Vector3(0, y + .22f*h, z + .06f*length),
            new Vector3(.89f*w, .84f*h, .84f*length), goc ? "227cb1" : "58656e");
    }

    internal static void Finish(Kit k, int model)
    {
        bool goc = model >= 4;
        Sleeves(k, Ports[model], goc);

        void Wing(float x, float y, float z, float tx, float ty, float tz, float w, float h, string paint)
        {
            for (int s = -1; s <= 1; s += 2)
                k.Beam(new Vector3(s*x, y, z), new Vector3(s*tx, ty, tz), w, h, paint);
        }

        switch (model)
        {
            case 0: // S01  Swept tips and a contrasting chevron across each fin.
                Canopy(k, goc, .695f, -1.950f, 1.111f, 1.050f, 3.290f);
                Wing(5.40f, .10f, 3.20f, 6.04f, 1.08f, 4.40f, .49f, .18f, "252a2f");
                Wing(5.87f, .82f, 4.08f, 6.16f, 1.27f, 4.62f, .53f, .21f, "ebedec");
                Wing(2.09f, 1.86f, 3.29f, 2.49f, 2.55f, 4.14f, .70f, .19f, "ebedec");
                break;
            case 1: // S02  Echo the forward sweep without closing the wing slots.
                // Raise the canopy above the rear ring in the chase view.
                Canopy(k, goc, .812f, -1.569f, 1.116f, 1.510f, 2.788f);
                Wing(4.45f, .33f, -1.25f, 5.12f, 1.35f, -2.67f, .63f, .19f, "333940");
                Wing(4.91f, 1.03f, -2.22f, 5.29f, 1.61f, -3.03f, .66f, .24f, "ebedec");
                Wing(2.36f, .29f, 3.02f, 3.38f, .37f, .82f, .38f, .16f, "85929e");
                break;
            case 2: // S03  Raised armour following the back of each circular guard.
                Canopy(k, goc, .910f, -1.963f, 1.776f, 1.123f, 3.023f);
                Wing(5.69f, .14f, 2.42f, 4.66f, .69f, 4.23f, .69f, .34f, "85929e");
                Wing(4.70f, .67f, 4.18f, 3.14f, 1.22f, 5.47f, .69f, .34f, "ebedec");
                Wing(3.17f, 1.22f, 5.45f, 3.07f, .17f, 5.51f, .53f, .42f, "566372");
                break;
            case 3: // S04  Tie the hexagonal side rotors into upswept cradles.
                Canopy(k, goc, .896f, -1.714f, 1.710f, 1.289f, 3.411f);
                Wing(2.68f, .27f, .20f, 4.96f, .73f, .20f, .65f, .27f, "333940");
                Wing(4.93f, .71f, .20f, 6.38f, 1.33f, 1.41f, .46f, .24f, "ebedec");
                Wing(6.24f, 1.27f, 1.29f, 6.68f, 1.99f, 1.74f, .48f, .25f, "566372");
                break;
            case 4: // G01  Each feather turns up separately at its own trailing edge.
                Canopy(k, goc, .812f, -1.704f, 1.276f, 1.088f, 3.151f);
                k.Beam(new Vector3(0, .72f, 1.17f), new Vector3(0, .81f, 2.80f), .33f, .18f, "91daff");
                Wing(6.80f, .79f, .28f, 7.61f, 1.64f, 1.08f, .98f, .24f, "91daff");
                Wing(5.59f, .60f, 1.70f, 6.41f, 1.27f, 2.59f, .92f, .24f, "429fd1");
                Wing(4.29f, .39f, 2.96f, 4.98f, .94f, 3.96f, .84f, .24f, "91daff");
                Wing(2.81f, .19f, 3.87f, 3.22f, .59f, 4.86f, .78f, .24f, "429fd1");
                break;
            case 5: // G02  Split, ice-tipped fins around the central hexagon.
                // Raise the canopy above the rear ring in the chase view.
                Canopy(k, goc, .828f, -.653f, 1.110f, 1.219f, 2.587f);
                Wing(2.45f, 1.80f, 3.56f, 2.87f, 2.60f, 5.13f, .61f, .19f, "91daff");
                Wing(2.29f, -1.15f, 3.44f, 2.66f, -1.72f, 4.54f, .52f, .19f, "91daff");
                Wing(3.33f, .08f, 3.01f, 4.67f, .94f, 4.62f, .58f, .21f, "268fcc");
                break;
            case 6: // G03  Chamfered shoulders and high outboard stabilisers.
                Canopy(k, goc, .804f, -2.330f, 2.742f, 1.054f, 2.879f);
                Wing(2.46f, 1.06f, -.86f, 3.58f, 1.09f, 1.93f, .40f, .15f, "91daff");
                Wing(4.46f, .93f, 1.38f, 5.49f, 2.11f, 3.28f, .94f, .43f, "123465");
                Wing(5.20f, 1.78f, 2.75f, 5.75f, 2.42f, 3.76f, .97f, .46f, "91daff");
                break;
            case 7: // G04  Open arches over the halo with a return at the tips.
                Canopy(k, goc, .836f, -3.404f, 1.454f, .970f, 2.520f);
                k.Cylinder(new Vector3(0, .573f, 3.94f), new Vector3(1.24f, .097f, 1.24f),
                    "91daff", Vector3.zero);
                Wing(3.02f, .19f, .16f, 3.66f, 1.53f, 1.91f, .45f, .24f, "268fcc");
                Wing(3.62f, 1.47f, 1.83f, 4.82f, 1.78f, 2.74f, .47f, .24f, "91daff");
                Wing(4.77f, 1.77f, 2.70f, 5.42f, .16f, 2.24f, .45f, .24f, "164c88");
                Wing(.68f, .42f, 3.62f, 1.49f, 1.34f, 5.05f, .39f, .23f, "268fcc");
                break;
        }
    }
}
