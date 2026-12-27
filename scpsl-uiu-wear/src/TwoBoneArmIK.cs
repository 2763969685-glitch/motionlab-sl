#nullable enable annotations
// GOC adaptation of the local SkinOverlay action template.
using UnityEngine;

namespace UiuMotion;

/// <summary>
/// 精确两骨解析逆向运动学（Analytical 2-Bone IK）：
/// 针对本插件手臂骨骼约定（UpperArm / Forearm 均沿局部 -Y 向下延伸，肘部屈曲绕局部 -X 向前，护肘在局部 -Z），
/// </summary>
public static class TwoBoneArmIK
{
    public const float UpperArmLength = 0.287f;
    public const float ForearmLength = 0.279f;

    /// <summary>
    /// 在 Torso 局部坐标系中解算单侧手臂的 (UpperArmEuler, ForearmEuler)。
    /// </summary>
    public static void Solve(
        Vector3 shoulderLocal,
        Vector3 handTargetLocal,
        Vector3 elbowPoleLocal,
        out Vector3 upperArmEuler,
        out Vector3 forearmEuler,
        float l1 = UpperArmLength,
        float l2 = ForearmLength)
    {
        Vector3 toTarget = handTargetLocal - shoulderLocal;
        float dist = toTarget.magnitude;
        if (dist < 0.001f)
        {
            upperArmEuler = Vector3.zero;
            forearmEuler = Vector3.zero;
            return;
        }

        float minReach = Mathf.Abs(l1 - l2) + 0.025f;
        float maxReach = (l1 + l2) - 0.006f;
        float d = Mathf.Clamp(dist, minReach, maxReach);
        Vector3 dir = toTarget / dist;

        // 余弦定理求肘关节在 shoulder->target 方向上的投影距离 x 与垂直高度 h
        float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
        float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));

        Vector3 polePerp = elbowPoleLocal - dir * Vector3.Dot(elbowPoleLocal, dir);
        if (polePerp.sqrMagnitude < 0.0001f)
            polePerp = Vector3.Cross(dir, Vector3.up);
        if (polePerp.sqrMagnitude < 0.0001f)
            polePerp = Vector3.right;
        polePerp.Normalize();

        Vector3 elbow = shoulderLocal + dir * x + polePerp * h;

        Vector3 upperDir = (elbow - shoulderLocal).normalized;
        Vector3 foreDir = (handTargetLocal - elbow).normalized;

        // 本骨架约定：UpperArm 局部 -Y = upperDir（故局部 +Y = -upperDir），
        // 局部 +X = 肘关节铰链轴 Cross(foreDir, upperDir)（Unity 左手系下 Cross(+Z, -Y) = +X），
        // 局部 +Z = 前屈平面内前向 Cross(hinge, +Y)，保证局部 -Z 护肘精准朝向肘尖外侧！
        Vector3 up = -upperDir;
        Vector3 hinge = Vector3.Cross(foreDir, upperDir);
        if (hinge.sqrMagnitude < 0.0001f)
            hinge = Vector3.Cross(upperDir, polePerp);
        hinge.Normalize();

        Vector3 fwd = Vector3.Cross(hinge, up).normalized;
        Quaternion upperRot = Quaternion.LookRotation(fwd, up);

        // 前臂只需绕局部 -X 弯曲恰好 bendDeg 即可精准指向 foreDir（零扭肘、零翻转）
        float bendDeg = Mathf.Clamp(Vector3.Angle(upperDir, foreDir), 4f, 138f);

        upperArmEuler = NormalizeEuler(upperRot.eulerAngles);
        forearmEuler = new Vector3(-bendDeg, 0f, 0f);
    }

    private static Vector3 NormalizeEuler(Vector3 e) =>
        new(WrapAngle(e.x), WrapAngle(e.y), WrapAngle(e.z));

    private static float WrapAngle(float a)
    {
        a %= 360f;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;
        return a;
    }
}
