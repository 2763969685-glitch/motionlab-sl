using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    public enum IslandState
    {
        Compact,
        Reinforcement,
        WarheadAlert,
        Scp079Breach,
        KillConfirmed
    }

    /// <summary>
    /// 顶部灵动岛战术栏：待机态极简胶囊，事件触发时按二阶弹簧物理展开，结束后自动回弹收缩。
    /// 无深色 mark 遮挡，确保在黑暗走廊与明亮区域均清晰锐利。
    /// </summary>
    public sealed class DynamicIslandModule : IMotionWidget
    {
        public string SlotId => "motion_island";
        public float YCoordinate => 64f;
        public float BaseVOffsetEm => 14.5f;
        public string Alignment => "center";

        private readonly SpringValue _expandSpring = new(0f, stiffness: 210f, damping: 20f);
        private IslandState _state = IslandState.Compact;
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private float _stateTimer;
        private float _holdDuration;
        private float _elapsed;
        private bool _dirty = true;

        private string _compactStatus = "00:00  |  设施待机";
        public string CompactStatus
        {
            get => _compactStatus;
            set
            {
                if (_compactStatus == value) return;
                _compactStatus = value;
                _dirty = true;
            }
        }

        public bool IsAnimating =>
            _dirty || !_expandSpring.IsSettled() || _state != IslandState.Compact;

        public void PushEvent(IslandState state, string title, string subtitle, float durationSeconds = 3.2f)
        {
            _state = state;
            _title = title;
            _subtitle = subtitle;
            _stateTimer = 0f;
            _holdDuration = durationSeconds;
            _expandSpring.Target = 1f;
            _dirty = true;
        }

        public void Tick(float dt, int frameIndex)
        {
            _dirty = false;
            _elapsed += dt;
            _expandSpring.Step(dt);

            if (_state != IslandState.Compact)
            {
                _stateTimer += dt;
                if (_stateTimer >= _holdDuration)
                {
                    _expandSpring.Target = 0f;
                    if (_expandSpring.Current < 0.08f)
                        _state = IslandState.Compact;
                }
            }
        }

        public string Render()
        {
            float p = Easing.Clamp01(_expandSpring.Current);
            if (_state == IslandState.Compact && p < 0.05f)
            {
                return $"<size=19>{TmpMotionBuilder.Colored("[", "#64748B")} {TmpMotionBuilder.Colored("●", "#10B981")} {TmpMotionBuilder.Colored(_compactStatus, "#E2E8F0")} {TmpMotionBuilder.Colored("]", "#64748B")}</size>";
            }

            string accent = _state switch
            {
                IslandState.WarheadAlert => "#FB7185",
                IslandState.Scp079Breach => "#22D3EE",
                IslandState.KillConfirmed => "#34D399",
                _ => "#38BDF8"
            };

            float pulse = Easing.Pulse(_elapsed, 1.0f);
            float dotAlpha = 0.55f + 0.45f * pulse;
            int size = Easing.SafeFontSize(19f + 5f * p, min: 18, max: 26);

            string titleText = _state == IslandState.Scp079Breach
                ? TmpMotionBuilder.ScrambleText(_title, _stateTimer / 0.55f, (int)(_elapsed * 14), accent)
                : _title;

            string border = TmpMotionBuilder.Colored("┃", accent, 0.9f);
            string dot = TmpMotionBuilder.Colored("●", accent, dotAlpha);
            string main = $"<size={size}>{border}  {dot}  <b>{TmpMotionBuilder.Colored(titleText, "#FFFFFF")}</b>";

            if (p > 0.4f && !string.IsNullOrEmpty(_subtitle))
            {
                float subAlpha = Easing.Clamp01((p - 0.4f) / 0.6f);
                main += $"  {TmpMotionBuilder.Colored("|", "#64748B", subAlpha)}  <size=16>{TmpMotionBuilder.Colored(_subtitle, "#CBD5E1", subAlpha)}</size>";
            }

            main += $"  {border}</size>";
            return main;
        }
    }
}
