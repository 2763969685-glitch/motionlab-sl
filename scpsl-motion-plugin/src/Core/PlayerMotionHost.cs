using System.Collections.Generic;
using System.Text;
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
        private readonly List<HintLayer> _frameLayers = new(8);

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

        private int _frameIndex;
        private string _lastFrameSignature = string.Empty;
        private float _sinceLastPush;

        public PlayerMotionHost(Player player, IHintBackend backend, Config config)
        {
            _player = player;
            _backend = backend;
            Quality = config.DefaultQuality;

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
                    _lastFrameSignature = string.Empty;
                    return true;
                }
            }

            _gameplayWidgets.Add(widget);
            _lastFrameSignature = string.Empty;
            return true;
        }

        public bool UnregisterCustomWidget(string slotId)
        {
            for (int i = 0; i < _gameplayWidgets.Count; i++)
            {
                if (_gameplayWidgets[i].SlotId == slotId)
                {
                    _gameplayWidgets.RemoveAt(i);
                    _lastFrameSignature = string.Empty;
                    return true;
                }
            }
            return false;
        }

        public void SetQuality(MotionQuality quality)
        {
            Quality = quality;
            _lastFrameSignature = string.Empty;
            if (quality == MotionQuality.Off)
            {
                Dashboard.Stop();
                ChaosEntry.Stop();
                FactionEntry.Stop();
                _backend.Clear(_player);
            }
        }

        public void ClearDisplay()
        {
            _lastFrameSignature = string.Empty;
            _backend.Clear(_player);
        }

        public void Tick(float dt)
        {
            if (Quality == MotionQuality.Off)
                return;

            _frameIndex++;
            _sinceLastPush += dt;

            if (Quality == MotionQuality.Minimal && (_frameIndex % 2) != 0)
                return;

            float stepDt = Quality == MotionQuality.Minimal ? dt * 2f : dt;
            _frameLayers.Clear();

            // 剧场模式激活时由 4 个 Samsara 槽位接管画面，常规 HUD 暂避防重叠
            if (!Samsara.IsActive && ChaosEntry.IsActive)
                ChaosEntry.AppendFrame(_frameLayers, _player, stepDt);
            if (!Samsara.IsActive && !ChaosEntry.IsActive && FactionEntry.IsActive)
                FactionEntry.AppendFrame(_frameLayers, stepDt);
            if (!Samsara.IsActive && !ChaosEntry.IsActive && !FactionEntry.IsActive && Dashboard.IsActive)
                Dashboard.AppendFrame(_frameLayers, stepDt);

            // A first frame can be empty while its rows fade in. Keep the selected overlay in control.
            bool isOverlayActive = !Samsara.IsActive && (ChaosEntry.IsActive || FactionEntry.IsActive || Dashboard.IsActive);
            bool widgetsAnimating = TickWidgets(Samsara.IsActive ? _samsaraWidgets : _gameplayWidgets, stepDt, render: !isOverlayActive);
            bool anyAnimating = isOverlayActive || widgetsAnimating;

            string sig = BuildSignature(_frameLayers);
            bool isNativeFallback = _backend.BackendName == "NativeLabApi";
            float holdSeconds = anyAnimating ? 0.55f : 2.8f;
            bool needKeepAlive = isNativeFallback && _frameLayers.Count > 0 && _sinceLastPush >= holdSeconds * 0.65f;

            if (sig == _lastFrameSignature && !needKeepAlive)
                return;

            _lastFrameSignature = sig;
            _sinceLastPush = 0f;
            _backend.PushFrame(_player, _frameLayers, holdSeconds);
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

                if (!render)
                    continue;

                string content = widget.Render();
                if (!string.IsNullOrEmpty(content))
                {
                    _frameLayers.Add(new HintLayer(widget.SlotId, widget.YCoordinate, widget.BaseVOffsetEm, widget.Alignment, content));
                }
            }

            return anyAnimating;
        }

        private static string BuildSignature(List<HintLayer> layers)
        {
            if (layers.Count == 0) return string.Empty;
            var sb = new StringBuilder(512);
            for (int i = 0; i < layers.Count; i++)
            {
                sb.Append(layers[i].SlotId).Append(':').Append(layers[i].Content).Append('|');
            }
            return sb.ToString();
        }
    }
}
