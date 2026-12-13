using System;

namespace EchoEntry;

// 《回响 07》原创乐谱与拟音。只处理数值，后台生成，不访问游戏对象。
// 游戏端使用相同乐谱的单声道下混，短片额外保留房间的左右声道。
internal sealed class EchoScore
{
    internal const int Rate = 48000;
    private const double Tau = 2 * Math.PI;
    private const int Length = 1270560; // 26.47 s
    private readonly float[] dry = new float[Length];
    private readonly float[] send = new float[Length];
    private readonly System.Random rng = new(707);

    internal float[] Render(bool stereo = false)
    {
        Overture();
        Transit();
        Foley();
        return Master(stereo);
    }

    private static double Hz(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);
    private static int At(double seconds) => (int)Math.Round(Rate * seconds);
    private double Random() => rng.NextDouble();

    private void Overture()
    {
        Noise(0, 9.8, 110, 2400, .064, .6, 1.8, .48);
        for (int i = 0; i < 1050; i++)
            Noise(Random() * 9.6, .009 + Random() * .035, 860, 2300 + Random() * 2200,
                .012 + Random() * .082, .001, .034, .22);

        Pad(.00, 3.15, .019, 42, 49, 56, 57, 61);
        Pad(2.32, 3.44, .020, 38, 45, 52, 57, 61);
        Pad(5.01, 2.86, .022, 45, 52, 56, 59, 61);
        Pad(7.23, 2.62, .020, 40, 47, 54, 56, 61);
        Pad(9.03, 1.58, .026, 37, 44, 53, 59, 62);

        // 开头的上方声部，在末尾重复时多留一个未解决的九度。
        Keys(.12, .102, 42, 49, 57, 61, 73);
        Key(1.29, 69, .107); Key(1.98, 68, .091);
        Keys(2.59, .098, 38, 45, 52, 61, 66);
        Key(3.55, 64, .077); Key(4.08, 69, .092); Key(4.67, 73, .102);
        Keys(5.33, .108, 45, 52, 59, 64, 71);
        Key(6.49, 73, .114); Key(6.87, 76, .074);
        Keys(7.41, .109, 40, 47, 56, 59, 68);
        Key(8.31, 71, .082); Key(8.82, 69, .086);
        Keys(9.14, .086, 37, 44, 59, 62, 68);
        Key(9.80, 65, .077);

        for (int n = 0; n < 3; n++)
        {
            double t = 2.59 + n * 2.41;
            Thump(t, .155, 1.23);
            Thump(t + .31, .089, .63);
        }
    }

    private void Transit()
    {
        // 120 BPM，以 10.93 秒为第一拍，末尾插入两拍的换气。
        int[] bass = { 30, 26, 33, 28, 30, 26, 25 };
        int[][] ch = {
            new[] { 54, 57, 61, 68 }, new[] { 50, 57, 61, 66 },
            new[] { 52, 57, 61, 71 }, new[] { 52, 56, 59, 66 },
            new[] { 54, 57, 61, 68 }, new[] { 50, 57, 64, 69 },
            new[] { 49, 56, 59, 65 }
        };
        int[] arp = { 0, 2, 1, 3, 2, 1, 2, 3 };
        for (int bar = 0; bar < bass.Length; bar++)
        {
            double t = 10.93 + 2 * bar;
            double strength = bar == 0 ? .72 : bar < 3 ? .88 : 1;
            double span = bar == 6 ? .91 : 2.06;
            Pad(t, span, .032 * strength, ch[bar]);
            Bass(t + .028, bass[bar], .62, .165 * strength);
            Bass(t + .755, bass[bar] + 12, .18, .114 * strength);
            if (bar < 6)
            {
                Bass(t + 1.03, bass[bar], .338, .167 * strength);
                Bass(t + 1.52, bass[bar], .33, .142 * strength);
            }
            int count = bar == 6 ? 4 : 8;
            for (int j = 0; j < count; j++)
            {
                double hit = t + j * .25;
                if (bar != 0 || j >= 4)
                {
                    int pitch = ch[bar][arp[j]] + 12;
                    double a = (j % 3 == 0 ? .066 : .040) * strength;
                    Pluck(hit, pitch, a);
                    Pluck(hit + .375, pitch, a * .33);
                }
                if (bar > 0) Hat(hit, (j % 2 == 1 ? .157 : .092) * strength, j == 5);
                if (bar >= 3 && (j == 3 || j == 5 || j == 7)) Hat(hit + .134, .089, false);
            }
            Kick(t, .50 * strength);
            if (bar >= 1) Snare(t + .50, .34 * strength);
            if (bar < 6)
            {
                Kick(t + (bar % 2 == 0 ? .75 : 1), .425 * strength);
                if (bar > 1) Kick(t + 1.25, .316);
                Snare(t + 1.50, .356 * strength);
            }
        }

        // 最高音留给城市掠过窗外的瞬间。
        Lead(12.93, 73, .69); Lead(13.68, 69, .42); Lead(14.22, 68, .52);
        Lead(14.93, 66, .96); Lead(16.19, 64, .32); Lead(16.53, 66, .31);
        Lead(16.93, 71, .65); Lead(17.67, 73, .55); Lead(18.42, 76, .43);
        Lead(18.93, 80, .61); Lead(19.68, 76, .42); Lead(20.17, 73, .58);
        Lead(20.93, 78, .65); Lead(21.68, 76, .36); Lead(22.19, 73, .55);
        Lead(22.93, 71, .33); Lead(23.29, 68, .32);
        Pad(23.89, 2.57, .027, 42, 49, 56, 57, 61);
        Keys(23.95, .120, 42, 49, 57, 61, 68, 73);
        Key(24.76, 69, .084); Key(25.16, 68, .078);
    }

    private void Foley()
    {
        // 递卡、翻面、三道触点依次亮起。
        Pass(.62, .52, .185);
        Click(.81, .32); Click(1.43, .17);
        Pass(2.16, .30, .32);
        Click(2.19, .44); Thump(2.205, .24, .65);
        for (int i = 0; i < 3; i++)
        {
            double t = 2.91 + i * .19;
            Click(t, .19);
            Tone(t, Hz(78 + i * 2), .039, .003, .22, .082, .95);
        }
        Pass(4.13, .48, .33);
        Click(4.16, .48); Click(4.224, .23);
        Thump(4.165, .29, 1.0);
        Pass(5.31, .4, .28);
        Noise(5.33, 1.95, 195, 1450, .143, .7, 1.27, .88);

        // 卡片翻正、激光扫描、两声确认。闪白前留出抽空感。
        Pass(7.4, .51, .41); Click(7.425, .54); Thump(7.4, .276, 1.17);
        Sweep(8.01, .72, 720, 2100, .023);
        for (int i = 0; i < 16; i++) Click(8.16 + i * .061, .065);
        Click(9.27, .28);
        Tone(9.27, Hz(88), .052, .002, .18, .066, .91);
        Tone(9.38, Hz(85), .066, .002, .26, .087, .91);
        Noise(9.64, 1.08, 450, 5870, .22, .98, .064, .20);
        Sweep(9.28, 1.38, 95, 722, .067);
        Click(10.43, .41); Click(10.506, .36);
        for (int i = At(10.57); i < At(10.93); i++)
        {
            float a = Math.Max(0f, (At(10.72) - i) / (float)At(.15));
            dry[i] *= a;
            send[i] *= a;
        }
        Strike(10.83, .61);
        Noise(11.14, 1.65, 52, 850, .325, .4, .69, .38);
        Click(11.54, .38); Click(11.89, .31); Click(12.44, .41);

        Pass(12.92, .28, .36); Strike(12.934, .38);
        for (int i = 0; i < 4; i++)
        {
            double t = 13.165 + i * .25;
            Click(t, .14); Tone(t, Hz(i % 2 == 0 ? 78 : 85), .046, .004, .127, .044, .72);
        }
        Pass(14.93, .63, .47); Strike(14.935, .56);
        Click(15.15, .45); Click(15.23, .39);
        Noise(15.05, 1.39, 850, 5100, .182, .091, 1.19, .47);
        for (int i = 0; i < 63; i++) Click(15.09 + Random() * 1.33, .05 + .22 * Random());

        // 车轮、隧道风压、两次近距离错车，最后一次制动落在片名上。
        Pass(17.35, .68, .46);
        Thump(17.36, .38, 1.08);
        Sweep(17.38, 1.18, 410, 168, .034);
        Sweep(19.48, .93, 594, 241, .045);
        Noise(17.20, 6.65, 86, 970, .31, 1.67, .36, .35);
        for (int i = 0; i < 25; i++)
        {
            double t = 17.44 + i * .250;
            Click(t, .112); Click(t + .062, .06);
        }
        Pass(18.77, .35, .241); Pass(20.13, .47, .57); Thump(20.14, .39, .91);
        Pass(21.68, .33, .30); Pass(22.65, .44, .29);
        Sweep(22.84, .9, 160, 670, .063);
        Noise(22.9, .92, 710, 5350, .22, .76, .06, .2);
        Strike(23.9, .66); Click(23.927, .52);
        Noise(24.25, 2.2, 240, 3100, .047, .34, 1.11, .56);
    }

    private void Keys(double time, double gain, params int[] notes)
    {
        for (int j = 0; j < notes.Length; j++)
            Key(time + j * .023 + Random() * .008, notes[j], gain * (j == notes.Length - 1 ? 1.25 : .77));
    }

    private void Key(double time, int note, double gain)
    {
        double hz = Hz(note);
        double decay = 1.04 * Math.Pow(260 / hz, .31);
        double[] partial = { .84, .54, .215, .104, .066, .039 };
        for (int p = 1; p <= partial.Length; p++)
        {
            double f = hz * p * (1 + .00019 * p * p);
            double life = decay / (1 + .59 * (p - 1));
            Tone(time, f, gain * partial[p - 1], .006, 3.9 * life, life, .88);
            if (p <= 2) Tone(time + .002, f * 1.0021, gain * partial[p - 1] * .40, .009,
                3.3 * life, life * .9, .83);
        }
        Noise(time, .039, 120, 1890, gain * .82, .001, .035, .9);
    }

    private void Pad(double time, double duration, double gain, params int[] notes)
    {
        foreach (int midi in notes)
        {
            double f = Hz(midi);
            Tone(time, f * .996, gain, .48, duration, 10, .64, .55);
            Tone(time, f * 1.003, gain, .67, duration, 10, .78, .49);
            Tone(time, f * 2.005, gain * .44, .39, duration, 6, .73, .52);
            Tone(time, f * 2.99, gain * .21, .93, duration, 6, .91, .44);
        }
    }

    private void Lead(double time, int note, double duration)
    {
        double hz = Hz(note);
        Tone(time, hz * .997, .060, .048, duration, 2, .9, .16);
        Tone(time, hz * 1.003, .050, .031, duration, 2, .84, .14);
        Tone(time, hz / 2, .066, .025, duration, 2, .73, .14);
        Tone(time, hz * 1.996, .021, .018, duration, .69, .75, .19);
        Tone(time, hz * 3.006, .012, .052, duration, .6, .75, .15);
        Tone(time + .375, hz, .023, .04, duration, .36, .72, .16);
    }

    private void Pluck(double time, int note, double gain)
    {
        double f = Hz(note);
        Tone(time, f, gain, .002, .45, .125, .75);
        Tone(time, f * 2.016, gain * .47, .002, .25, .061, .63);
        Tone(time, f * 3.01, gain * .18, .005, .16, .044, .68);
    }

    private void Bass(double time, int note, double duration, double gain)
    {
        double hz = Hz(note);
        Tone(time, hz, gain, .062, duration, 1.62, 0, .098);
        Tone(time, hz * 2, gain * .63, .042, duration, 1.1, .071, .11);
        Tone(time, hz * 3.01, gain * .43, .027, duration, .56, .13, .10);
        Tone(time, hz * 4.02, gain * .28, .022, duration, .27, .15, .14);
        Tone(time, hz * 6, gain * .18, .016, duration, .24, .23, .16);
    }

    private void Kick(double t, double a)
    {
        Sweep(t, .33, 196, 46, a, .104);
        Sweep(t, .07, 890, 94, .18 * a, .018);
        Noise(t, .039, 920, 5400, a * .69, .0005, .038, .22);
    }

    private void Snare(double t, double a)
    {
        Sweep(t, .18, 347, 173, .52 * a, .075);
        Noise(t, .172, 780, 6200, a, .002, .16, .6);
        Noise(t + .014, .096, 1300, 7600, a * .71, .002, .094, .53);
        Noise(t + .029, .051, 620, 4380, a * .84, .001, .048, .31);
        Tone(t, 242, a * .32, .002, .18, .054, .44);
    }

    private void Hat(double t, double a, bool open)
    {
        double d = open ? .13 : .036 + Random() * .026;
        Noise(t, d, 5050, 12300, a, .0006, d, .27);
    }

    private void Thump(double t, double a, double d)
    {
        Sweep(t, d, 105, 42, a, .30 * d);
        Sweep(t, d * .57, 220, 81, a * .28, .24 * d);
        Noise(t, d, 82, 470, a * 1.2, .006, d * .97, .45);
    }

    private void Click(double t, double a)
    {
        double hz = 1180 + Random() * 1340;
        Noise(t, .030, 610, 6800, .81 * a, .0006, .028, .51);
        Tone(t, hz, a * .35, .0005, .032, .008, .53);
        Tone(t + .002, hz * .27, a * .43, .001, .026, .009, .61);
        Tone(t + .004, hz * 1.42, a * .12, .001, .07, .021, .77);
    }

    private void Strike(double t, double a)
    {
        Thump(t, a * .86, 1.32);
        Noise(t, .42, 170, 3980, .72 * a, .002, .402, .88);
        Noise(t + .06, 1.22, 290, 3220, a * .30, .045, 1.03, .91);
        Tone(t, 186.2, a * .21, .002, .78, .32, .89);
        Tone(t + .013, 536.3, a * .122, .002, .67, .174, .87);
        Tone(t, 1551, a * .072, .002, .63, .20, .90);
        Click(t + .018, a);
    }

    private void Pass(double t, double width, double a)
    {
        a *= .76;
        Noise(t - width, width * 1.55, 120, 3020, a, width * .97, width * .55, .43);
        Noise(t - width * .37, width * .91, 77, 606, a * 1.54, width * .39, width * .49, .41);
        Sweep(t - width * .50, width * 1.25, 180, 51, a * .21);
    }

    // 递推振荡器每个音只需一次三角函数计算。
    private void Tone(double t, double hz, double amplitude, double attack, double duration,
        double decay, double room, double release = .035)
    {
        int start = At(t), count = At(duration);
        int length = Math.Min(Length - start, count);
        double w = Tau * hz / Rate, coeff = 2 * Math.Cos(w);
        double last = 0, next = Math.Sin(w);
        double fadeIn = 1.0 / At(attack), fadeOut = 1.0 / At(release);
        double fall = Math.Exp(-1 / (Rate * decay));
        for (int i = 0; i < length; i++)
        {
            double env = Math.Min(1, Math.Min(i * fadeIn, (count - i) * fadeOut));
            double x = last * amplitude * env;
            dry[start + i] += (float)x;
            send[start + i] += (float)(x * room);
            double tmp = coeff * next - last;
            last = next;
            next = tmp;
            amplitude *= fall;
        }
    }

    private void Noise(double t, double duration, double hp, double lp, double gain,
        double attack, double release, double room)
    {
        int start = At(t), n = At(duration);
        double high = 1 - Math.Exp(-Tau * lp / Rate), low = 1 - Math.Exp(-Tau * hp / Rate);
        double a = 0, b = 0, up = 1.0 / At(attack), down = 1.0 / At(release);
        for (int j = 0; j < n && start + j < Length; j++)
        {
            a += high * (2 * Random() - 1 - a);
            b += low * (a - b);
            double env = Math.Min(1, Math.Min(j * up, (n - j) * down));
            double x = (a - b) * gain * env * env;
            dry[start + j] += (float)x;
            send[start + j] += (float)(x * room);
        }
    }

    private void Sweep(double t, double duration, double from, double to, double gain, double decay = 0)
    {
        int start = At(t), n = At(duration);
        double phase = 0, hz = from;
        double ratio = Math.Pow(to / from, 1.0 / n);
        double fall = decay > 0 ? Math.Exp(-1 / (Rate * decay)) : 1;
        double slide = Math.Exp(-1 / (.028 * Rate));
        for (int j = 0; j < n && start + j < Length; j++)
        {
            double env = decay > 0 ? Math.Min(1, Math.Min(j * .02, (n - j) * .002)) : Math.Sin(Math.PI * j / n);
            double x = gain * env * Math.Sin(phase);
            dry[start + j] += (float)x;
            send[start + j] += (float)(x * (decay > 0 ? .09 : .50));
            phase += Tau * hz / Rate;
            hz = decay > 0 ? to + (hz - to) * slide : hz * ratio;
            gain *= fall;
        }
    }

    // 带高频吸收的四路交叉反馈混响。左右声道保留不同早期反射。
    private float[] Master(bool stereo)
    {
        var output = new float[Length * (stereo ? 2 : 1)];
        float[] a = new float[2213], b = new float[2741], c = new float[3319], d = new float[3943];
        double x = 0, y = 0, z = 0, w = 0, sub = 0;
        for (int i = 0; i < Length; i++)
        {
            int ia = i % a.Length, ib = i % b.Length, ic = i % c.Length, id = i % d.Length;
            x += .48 * (a[ia] - x);
            y += .45 * (b[ib] - y);
            z += .43 * (c[ic] - z);
            w += .41 * (d[id] - w);
            double v = send[i];
            a[ia] = (float)(v + .395 * (x + y + z + w));
            b[ib] = (float)(v + .387 * (x - y + z - w));
            c[ic] = (float)(v + .375 * (x + y - z - w));
            d[id] = (float)(v + .360 * (x - y - z + w));
            sub += .0027 * (dry[i] - sub);
            double center = dry[i] - sub;
            double fade = Math.Min(1, Math.Min(i / (Rate * .092), (Length - i) / (Rate * .72)));
            double l = Math.Tanh((center + .244 * (x + z - .42 * w)) * 1.45) * .79 * fade;
            double r = Math.Tanh((center + .244 * (y + w - .42 * z)) * 1.45) * .79 * fade;
            if (stereo)
            {
                output[2 * i] = (float)l;
                output[2 * i + 1] = (float)r;
            }
            else output[i] = (float)((l + r) * .5);
        }
        return output;
    }
}
