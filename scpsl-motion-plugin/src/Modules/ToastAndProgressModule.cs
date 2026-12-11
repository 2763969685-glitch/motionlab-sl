using System.Collections.Generic;
using System.Text;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    /// <summary>
    /// 堆叠弹性消息通知模块（#34 Stacking Toast Deck），专供外部插件通过 MotionLabApi.ShowToast 调用。
    /// </summary>
    public sealed class ToastDeckModule : IMotionWidget
    {
        public string SlotId => "motion_toast";
        public float YCoordinate => 148f;
        public float BaseVOffsetEm => 10.8f;
        public string Alignment => "right";

        private sealed class ToastItem
        {
            public string Text = string.Empty;
            public string AccentHex = "#38BDF8";
            public float Elapsed;
            public float Duration;
        }

        private readonly List<ToastItem> _items = new(3);
        private bool _dirty;

        public bool IsAnimating => _dirty || _items.Count > 0;

        public void Push(string message, string accentHex = "#38BDF8", float duration = 2.6f)
        {
            _items.Insert(0, new ToastItem
            {
                Text = message,
                AccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#38BDF8" : accentHex,
                Elapsed = 0f,
                Duration = duration < 0.6f ? 0.6f : duration
            });

            if (_items.Count > 3)
                _items.RemoveAt(_items.Count - 1);

            _dirty = true;
        }

        public void Tick(float dt, int frameIndex)
        {
            _dirty = false;
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                _items[i].Elapsed += dt;
                if (_items[i].Elapsed >= _items[i].Duration)
                    _items.RemoveAt(i);
            }
        }

        public string Render()
        {
            if (_items.Count == 0) return string.Empty;

            var sb = new StringBuilder(256);
            for (int i = 0; i < _items.Count; i++)
            {
                ToastItem item = _items[i];
                float enter = Easing.EaseOutExpo(item.Elapsed / 0.25f);
                float remain = item.Duration - item.Elapsed;
                float exit = remain < 0.35f ? Easing.Clamp01(remain / 0.35f) : 1f;
                float depthAlpha = 1f - i * 0.24f;
                float alpha = enter * exit * depthAlpha;
                int size = 18 - i * 2;

                sb.Append($"<size={size}>{TmpMotionBuilder.Colored("┃", item.AccentHex, alpha)} {TmpMotionBuilder.Colored(item.Text, "#F1F5F9", alpha)}</size>");
                if (i < _items.Count - 1) sb.Append('\n');
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// 通用读条/技能进度模块（#20 亚像素流体进度条），供外部插件调用 MotionLabApi.ShowProgress。
    /// </summary>
    public sealed class ActionProgressModule : IMotionWidget
    {
        public string SlotId => "motion_progress";
        public float YCoordinate => 600f;
        public float BaseVOffsetEm => -2.0f;
        public string Alignment => "center";

        private string _activeId = string.Empty;
        private string _label = string.Empty;
        private string _fillHex = "#38BDF8";
        private float _targetProgress;
        private float _displayProgress;
        private float _ttl;
        private bool _active;

        public bool IsAnimating => _active;

        public void SetProgress(string id, string label, float progress01, string fillHex = "#38BDF8", float autoHideSeconds = 1.0f)
        {
            bool isNew = !_active || _activeId != id;
            _activeId = id ?? string.Empty;
            _label = label ?? string.Empty;
            _fillHex = string.IsNullOrWhiteSpace(fillHex) ? "#38BDF8" : fillHex;
            _targetProgress = Easing.Clamp01(progress01);
            if (isNew) _displayProgress = _targetProgress;
            _ttl = autoHideSeconds < 0.2f ? 0.2f : autoHideSeconds;
            _active = true;
        }

        public void Clear(string? id = null)
        {
            if (id is null || _activeId == id)
            {
                _active = false;
                _activeId = string.Empty;
            }
        }

        public void Tick(float dt, int frameIndex)
        {
            if (!_active) return;

            float diff = _targetProgress - _displayProgress;
            _displayProgress = System.Math.Abs(diff) < 0.004f
                ? _targetProgress
                : _displayProgress + diff * System.Math.Min(1f, dt * 12f);

            _ttl -= dt;
            if (_ttl <= 0f)
                _active = false;
        }

        public string Render()
        {
            if (!_active) return string.Empty;

            float fade = _ttl < 0.25f ? Easing.Clamp01(_ttl / 0.25f) : 1f;
            int pct = (int)System.Math.Round(_displayProgress * 100f);
            string bar = TmpMotionBuilder.BuildSubPixelBar(_displayProgress, 12, fillHex: _fillHex, emptyHex: "#475569", alpha: fade);
            return $"<size=18>{TmpMotionBuilder.Colored(_label, "#E2E8F0", fade)}  {bar}  <b>{TmpMotionBuilder.Colored($"{pct}%", _fillHex, fade)}</b></size>";
        }
    }
}
