using System;

namespace RainControl;

// 从远处连绵的雨幕到偶尔落在窗沿的水珠，全部合成在同一个环形缓冲区。
internal static class RainSound
{
    private const int Seconds = 17;

    internal static float[] Create(int sampleRate)
    {
        if (sampleRate < 8000 || sampleRate > 192000)
            throw new ArgumentOutOfRangeException(nameof(sampleRate));

        var samples = new float[sampleRate * Seconds];
        var random = new Random(1729);
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (float)(random.NextDouble() * 2 - 1);

        // 用循环末尾的噪声预热滤波器，让首尾的低频也平滑相接。
        double fine = 0, wash = 0, low = 0, air = 0;
        double Pole(double hz) => 1 - Math.Exp(-2 * Math.PI * hz / sampleRate);
        double highCut = Pole(3550), mid = Pole(1480), warm = Pole(455), lowCut = Pole(135);
        for (int i = -sampleRate / 8; i < samples.Length; i++)
        {
            fine += highCut * (samples[i < 0 ? samples.Length + i : i] - fine);
            wash += mid * (fine - wash);
            low += warm * (wash - low);
            air += lowCut * (low - air);
            if (i >= 0)
                samples[i] = (float)(0.29 * (wash - low) + 0.64 * (low - air));
        }

        // 远处的碎雨、近处短促的溅落声和稀疏的窗沿回响。
        for (int i = 0; i < Seconds * 280; i++)
            Drop(samples, sampleRate, random, 1150, 3250, 0.007, 0.21, false);
        for (int i = 0; i < Seconds * 38; i++)
            Drop(samples, sampleRate, random, 680, 2170, 0.011, 0.395, false);
        for (int i = 0; i < Seconds * 4; i++)
            Drop(samples, sampleRate, random, 530, 1710, 0.021, 0.54, true);

        // 两条缓慢起伏的包络正好在循环边界闭合。
        double energy = 0, peak = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double phase = 2 * Math.PI * i / samples.Length;
            double swell = 1 + 0.09 * Math.Sin(phase * 2) + 0.045 * Math.Sin(phase * 5 + 0.73);
            double value = samples[i] *= (float)swell;
            energy += value * value;
            peak = Math.Max(peak, Math.Abs(value));
        }

        float gain = (float)Math.Min(0.1 / Math.Sqrt(energy / samples.Length), 0.79 / peak);
        for (int i = 0; i < samples.Length; i++) samples[i] *= gain;

        // 把接缝放在相邻样本都接近零的位置，减少从静音开始时的脉冲。
        int seam = 0;
        for (int i = 1; i < sampleRate / 8; i++)
        {
            if (Math.Abs(samples[i]) + Math.Abs(samples[i - 1]) >= 0.002f) continue;
            seam = i;
            break;
        }
        if (seam > 0)
        {
            Array.Reverse(samples, 0, seam);
            Array.Reverse(samples, seam, samples.Length - seam);
            Array.Reverse(samples);
        }
        return samples;
    }

    private static void Drop(float[] mix, int rate, Random rng, double lo, double hi,
        double decay, double level, bool close)
    {
        int pos = rng.Next(mix.Length);
        double hz = Math.Min(0.40 * rate, lo + rng.NextDouble() * (hi - lo));
        double step = 2 * Math.PI * hz / rate;
        double q = 0.85 + 2.4 * rng.NextDouble();
        double alpha = Math.Sin(step) / (2 * q);
        double b = alpha / (1 + alpha);
        double a1 = 2 * Math.Cos(step) / (1 + alpha);
        double a2 = (alpha - 1) / (1 + alpha);
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        double strength = level * (0.30 + 0.70 * rng.NextDouble());
        double life = rate * decay * (0.6 + 0.8 * rng.NextDouble());
        double fall = Math.Exp(-1 / life), rise = Math.Exp(-18 / life);
        double tail = 1, attack = 1;
        int count = (int)(life * 6);
        for (int i = 0; i < count; i++)
        {
            // 每滴水有独立的带通共振，极近处才叠加稍微上扬的水滴音。
            double x = 2 * rng.NextDouble() - 1;
            double y = b * (x - x2) + a1 * y1 + a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            if (close) y += 0.255 * Math.Sin(step * i * (1 + 0.037 * i / life)) * tail;
            mix[pos] += (float)(strength * tail * (1 - attack) * y);
            if (++pos == mix.Length) pos = 0;
            attack *= rise;
            tail *= fall;
        }
    }
}
