using System.Collections.Generic;
using LabApi.Features.Wrappers;
using MotionLabSL.Modules;

namespace MotionLabSL.Core
{
    public interface IMotionWidget
    {
        string SlotId { get; }
        /// <summary>HintServiceMeow 屏幕 Y 坐标（0=顶部，1080=底部）。</summary>
        float YCoordinate { get; }
        /// <summary>原生降级模式下的 TMP voffset（em）。</summary>
        float BaseVOffsetEm { get; }
        string Alignment { get; }
        bool IsAnimating { get; }
        void Tick(float dt, int frameIndex);
        string Render();
    }

    /// <summary>
    /// 单玩家微动效宿主：统一调度常规 HUD、剧场级「轮回」入场 HUD 与第三方自定义组件，
    /// 剧场模式激活时自动隐藏常规 HUD，结束后无缝切回。
    /// </summary>
    public sealed class PlayerMotionHost
    {
        private readonly Player _player;
        private readonly IHintBackend _backend;
        private readonly List<IMotionWidget> _gameplayWidgets = new();
        private readonly List<IMotionWidget> _samsaraWidgets = new(4);
        private List<HintLayer> _frameLayers = new(8);
        private List<HintLayer> _previousLayers = new(8);
        private readonly bool _needsKeepAlive;

        public MotionQuality Quality { get; private set; }
        public DynamicIslandModule Island { get; }
        public KeycardScanModule KeycardScan { get; }
        public RoleRevealModule RoleReveal { get; }
        public TacticalVitalsModule Vitals { get; }
        public ToastDeckModule ToastDeck { get; }
        public ActionProgressModule Progress { get; }
        public SamsaraCinematicController Samsara { get; }
        internal DashboardHud Dashboard { get; } = new();
        internal ChaosEntryHud ChaosEntry { get; } = new();
        internal FactionEntryHud FactionEntry { get; } = new();
        internal ScpAbilityHud ScpAbilities { get; } = new();
        internal ItemActionHud ItemActions { get; } = new("motion_item_action");
        internal ItemActionHud ItemNotices { get; } = new("motion_item_notice", noticeLane: true);

        private int _frameIndex;
        private bool _refreshFrame;
        private float _pendingStep;
        private float _lastHoldSeconds;
        private float _sinceLastPush;

        public PlayerMotionHost(Player player, IHintBackend backend, Config config)
        {
            _player = player;
            _backend = backend;
            _needsKeepAlive = backend.BackendName == "NativeLabApi";
            Quality = config.DefaultQuality;
            ItemActions.ReducedMotion = ItemNotices.ReducedMotion = Quality == MotionQuality.Minimal;

            Island = new DynamicIslandModule();
            KeycardScan = new KeycardScanModule();
            RoleReveal = new RoleRevealModule();
            Vitals = new TacticalVitalsModule();
            ToastDeck = new ToastDeckModule();
            Progress = new ActionProgressModule();
            Samsara = new SamsaraCinematicController();

            if (config.EnableDynamicIsland) _gameplayWidgets.Add(Island);
            if (config.EnableKeycardScan) _gameplayWidgets.Add(KeycardScan);
            if (config.EnableRoleReveal) _gameplayWidgets.Add(RoleReveal);
            if (config.EnableTacticalVitals) _gameplayWidgets.Add(Vitals);
            _gameplayWidgets.Add(ToastDeck);
            _gameplayWidgets.Add(Progress);
            _gameplayWidgets.Add(ItemActions);
            _gameplayWidgets.Add(ItemNotices);

            // 4 个独立剧场槽位：顶部状态条 / 左上遥测 / 右上遥测（避开中右 LeakEvent）/ 底部宽银幕字幕
            _samsaraWidgets.Add(new SamsaraSlotWidget(Samsara, "samsara_top", 52f, 14.8f, "center", c => c.TopText, drivesTick: true));
            _samsaraWidgets.Add(new SamsaraSlotWidget(Samsara, "samsara_left", 210f, 5.5f, "left", c => c.LeftText));
            _samsaraWidgets.Add(new SamsaraSlotWidget(Samsara, "samsara_right", 210f, 5.5f, "right", c => c.RightText));
            _samsaraWidgets.Add(new SamsaraSlotWidget(Samsara, "samsara_bottom", 835f, -11.5f, "center", c => c.BottomText));
        }

        public bool RegisterCustomWidget(IMotionWidget widget)
        {
            if (widget is null || string.IsNullOrWhiteSpace(widget.SlotId))
                return false;

            for (int i = 0; i < _gameplayWidgets.Count; i++)
            {
                if (_gameplayWidgets[i].SlotId == widget.SlotId)
                {
                    _gameplayWidgets[i] = widget;
                    _refreshFrame = true;
                    return true;
                }
            }

            _gameplayWidgets.Add(widget);
            _refreshFrame = true;
            return true;
        }

        public bool UnregisterCustomWidget(string slotId)
        {
            for (int i = 0; i < _gameplayWidgets.Count; i++)
            {
                if (_gameplayWidgets[i].SlotId == slotId)
                {
                    _gameplayWidgets.RemoveAt(i);
                    _refreshFrame = true;
                    return true;
                }
            }
            return false;
        }

        public void SetQuality(MotionQuality quality)
        {
            Quality = quality;
            ItemActions.ReducedMotion = ItemNotices.ReducedMotion = quality == MotionQuality.Minimal;
            _pendingStep = 0f;
            _refreshFrame = true;
            if (quality == MotionQuality.Off)
            {
                Dashboard.Stop();
                ChaosEntry.Stop();
                FactionEntry.Stop();
                ScpAbilities.Stop();
                ResetItemHud();
                ClearDisplay();
            }
        }

        internal void ResetItemHud()
        {
            ItemActions.Reset();
            ItemNotices.Reset();
        }

        public void ClearDisplay()
        {
            _previousLayers.Clear();
            _sinceLastPush = 0f;
            _refreshFrame = false;
            _backend.Clear(_player);
        }

        public void Tick(float dt)
        {
            if (Quality == MotionQuality.Off)
                return;

            _frameIndex++;
            _sinceLastPush += dt;
            _pendingStep += dt;

            if (Quality == MotionQuality.Minimal && (_frameIndex % 2) != 0)
                return;

            float stepDt = _pendingStep;
            _pendingStep = 0f;
            _frameLayers.Clear();

            // 剧场模式激活时由 4 个 Samsara 槽位接管画面，常规 HUD 暂避防重叠
            if (!Samsara.IsActive && ChaosEntry.IsActive)
                ChaosEntry.AppendFrame(_frameLayers, _player, stepDt);
            if (!Samsara.IsActive && !ChaosEntry.IsActive && FactionEntry.IsActive)
                FactionEntry.AppendFrame(_frameLayers, stepDt, Quality == MotionQuality.Minimal);
            if (!Samsara.IsActive && !ChaosEntry.IsActive && !FactionEntry.IsActive && Dashboard.IsActive)
                Dashboard.AppendFrame(_frameLayers, stepDt);

            if (Samsara.IsActive)
                ScpAbilities.Stop();
            else if (ScpAbilities.IsActive)
                ScpAbilities.AppendFrame(_frameLayers, stepDt, Quality == MotionQuality.Minimal);

            // A first frame can be empty while its rows fade in. Keep the selected overlay in control.
            bool isOverlayActive = !Samsara.IsActive && (ChaosEntry.IsActive || FactionEntry.IsActive || Dashboard.IsActive);
            bool widgetsAnimating = TickWidgets(Samsara.IsActive ? _samsaraWidgets : _gameplayWidgets, stepDt, render: !isOverlayActive);
            bool anyAnimating = isOverlayActive || widgetsAnimating || ScpAbilities.IsActive;

            float holdSeconds = anyAnimating ? 0.55f : 2.8f;
            bool needKeepAlive = _needsKeepAlive && _frameLayers.Count > 0 && _sinceLastPush >= _lastHoldSeconds * 0.65f;

            if (_frameLayers.Count == 0 && _previousLayers.Count == 0)
                return;

            if (!_refreshFrame && !needKeepAlive && FrameMatchesPrevious())
                return;

            _backend.PushFrame(_player, _frameLayers, holdSeconds);
            (_frameLayers, _previousLayers) = (_previousLayers, _frameLayers);
            _refreshFrame = false;
            _lastHoldSeconds = holdSeconds;
            _sinceLastPush = 0f;
        }

        private bool TickWidgets(List<IMotionWidget> activeList, float stepDt, bool render)
        {
            bool anyAnimating = false;

            for (int i = 0; i < activeList.Count; i++)
            {
                IMotionWidget widget = activeList[i];
                if (widget.IsAnimating)
                {
                    anyAnimating = true;
                    widget.Tick(stepDt, _frameIndex);
                }

                if (!render && widget != ItemActions && widget != ItemNotices)
                    continue;

                string content = widget.Render();
                if (!string.IsNullOrEmpty(content))
                {
                    _frameLayers.Add(new HintLayer(widget.SlotId, widget.YCoordinate, widget.BaseVOffsetEm, widget.Alignment, content));
                }
            }

            return anyAnimating;
        }

        private bool FrameMatchesPrevious()
        {
            if (_frameLayers.Count != _previousLayers.Count)
                return false;

            for (int i = 0; i < _frameLayers.Count; i++)
            {
                HintLayer current = _frameLayers[i];
                HintLayer previous = _previousLayers[i];
                if (current.SlotId != previous.SlotId || current.YCoordinate != previous.YCoordinate ||
                    current.VerticalOffsetEm != previous.VerticalOffsetEm || current.Alignment != previous.Alignment ||
                    current.Content != previous.Content)
                    return false;
            }

            return true;
        }
    }
}
