using System;

namespace MotionLabSL.Core
{
    /// <summary>
    /// 面向 SCP:SL 6~12Hz HUD 渲染优化的物理缓动函数库（内置 NaN/Infinity 全防御）。
    /// </summary>
    public static class Easing
    {
        public static float Clamp01(float t)
        {
            if (float.IsNaN(t) || float.IsInfinity(t)) return 0f;
            return t < 0f ? 0f : (t > 1f ? 1f : t);
        }

        internal static float SmoothStep(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static int SafeFontSize(float size, int min = 12, int max = 36)
        {
            if (float.IsNaN(size) || float.IsInfinity(size)) return min;
            int v = (int)Math.Round(size);
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        /// <summary>快进慢停：最适合 HUD 展开、列表滑入与血条追赶。</summary>
        public static float EaseOutExpo(float t)
        {
            t = Clamp01(t);
            return t >= 1f ? 1f : 1f - (float)Math.Pow(2f, -10f * t);
        }

        /// <summary>轻度弹簧过冲：最适合灵动岛形态切换与成功对勾弹入。</summary>
        public static float EaseOutBack(float t, float overshoot = 1.55f)
        {
            t = Clamp01(t);
            float c3 = overshoot + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + overshoot * x * x;
        }

        /// <summary>阻尼水平抖动 [-1, 1]：用于门禁权限拒绝、受击反馈。</summary>
        public static float DampedShake(float t, float cycles = 3.5f)
        {
            t = Clamp01(t);
            float decay = (1f - t) * (1f - t);
            return (float)Math.Sin(t * Math.PI * 2f * cycles) * decay;
        }

        /// <summary>柔和呼吸脉冲 [0, 1]：用于核弹警报、在线状态光点。</summary>
        public static float Pulse(float elapsedSeconds, float periodSeconds = 1.6f)
        {
            if (float.IsNaN(elapsedSeconds) || periodSeconds <= 0.01f) return 0.5f;
            float phase = (elapsedSeconds % periodSeconds) / periodSeconds;
            return 0.5f - 0.5f * (float)Math.Cos(phase * Math.PI * 2f);
        }
    }

    /// <summary>
    /// 子步进（Sub-Stepped）无条件稳定二阶阻尼弹簧求解器：
    /// 即使渲染帧率低至 6Hz（dt=0.167s），内部也会自动拆分为 ≤10ms 的物理子步，
    /// 彻底杜绝大步长显式欧拉积分发散爆炸导致的 NaN / 字体异常。
    /// </summary>
    public sealed class SpringValue
    {
        public float Current { get; private set; }
        public float Target { get; set; }
        public float Velocity { get; private set; }

        public float Stiffness { get; set; }
        public float Damping { get; set; }

        public SpringValue(float initial, float stiffness = 180f, float damping = 20f)
        {
            Current = float.IsNaN(initial) ? 0f : initial;
            Target = Current;
            Stiffness = Math.Max(1f, stiffness);
            Damping = Math.Max(1f, damping);
        }

        public bool IsSettled(float epsilon = 0.008f)
        {
            if (float.IsNaN(Current) || float.IsInfinity(Current) || float.IsNaN(Velocity) || float.IsInfinity(Velocity))
                return true;
            return Math.Abs(Target - Current) < epsilon && Math.Abs(Velocity) < epsilon;
        }

        public float Step(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
                return Current;

            // 单帧最大推进 0.25s，内部按 <= 0.01s（100Hz）子步进半隐式欧拉积分，绝对稳定
            float remaining = Math.Min(dt, 0.25f);
            const float maxSubDt = 0.01f;

            while (remaining > 0f)
            {
                float h = remaining > maxSubDt ? maxSubDt : remaining;
                remaining -= h;

                float acceleration = (Target - Current) * Stiffness - Velocity * Damping;
                Velocity += acceleration * h;
                Current += Velocity * h;

                if (float.IsNaN(Current) || float.IsInfinity(Current) || float.IsNaN(Velocity) || float.IsInfinity(Velocity))
                {
                    Snap(Target);
                    return Current;
                }
            }

            if (IsSettled())
            {
                Current = Target;
                Velocity = 0f;
            }

            return Current;
        }

        public void Snap(float value)
        {
            Current = Target = (float.IsNaN(value) || float.IsInfinity(value)) ? 0f : value;
            Velocity = 0f;
        }
    }
}
