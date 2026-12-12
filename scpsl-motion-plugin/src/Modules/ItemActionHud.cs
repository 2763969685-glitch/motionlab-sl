using System;
using LabApi.Features.Wrappers;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    internal enum ItemHudKind { Reload, Medkit, Painkillers, Adrenaline, Candy, Anomaly, Projectile, Flashlight, Radio, Coin, Keycard, Generic }

    internal sealed class ItemActionHud : IMotionWidget
    {
        private const float StartGrace = 0.5f;
        private const float EndGrace = 0.22f;
        private const float ResultDuration = 1.55f;
        private ItemHudKind _kind;
        private AnomalyItemStyle? _anomaly;
        private FirearmItem? _firearm;
        private UsableItem? _usable;
        private float _elapsed;
        private float _duration;
        private float _terminal = -1f;
        private string _label = string.Empty;
        private string _result = string.Empty;
        private int _ammoBefore;
        private int _ammoLatest;
        private float _stoppedFor;
        private bool _observed;
        private bool _demo;
        private bool _demoCancel;
        private bool _cancelled;

        private readonly bool _noticeLane;

        public ItemActionHud(string slotId, bool noticeLane = false)
        {
            SlotId = slotId;
            _noticeLane = noticeLane;
        }

        public string SlotId { get; }
        public bool ReducedMotion { get; set; }
        public float YCoordinate => _kind switch
        {
            ItemHudKind.Flashlight or ItemHudKind.Radio => 868f,
            ItemHudKind.Keycard => 912f,
            ItemHudKind.Projectile or ItemHudKind.Coin => 675f,
            _ => _noticeLane ? 675f : 571f
        };
        public float BaseVOffsetEm => 16.7f - YCoordinate / 30f;
        public string Alignment => _kind switch
        {
            ItemHudKind.Flashlight or ItemHudKind.Radio or ItemHudKind.Keycard => "right",
            _ => "center"
        };
        public bool IsAnimating { get; private set; }
        public bool IsTrackingLiveAction => _firearm != null || _usable != null;

        public static ItemHudKind Classify(ItemType type) => type switch
        {
            ItemType.Medkit => ItemHudKind.Medkit,
            ItemType.Painkillers => ItemHudKind.Painkillers,
            ItemType.Adrenaline => ItemHudKind.Adrenaline,
            ItemType.SCP330 => ItemHudKind.Candy,
            ItemType.SCP1509 => ItemHudKind.Anomaly,
            _ => AnomalyItemStyle.For(type) != null ? ItemHudKind.Anomaly : ItemHudKind.Generic
        };

        private static string DefaultLabel(ItemHudKind kind) => kind switch
        {
            ItemHudKind.Reload => "弹仓",
            ItemHudKind.Medkit => "医疗包",
            ItemHudKind.Painkillers => "止痛药",
            ItemHudKind.Adrenaline => "肾上腺素",
            ItemHudKind.Candy => "SCP-330 糖果",
            ItemHudKind.Anomaly => "异常道具",
            ItemHudKind.Projectile => "投掷道具",
            ItemHudKind.Flashlight => "手电",
            ItemHudKind.Radio => "无线电",
            ItemHudKind.Coin => "硬币",
            ItemHudKind.Keycard => "门禁卡",
            _ => "道具"
        };

        public void StartReload(FirearmItem firearm)
        {
            if (_firearm?.Serial == firearm.Serial)
                return;

            Begin(ItemHudKind.Reload, 8f);
            _firearm = firearm;
            _ammoBefore = _ammoLatest = Ammo(firearm);
        }

        public void StartUsing(UsableItem item)
        {
            if (_usable?.Serial == item.Serial)
                return;

            float duration = item.UseDuration;
            BeginUse(item.Type, duration > 0f && !float.IsInfinity(duration) ? duration : 1f);
            _usable = item;
        }

        public void ReportUsed(UsableItem item)
        {
            if (_firearm != null || (_usable != null && _usable.Serial != item.Serial))
                return;

            if (_usable?.Serial != item.Serial)
                BeginUse(item.Type, 0f);

            Finish(item.Type == ItemType.Medkit ? "治疗完成" : "使用完成");
        }

        public void CancelUsing(UsableItem item)
        {
            if (_usable?.Serial == item.Serial)
                Finish("已中断", cancelled: true);
        }

        public void HandleItemChanged(Item? previous, Item? current)
        {
            if (previous is null || previous.Serial == current?.Serial)
                return;

            if (_usable?.Serial == previous.Serial)
                Finish("已中断", cancelled: true);
            else if (_firearm?.Serial == previous.Serial)
                FinishReload(_firearm.IsDestroyed ? _ammoLatest : Ammo(_firearm));
        }

        public void Notify(ItemHudKind kind, string result, string? label = null)
        {
            Begin(kind, 0f, label);
            Finish(result);
        }

        public static bool IsNotice(ItemHudKind kind) => kind is ItemHudKind.Projectile or ItemHudKind.Flashlight or
            ItemHudKind.Radio or ItemHudKind.Coin or ItemHudKind.Keycard;

        public bool Demo(ItemHudKind kind, bool cancel)
        {
            if (IsTrackingLiveAction)
                return false;

            if (kind == ItemHudKind.Anomaly)
                BeginUse(ItemType.SCP500, 2.4f);
            else
                Begin(kind, 2.4f);
            _demo = true;
            if (IsNotice(kind))
            {
                Finish(kind switch
                {
                    ItemHudKind.Projectile => "已投出",
                    ItemHudKind.Flashlight => "已开启",
                    ItemHudKind.Radio => "频道已开启",
                    ItemHudKind.Coin => "正面",
                    _ => "卡片已查验"
                });
                return true;
            }
            _demoCancel = cancel;
            return true;
        }

        internal bool DemoAnomaly(ItemType type)
        {
            if (IsTrackingLiveAction || AnomalyItemStyle.For(type) is null)
                return false;

            BeginUse(type, 2.4f);
            _demo = true;
            return true;
        }

        private void BeginUse(ItemType type, float duration)
        {
            var style = AnomalyItemStyle.For(type);
            Begin(Classify(type), duration, style?.Label ?? (type == ItemType.SCP1509 ? "SCP-1509" : null));
            _anomaly = style;
        }

        public void Reset()
        {
            IsAnimating = false;
            _anomaly = null;
            _firearm = null;
            _usable = null;
        }

        private void Begin(ItemHudKind kind, float duration, string? label = null)
        {
            Reset();
            _kind = kind;
            _label = label ?? DefaultLabel(kind);
            _duration = duration;
            _elapsed = 0f;
            _stoppedFor = 0f;
            _terminal = -1f;
            _observed = _demo = _demoCancel = _cancelled = false;
            IsAnimating = true;
        }

        private void Finish(string result, bool cancelled = false)
        {
            _firearm = null;
            _usable = null;
            _terminal = 0f;
            _result = result;
            _cancelled = cancelled;
        }

        public void Tick(float dt, int frameIndex)
        {
            _elapsed += dt;
            if (_terminal >= 0f)
            {
                _terminal += dt;
                if (_terminal >= ResultDuration)
                    Reset();
                return;
            }

            if (_demo && _elapsed >= (_demoCancel ? _duration * 0.5f : _duration))
            {
                string result = _kind switch
                {
                    ItemHudKind.Reload => "已装填 +18  /  当前 30",
                    ItemHudKind.Medkit => "治疗完成",
                    _ => "使用完成"
                };
                Finish(_demoCancel ? "已中断" : result, _demoCancel);
                return;
            }

            if (_firearm is FirearmItem firearm)
            {
                if (!firearm.IsDestroyed)
                    _ammoLatest = Ammo(firearm);
                ObserveReload(!firearm.IsDestroyed && firearm.IsReloading, dt);
            }
            else if (_usable is UsableItem item)
            {
                ObserveUse(!item.IsDestroyed && item.IsUsing, dt);
            }
        }

        private void ObserveReload(bool reloading, float dt)
        {
            if (UpdateObservedState(reloading, dt))
                FinishReload(_ammoLatest);
            else if (!_observed && _elapsed >= StartGrace)
                FinishReload(_ammoLatest);
            else if (_elapsed >= _duration)
                Reset();
        }

        private void ObserveUse(bool usingItem, float dt)
        {
            if (UpdateObservedState(usingItem, dt))
                Finish("已中断", cancelled: true);
            else if ((!_observed && _elapsed >= StartGrace) || _elapsed >= _duration + 2f)
                Reset();
        }

        private bool UpdateObservedState(bool inProgress, float dt)
        {
            if (inProgress)
            {
                _observed = true;
                _stoppedFor = 0f;
            }
            else if (_observed)
            {
                _stoppedFor += dt;
            }
            return _stoppedFor >= EndGrace;
        }

        private static int Ammo(FirearmItem firearm) => firearm.StoredAmmo + firearm.ChamberedAmmo;

        private void FinishReload(int now)
        {
            if (now > _ammoBefore)
                Finish($"已装填 +{now - _ammoBefore}  /  当前 {now}");
            else if (_observed)
                Finish("装填中断", cancelled: true);
            else
                Reset();
        }

        public string Render()
        {
            if (!IsAnimating || (_terminal < 0f && !_demo && !_observed))
                return string.Empty;

            float alpha = _terminal < 0f ? 1f : Easing.SmoothStep((ResultDuration - _terminal) / 0.38f);
            float p = Math.Min(0.99f, Easing.Clamp01(_elapsed / Math.Max(0.1f, _duration)));
            string color = _cancelled ? "#FFB086" : _anomaly?.Color ?? Accent(_kind);
            string visual = CurrentVisual(p);
            string action = _anomaly?.Action ?? "使用中";
            string status = _terminal >= 0f ? _result : _kind == ItemHudKind.Reload ? "装填中" : $"{action}  {(int)(p * 100f),2}%";
            string separator = _kind is ItemHudKind.Radio or ItemHudKind.Flashlight ? "  /  " : "    ";
            string label = _demo ? "[预览] " + _label : _label;
            return "<size=22>" + TmpMotionBuilder.Colored("<mspace=0.61em>" + visual + "</mspace>", color, alpha) +
                TmpMotionBuilder.Colored(separator + label, "#EFF4FC", alpha) +
                TmpMotionBuilder.Colored(separator + status, color, alpha) + "</size>";
        }

        private string CurrentVisual(float progress)
        {
            if (_cancelled)
                return "[X]";
            if (_anomaly != null)
                return _anomaly.Visual(progress, _terminal >= 0f, ReducedMotion);
            if (_terminal >= 0f)
                return TerminalVisual(_kind, ReducedMotion ? 1f : _terminal);
            return ActiveVisual(_kind, progress, ReducedMotion ? 0f : _elapsed);
        }

        private static string ActiveVisual(ItemHudKind kind, float progress, float elapsed)
        {
            int phase = (int)(elapsed * 7f);
            return kind switch
            {
                ItemHudKind.Reload => "[" + new string('-', phase % 6) + "#" + new string('-', 5 - phase % 6) + "]",
                ItemHudKind.Medkit => (progress >= 0.33f ? "[+]" : "[ ]") + (progress >= 0.66f ? "[+]" : "[ ]") + "[ ]",
                ItemHudKind.Painkillers => (phase % 3) switch { 0 => "._.", 1 => "_/^", _ => "/^_" },
                ItemHudKind.Adrenaline => Rails(1 + (int)(progress * 5)),
                ItemHudKind.Candy => progress < 0.33f ? "(*) .  ." : progress < 0.67f ? " . (*) ." : " .  .(*)",
                ItemHudKind.Anomaly => "[" + new string('|', 1 + (int)(progress * 6f)) + new string('.', 6 - (int)(progress * 6f)) + "]",
                _ => "..."
            };
        }

        private static string Rails(int ticks) => new string('.', 5 - ticks) + new string('=', ticks) + "||" +
            new string('=', ticks) + new string('.', 5 - ticks);

        private static string TerminalVisual(ItemHudKind kind, float age) => kind switch
        {
            ItemHudKind.Medkit => "[+][+][+]",
            ItemHudKind.Projectile => age < 0.18f ? "> . ." : age < 0.32f ? ". > ." : ". . >",
            ItemHudKind.Flashlight => age < 0.18f ? "[ > ]" : "[=>>]",
            ItemHudKind.Radio => age < 0.15f ? ")  " : age < 0.3f ? ")) " : ")))",
            ItemHudKind.Coin => age < 0.13f ? "(|)" : "(*)",
            ItemHudKind.Keycard => "[ID]",
            ItemHudKind.Anomaly => "[|||]",
            _ => "[OK]"
        };

        private static string Accent(ItemHudKind kind) => kind switch
        {
            ItemHudKind.Reload => "#8AC6FF",
            ItemHudKind.Medkit => "#8EE9B5",
            ItemHudKind.Painkillers => "#B8EAF3",
            ItemHudKind.Adrenaline or ItemHudKind.Coin => "#FFD477",
            ItemHudKind.Candy => "#FDAACD",
            ItemHudKind.Anomaly => "#CCB5FF",
            ItemHudKind.Projectile => "#FFAD89",
            ItemHudKind.Flashlight or ItemHudKind.Keycard => "#D9E2EC",
            _ => "#8AD5DF"
        };
    }
}
