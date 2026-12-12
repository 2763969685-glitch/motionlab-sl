using System;
using System.Collections.Generic;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    internal enum ScpSignal { Doctor, Revenant, Terminal, Rage, Stalk, Blink, Echo, Mask }

    // Each signal is a short acknowledgement. The artwork never stands in for a game timer.
    internal sealed class ScpAbilityHud
    {
        private const float Duration = 2.5f;
        private static readonly (string Code, string Accent, string Align, int Y, string Example)[] Profiles =
        {
            ("049",   "#80F5C6", "left",   412, "复苏完成"),
            ("049-2", "#DEEC86", "center", 352, "进食完成"),
            ("079",   "#78E7FF", "right",  362, "区域断电"),
            ("096",   "#FF707C", "center", 363, "进入狂暴"),
            ("106",   "#CBA9FF", "left",   638, "潜行开启"),
            ("173",   "#FFC675", "center", 370, "瞬移完成"),
            ("939",   "#FE8EBB", "left",   405, "专注开启"),
            ("3114",  "#E9D6FF", "right",  654, "伪装完成")
        };

        private ScpSignal _signal;
        private string _message = string.Empty;
        private float _elapsed;
        private bool _reverse;
        private bool _cycle;
        private bool _preview;

        public bool IsActive { get; private set; }

        public void Show(ScpSignal signal, string message, bool reverse = false)
        {
            _signal = signal;
            _message = message;
            _reverse = reverse;
            _elapsed = 0f;
            _cycle = _preview = false;
            IsActive = true;
        }

        public bool Preview(string code)
        {
            bool all = code == "all";
            int index = all ? 0 : Array.FindIndex(Profiles, profile => profile.Code == code);
            if (index < 0)
                return false;

            Show((ScpSignal)index, Profiles[index].Example);
            _preview = true;
            _cycle = all;
            return true;
        }

        public void Stop() => IsActive = false;

        public void AppendFrame(List<HintLayer> layers, float dt, bool minimal)
        {
            _elapsed += dt;
            if (_elapsed >= Duration)
            {
                int next = (int)_signal + 1;
                if (!_cycle || next == Profiles.Length)
                {
                    Stop();
                    return;
                }
                _elapsed -= Duration;
                _signal = (ScpSignal)next;
                _message = Profiles[next].Example;
            }

            var profile = Profiles[(int)_signal];
            float enter = Easing.SmoothStep(_elapsed / 0.24f);
            float alpha = minimal ? 1f : enter * Easing.SmoothStep((Duration - _elapsed) / 0.42f);
            float y = profile.Y + (minimal ? 0f : (1f - enter) * 9f);
            string code = (_preview ? "预览   " : "") + "SCP-" + profile.Code;
            string identity = TmpMotionBuilder.Colored(code, profile.Accent, alpha);
            string status = TmpMotionBuilder.Colored(_message, "#F2F7FF", alpha);
            string title = $"<size=19>{identity}</size>    <size=27><b>{status}</b></size>";
            layers.Add(new HintLayer("scp_ability", y, 16.7f - y / 30f, profile.Align, title));
            if (minimal)
                return;

            float phase = Easing.SmoothStep(_elapsed / 1.15f);
            string pattern = DrawSignal(_signal, _reverse ? 1f - phase : phase, _elapsed);
            string trace = TmpMotionBuilder.Colored(pattern, profile.Accent, alpha);
            layers.Add(new HintLayer("scp_trace", y + 39f, 16.7f - (y + 39f) / 30f, profile.Align,
                $"<size=18><mspace=0.64em>{trace}</mspace></size>"));
        }

        private static string DrawSignal(ScpSignal signal, float phase, float time)
        {
            int frame = (int)(time * 9f);
            int width = (int)Math.Round(phase * 8);
            switch (signal)
            {
                case ScpSignal.Doctor:
                    int beat = frame % 15;
                    return new string('-', beat) + "_/|\\_+" + new string('-', 14 - beat);
                case ScpSignal.Revenant:
                    string segment = new string('█', width) + new string('░', 8 - width);
                    return "[" + segment + "][" + segment + "]";
                case ScpSignal.Terminal:
                    const string data = "0110 1011 0100 1010 ";
                    int cursor = frame % data.Length;
                    return data.Substring(cursor) + data.Substring(0, cursor);
                case ScpSignal.Rage:
                    int spikes = 2 + (int)(Easing.Pulse(time, 0.85f) * 4);
                    string wave = new string('|', spikes);
                    return wave + "  //  " + wave;
                case ScpSignal.Stalk:
                    return new string('▓', 16 - width * 2) + "░░" + new string('.', width * 2);
                case ScpSignal.Blink:
                    string gap = new string(' ', 9 - width);
                    return "[[" + gap + "+" + gap + "]]";
                case ScpSignal.Echo:
                    return Spectrum(time);
                case ScpSignal.Mask:
                    string pane = new string('/', width) + new string('.', 8 - width);
                    return pane + "  ||  " + new string('.', 8 - width) + new string('\\', width);
                default:
                    return string.Empty;
            }
        }

        private static string Spectrum(float time)
        {
            var samples = new char[21];
            const string bands = ".:|▓█";
            for (int i = 0; i < samples.Length; i++)
            {
                double level = Math.Sin(time * 7 + i * 0.74) + Math.Sin(time * 4 - i * 1.21);
                samples[i] = bands[(int)Math.Round(level + 2)];
            }
            return new string(samples);
        }
    }
}
