using System;
using System.Collections.Generic;
using System.Globalization;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    internal enum DashboardPage { Assets, Tasks, Flow, Halo, Cycle }

    internal sealed class DashboardHud
    {
        private const float PageSeconds = 9f;
        private static readonly string[] Titles = { "BE-01 / 澄金资产台", "BE-02 / 矢量工单席", "BE-03 / FLOE-01 气浮工段", "BE-04 / 光晕观测墙" };
        private static readonly string[] Tasks = { "遥测校验", "阀门巡检", "批次归档", "联锁复核" };
        private static readonly string[] Stations = { "进水", "混凝", "气浮", "刮渣", "回流" };
        private static readonly string[] Periods = { "1W", "1M", "3M", "1Y" };
        private readonly string[] _rows = new string[7];
        private DashboardPage _page;
        private int _detail;
        private float _elapsed;
        private int _lastFrame;
        private bool _useEmber;

        public bool IsActive { get; private set; }

        public void Start(DashboardPage page, int detail)
        {
            _page = page;
            _detail = detail;
            _elapsed = 0f;
            _lastFrame = -1;
            _useEmber = page == DashboardPage.Halo && detail == 1;
            IsActive = true;
        }

        public void Stop() => IsActive = false;

        public void AppendFrame(List<HintLayer> layers, float dt)
        {
            float duration = _page == DashboardPage.Cycle ? PageSeconds * Titles.Length : 60f;
            if (_elapsed >= duration)
            {
                Stop();
                return;
            }

            int frame = (int)(_elapsed * 8f);
            if (frame != _lastFrame)
            {
                _lastFrame = frame;
                float time = frame / 8f;
                int page = _page == DashboardPage.Cycle ? (int)(time / PageSeconds) : (int)_page;
                float age = _page == DashboardPage.Cycle ? time % PageSeconds : time;
                float remaining = (_page == DashboardPage.Cycle ? PageSeconds : duration) - age;
                Compose(page, age, remaining);
            }

            for (int i = 0; i < _rows.Length; i++)
            {
                if (!string.IsNullOrEmpty(_rows[i]))
                    layers.Add(new HintLayer("dashboard_" + i, 135f + 30f * i, 12.2f - 0.95f * i, "center", _rows[i]));
            }
            _elapsed += dt;
        }

        private void Compose(int page, float time, float remaining)
        {
            string accent = page switch { 0 => "#F5C876", 1 => "#ADAEFF", 2 => "#54E6D1", _ => _useEmber ? "#FF8A79" : "#58DDFA" };
            float fade = Easing.Clamp01(remaining * 3f);
            float Alpha(int row) => fade * Easing.SmoothStep((time - row * 0.065f) * 4f);
            string Line(int row, string value, string color, int size = 19)
                => $"<size={size}>{TmpMotionBuilder.Colored(value, color, Alpha(row))}</size>";
            string Gauge(int row, string label, float value)
                => Line(row, label.PadRight(8), "#DBE6F0") +
                   Line(row, $"[{new string('█', (int)(value * 14))}{new string('░', 14 - (int)(value * 14))}]", accent) +
                   Line(row, $"  {Number(value * 100, "00")}% ", "#DBE6F0");
            string Trend(int row, float pace, int band)
            {
                var cells = new char[24];
                for (int i = 0; i < cells.Length; i++)
                {
                    float sample = Signal(time * pace - (cells.Length - 1 - i) * 0.32f, page);
                    float height = sample * 3f - band;
                    cells[i] = height >= 0.65f ? '█' : height >= 0.18f ? '▓' : '░';
                }
                return Line(row, $"<mspace=0.64em>{new string(cells)}</mspace>", accent);
            }

            _rows[0] = Line(0, Titles[page], accent, 23);
            _rows[1] = Line(1, "[ SITE-02 / 模拟遥测 ]", "#9AAEC4", 16);
            _rows[6] = Line(6, _page == DashboardPage.Cycle ? $"{page + 1} / 4    .motion board stop" : ".motion board stop", "#9AAEC4", 15);

            switch (page)
            {
                case 0:
                    int period = _page == DashboardPage.Cycle ? 1 : _detail;
                    float equity = 18100f + 650f * Signal(time * 0.6f, 0f);
                    _rows[2] = Line(2, $"组合权益   {Number(equity, "#,##0.0")} 万   [{Periods[period]}]", "#F7F3E9", 22);
                    _rows[3] = Trend(3, 0.5f + period * 0.28f, 2);
                    _rows[4] = Trend(4, 0.5f + period * 0.28f, 1);
                    _rows[5] = Trend(5, 0.5f + period * 0.28f, 0);
                    break;
                case 1:
                    for (int i = 0; i < Tasks.Length; i++)
                    {
                        float progress = i == 3 ? 0.17f + Signal(time, 3f) * 0.12f : (0.23f + i * 0.27f + time * (0.055f - i * 0.01f)) % 1f;
                        string label = (i == _detail ? "> " : "  ") + Tasks[i];
                        _rows[i + 2] = Gauge(i + 2, label, progress);
                    }
                    break;
                case 2:
                    _rows[2] = Line(2, $"[{_detail + 1}/5] {Stations[_detail]}   溶气回路运行中", "#DBE6F0", 20);
                    _rows[3] = Line(3, $"进水  {Number(1100 + 360 * Signal(time, 0), "0")} m3/d     溶气  {Number(4.2f + 1.2f * Signal(time, 1f), "0.00")} bar", accent);
                    _rows[4] = Gauge(4, "液位", 0.62f + 0.3f * Signal(time, 2f));
                    _rows[5] = Gauge(5, "回流", 0.15f + 0.18f * Signal(time, 3f));
                    break;
                default:
                    float link = 0.54f + 0.42f * Signal(time, 2f);
                    _rows[2] = Line(2, $"节点 42   /   {(_useEmber ? "赤青" : "青辉")}   /   链路 {Number(link * 100, "00")}%", "#DBE6F0");
                    _rows[3] = Trend(3, 0.78f, 2);
                    _rows[4] = Trend(4, 0.78f, 1);
                    _rows[5] = Trend(5, 0.78f, 0);
                    break;
            }
        }

        private static float Signal(float time, float phase)
            => 0.53f + 0.30f * (float)Math.Sin(time + phase) + 0.16f * (float)Math.Sin(time * 2.17f + phase);

        private static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    }
}
