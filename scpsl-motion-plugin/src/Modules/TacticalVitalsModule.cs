using System;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    /// <summary>
    /// 左下角战术生命值 HUD（#20 延迟残影进度条 + #26 受击阻尼抖动 + #19 数字平滑滚动）。
    /// 无深色 mark 遮挡，清晰悬浮在原版血条正上方。
    /// </summary>
    public sealed class TacticalVitalsModule : IMotionWidget
    {
        public string SlotId => "motion_vitals";
        public float YCoordinate => 930f;
        public float BaseVOffsetEm => -14.0f;
        public string Alignment => "left";

        private float _hp = 100f;
        private float _maxHp = 100f;
        private float _ahp;
        private float _trailRatio = 1f;
        private float _displayHp = 100f;
        private float _trailHoldTimer;
        private float _shakeTimer = 1f;
        private bool _visible;
        private bool _dirty = true;

        public bool IsAnimating =>
            _visible && (
                _dirty ||
                _shakeTimer < 0.42f ||
                Math.Abs(_trailRatio - CurrentRatio) > 0.005f ||
                Math.Abs(_displayHp - _hp) > 0.4f
            );

        private float CurrentRatio => _maxHp > 0.1f ? Easing.Clamp01(_hp / _maxHp) : 0f;

        public void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            _dirty = true;
        }

        public void SyncVitals(float hp, float maxHp, float ahp, bool triggerDamageShake = false)
        {
            bool tookDamage = hp < _hp - 0.5f;
            _hp = Math.Max(0f, hp);
            _maxHp = Math.Max(1f, maxHp);
            _ahp = Math.Max(0f, ahp);

            if (tookDamage)
            {
                _trailHoldTimer = 0.16f;
                if (triggerDamageShake) _shakeTimer = 0f;
            }
            else if (CurrentRatio > _trailRatio)
            {
                _trailRatio = CurrentRatio;
            }

            _dirty = true;
        }

        public void Snap(float hp, float maxHp, float ahp)
        {
            _hp = Math.Max(0f, hp);
            _maxHp = Math.Max(1f, maxHp);
            _ahp = Math.Max(0f, ahp);
            _displayHp = _hp;
            _trailRatio = CurrentRatio;
            _shakeTimer = 1f;
            _dirty = true;
        }

        public void Tick(float dt, int frameIndex)
        {
            if (!_visible) return;
            _dirty = false;

            if (_shakeTimer < 0.42f)
                _shakeTimer += dt;

            float diffHp = _hp - _displayHp;
            _displayHp = Math.Abs(diffHp) < 0.5f ? _hp : _displayHp + diffHp * Math.Min(1f, dt * 14f);

            if (_trailHoldTimer > 0f)
            {
                _trailHoldTimer -= dt;
            }
            else
            {
                float target = CurrentRatio;
                float diff = target - _trailRatio;
                _trailRatio = Math.Abs(diff) < 0.004f ? target : _trailRatio + diff * Math.Min(1f, dt * 7.5f);
            }
        }

        public string Render()
        {
            if (!_visible) return string.Empty;

            float ratio = CurrentRatio;
            bool lowHp = ratio <= 0.35f;
            string fillHex = lowHp ? "#FB7185" : "#10B981";
            string hpColor = lowHp ? "#FDA4AF" : "#FFFFFF";

            string bar = TmpMotionBuilder.BuildSubPixelBar(
                progress: ratio,
                totalCells: 12,
                fillHex: fillHex,
                trailHex: "#FFFFFF",
                emptyHex: "#64748B",
                trailProgress: _trailRatio);

            string ahpText = _ahp >= 1f ? $"  {TmpMotionBuilder.Colored($"+{_ahp:0} AHP", "#38BDF8")}" : string.Empty;
            string line = $"<size=18>{TmpMotionBuilder.Colored("HP", "#94A3B8")} <b>{TmpMotionBuilder.Colored($"{_displayHp:0}", hpColor)}</b>  {bar}{ahpText}</size>";

            if (_shakeTimer < 0.42f)
            {
                float offsetPx = Easing.DampedShake(_shakeTimer / 0.42f, cycles: 3.5f) * 14f;
                return TmpMotionBuilder.HorizontalShake(line, offsetPx);
            }

            return line;
        }
    }
}
