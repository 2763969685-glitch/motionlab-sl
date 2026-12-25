using UnityEngine;
using Block = LabApi.Features.Wrappers.PrimitiveObjectToy;

public sealed partial class GocLive
{
    readonly Block[] sweepLine = new Block[5], targetCorners = new Block[8];
    LabApi.Features.Wrappers.LightSourceToy cursor;
    bool sweepParked;

    void ResetOpticsState()
    {
        shutterStage = -1;
        shutterEdgeId = -1;
        shutterHidden = false;
        sweepParked = false;
        System.Array.Clear(shutter, 0, shutter.Length);
    }

    void MapScope(Vector3 origin)
    {
        sweepParked = false;
        int[] ink = { 0xe1ffff, 0x40ceff, 0x319ad1, 0x236491, 0x17496c };
        for (int i = 0; i < 5; i++) sweepLine[i] = Moving(origin, P(.004f, .004f, .004f), ink[i]);
        for (int i = 0; i < 8; i++) targetCorners[i] = Moving(origin, P(.002f, .002f, .002f), i % 2 == 0 ? amber : 0xffdda5);
        cursor = Lamp(origin + P(0, 3, 0), 0x51dfff, 0, 9);
    }

    void Sweep(Vector3 o, float u, bool near)
    {
        float v = Ease(u, 0, near ? 1.32f : 1.85f);
        float lockOn = Settle(u, near ? .96f : 1.56f, near ? 1.68f : 2.54f);
        float f = Ease(u, 0, .21f) * (1 - Settle(u, near ? 1.18f : 1.69f, near ? 1.63f : 2.26f));
        float z = (near ? -13 : -22) * (1 - v), w = (near ? 17 : 31) * (1 - .68f * lockOn);
        if (f > .0001f || !sweepParked)
        {
            for (int i = 0; i < 5; i++)
            {
                float delay = i == 0 ? 0 : .054f + .118f * (i - 1);
                sweepLine[i].Position = o + P(0, 1.34f - i * .008f, z - delay);
                sweepLine[i].Scale = P(.006f + w * f, .008f + .044f * f, .005f + (i == 0 ? .077f : .103f) * f);
            }
            if (f <= .0001f && v >= 1f) sweepParked = true;
        }
        cursor.Position = o + P(0, 3.7f, z);
        cursor.Intensity = 42 * f + lockOn * (13 + 7 * Mathf.Sin(6 * u));
        float factor = 1 - .16f * lockOn;
        for (int j = 0; j < 4; j++)
        {
            float x = (j % 2 == 0 ? 1 : -1), sign = j < 2 ? 1 : -1;
            float r = (near ? 3.36f : 4.02f) * factor + .11f * Mathf.Sin(6 * u) * lockOn;
            var p = o + P(x * r, 1.285f, sign * r);
            float len = .02f + 1.04f * lockOn;
            targetCorners[j * 2].Position = p - P(x * len * .5f, 0, 0);
            targetCorners[j * 2 + 1].Position = p - P(0, 0, sign * len * .5f);
            targetCorners[j * 2].Scale = P(len, .076f, .13f);
            targetCorners[j * 2 + 1].Scale = P(.13f, .076f, len);
        }
    }

    // Consolidated 2-pivot shutter rig (was 6 moving primitives -> 2 moving pivots + 6 static children).
    // Keys by (stage, edgeId) so BOTH the vertical cut at 9.15 AND the lateral cut at 12.4
    // (which begins while still in stage 2!) cleanly construct and close their matching orientation.
    readonly Block[] shutter = new Block[2];
    int shutterStage = -1;
    int shutterEdgeId = -1;
    bool shutterHidden;

    void Aperture(float t)
    {
        int edgeId = t < 10.7f ? 0 : 1;
        float edge = edgeId == 0 ? 9.15f : 12.4f;
        float d = t - edge;
        if (d < -.54f || d > .64f) return;
        var cam = Eye(t, out var q);
        bool create = shutterStage != stage || shutterEdgeId != edgeId || shutter[0] == null || shutter[0].IsDestroyed;
        bool lateral = edgeId == 1;
        float closed = Settle(d, -.49f, -.068f) - Settle(d, .085f, .61f);
        float gap = (lateral ? 5.05f : 3.27f) * (1 - closed) - .11f;
        bool hide = d > .575f;
        if (create)
        {
            // Hide any previous shutter pivots immediately if orientation changed within the same stage.
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                if (shutter[sideIdx] != null && !shutter[sideIdx].IsDestroyed)
                    shutter[sideIdx].Scale = Vector3.one * .001f;
            }
            shutterStage = stage;
            shutterEdgeId = edgeId;
            shutterHidden = false;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                int s = sideIdx == 0 ? -1 : 1;
                var pivotPos = cam + q * P(lateral ? s * gap : 0, lateral ? 0 : s * gap, 3.2f);
                var piv = shutter[sideIdx] = Make(pivotPos, hide ? Vector3.one * .001f : Vector3.one, navy, q, moving: true, pivot: true);
                piv.MovementSmoothing = 0;
                for (int k = 0; k < 3; k++)
                {
                    float length = k == 0 ? 7f : k == 1 ? .104f : .019f;
                    float localOff = s * (.5f * length + (k == 1 ? .027f : 0f));
                    var localPos = P(lateral ? localOff : 0, lateral ? 0 : localOff, -.03f * k);
                    var dim = lateral ? P(length, 10f, .013f) : P(16f, length, .013f);
                    Make(localPos, dim, k == 0 ? 0x020b15 : k == 1 ? 0x176087 : 0x81e5ff, Quaternion.identity, parent: piv.Transform);
                }
            }
            if (hide) shutterHidden = true;
        }
        else if (!shutterHidden)
        {
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                int s = sideIdx == 0 ? -1 : 1;
                var piv = shutter[sideIdx];
                if (hide)
                {
                    piv.Scale = Vector3.one * .001f;
                }
                else
                {
                    piv.Position = cam + q * P(lateral ? s * gap : 0, lateral ? 0 : s * gap, 3.2f);
                    piv.Rotation = q;
                }
            }
            if (hide) shutterHidden = true;
        }
    }
}
