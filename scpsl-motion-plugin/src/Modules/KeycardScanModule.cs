using System.Text;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    /// <summary>
    /// 刷门禁卡微交互（#17 权限扫描进度条 + #26 拒绝阻尼抖动）。
    /// </summary>
    public sealed class KeycardScanModule : IMotionWidget
    {
        public string SlotId => "motion_keycard";
        public float YCoordinate => 645f;
        public float BaseVOffsetEm => -3.6f;
        public string Alignment => "center";

        private bool _active;
        private bool _granted;
        private string _doorLabel = string.Empty;
        private float _elapsed;
        private const float TotalDuration = 1.45f;

        public bool IsAnimating => _active;

        public void Trigger(bool granted, string doorLabel)
        {
            _active = true;
            _granted = granted;
            _doorLabel = doorLabel;
            _elapsed = 0f;
        }

        public void Tick(float dt, int frameIndex)
        {
            if (!_active) return;
            _elapsed += dt;
            if (_elapsed >= TotalDuration)
                _active = false;
        }

        public string Render()
        {
            if (!_active) return string.Empty;

            float fadeOut = _elapsed > 1.05f ? Easing.Clamp01(1f - (_elapsed - 1.05f) / 0.4f) : 1f;

            if (_granted)
            {
                float scanP = Easing.EaseOutExpo(_elapsed / 0.35f);
                string bar = TmpMotionBuilder.BuildSubPixelBar(scanP, 8, fillHex: "#34D399", emptyHex: "#475569", alpha: fadeOut);
                return $"<size=19><b>{TmpMotionBuilder.Colored("[OK] 权限核验通过", "#34D399", fadeOut)}</b>  {TmpMotionBuilder.Colored(_doorLabel, "#E2E8F0", fadeOut)}  {bar}</size>";
            }
            else
            {
                float shakeT = Easing.Clamp01(_elapsed / 0.42f);
                float offsetPx = Easing.DampedShake(shakeT, cycles: 3.5f) * 26f;
                string badge = $"<size=19><b>{TmpMotionBuilder.Colored("[X] 权限不足", "#FB7185", fadeOut)}</b>  {TmpMotionBuilder.Colored(_doorLabel, "#FECDD3", fadeOut)}</size>";
                return TmpMotionBuilder.HorizontalShake(badge, offsetPx);
            }
        }
    }

    /// <summary>
    /// 开局角色入场动效（#15 文字乱码解码 + #24 列表错峰滑入 + #14 打字机机密简报）。
    /// </summary>
    public sealed class RoleRevealModule : IMotionWidget
    {
        public string SlotId => "motion_role_reveal";
        public float YCoordinate => 740f;
        public float BaseVOffsetEm => -8.4f;
        public string Alignment => "center";

        private bool _active;
        private float _elapsed;
        private string _roleTitle = string.Empty;
        private string _accentHex = "#38BDF8";
        private string[] _objectives = System.Array.Empty<string>();
        private string _briefing = string.Empty;
        private int _seed;
        private const float TotalDuration = 4.2f;

        public bool IsAnimating => _active;

        public void Trigger(string roleTitle, string accentHex, string[] objectives, string briefing)
        {
            _active = true;
            _elapsed = 0f;
            _roleTitle = roleTitle;
            _accentHex = accentHex;
            _objectives = objectives;
            _briefing = briefing;
        }

        internal void Stop() => _active = false;

        public void Tick(float dt, int frameIndex)
        {
            if (!_active) return;
            _seed = frameIndex;
            _elapsed += dt;
            if (_elapsed >= TotalDuration)
                _active = false;
        }

        public string Render()
        {
            if (!_active) return string.Empty;

            float masterAlpha = _elapsed > 3.5f ? Easing.Clamp01(1f - (_elapsed - 3.5f) / 0.7f) : 1f;
            string decodedTitle = TmpMotionBuilder.ScrambleText(_roleTitle, _elapsed / 0.65f, _seed, _accentHex, masterAlpha);

            var sb = new StringBuilder(384);
            sb.Append($"<size=28><b>{TmpMotionBuilder.Colored(decodedTitle, _accentHex, masterAlpha)}</b></size>\n");

            for (int i = 0; i < _objectives.Length; i++)
            {
                float delay = 0.52f + i * 0.14f;
                float p = Easing.EaseOutExpo((_elapsed - delay) / 0.35f);
                if (p <= 0.02f) continue;

                sb.Append($"<size=17>{TmpMotionBuilder.Colored($"> {_objectives[i]}", "#F1F5F9", p * masterAlpha)}</size>\n");
            }

            if (_elapsed > 1.05f && !string.IsNullOrEmpty(_briefing))
            {
                float typeP = (_elapsed - 1.05f) / 1.4f;
                bool cursor = ((int)(_elapsed * 4) % 2) == 0 && typeP < 1f;
                string typed = TmpMotionBuilder.Typewriter(_briefing, typeP, cursor, _accentHex, masterAlpha);
                sb.Append($"<size=15>{TmpMotionBuilder.Colored(typed, "#CBD5E1", masterAlpha)}</size>");
            }

            return sb.ToString();
        }
    }
}
