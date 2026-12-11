using System;
using LabApi.Features.Wrappers;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    internal enum ItemHudKind { Reload, Medkit, Painkillers, Adrenaline, Candy, Anomaly, Projectile, Flashlight, Radio, Coin, Keycard, Generic }

    internal sealed class ItemActionHud : IMotionWidget
    {
        private ItemHudKind _kind;
        private FirearmItem? _firearm;
        private UsableItem? _usable;
        private float _elapsed;
        private float _duration;
        private float _terminal = -1f;
        private string _label = string.Empty;
        private string _result = string.Empty;
        private int _ammoBefore;
        private bool _observed;
        private bool _demo;
        private bool _cancelled;

        public string SlotId => "motion_item_action";
        public float YCoordinate => _kind switch
        {
            ItemHudKind.Flashlight or ItemHudKind.Radio => 868f,
            ItemHudKind.Keycard => 912f,
            ItemHudKind.Projectile or ItemHudKind.Coin => 675f,
            _ => 571f
        };
        public float BaseVOffsetEm => 16.7f - YCoordinate / 30f;
        public string Alignment => _kind switch
        {
            ItemHudKind.Flashlight or ItemHudKind.Radio or ItemHudKind.Keycard => "right",
            _ => "center"
        };
        public bool IsAnimating { get; private set; }

        public static ItemHudKind Classify(ItemType type) => type switch
        {
            ItemType.Medkit => ItemHudKind.Medkit,
            ItemType.Painkillers => ItemHudKind.Painkillers,
            ItemType.Adrenaline => ItemHudKind.Adrenaline,
            ItemType.SCP330 => ItemHudKind.Candy,
            ItemType.SCP500 or ItemType.SCP207 or ItemType.AntiSCP207 or ItemType.SCP268 or ItemType.SCP1853 or
                ItemType.SCP1344 or ItemType.SCP1576 or ItemType.SCP1509 => ItemHudKind.Anomaly,
            _ => ItemHudKind.Generic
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
            _ammoBefore = Ammo(firearm);
        }

        public void StartUsing(UsableItem item)
        {
            if (_usable?.Serial == item.Serial)
                return;

            float duration = item.UseDuration;
            Begin(Classify(item.Type), duration > 0f && !float.IsInfinity(duration) ? duration : 1f, ItemLabel(item.Type));
            _usable = item;
        }

        public void ReportUsed(UsableItem item)
        {
            if (_firearm != null || (_usable != null && _usable.Serial != item.Serial))
                return;

            if (_usable?.Serial != item.Serial)
                Begin(Classify(item.Type), 0f, ItemLabel(item.Type));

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
                FinishReload(_firearm);
        }

        public void Notify(ItemHudKind kind, string result, string? label = null)
        {
            if (_firearm != null || _usable != null)
                return;

            Begin(kind, 0f, label);
            Finish(result);
        }

        public void Demo(ItemHudKind kind, bool cancel)
        {
            Begin(kind, 2.4f, kind == ItemHudKind.Anomaly ? "SCP-500" : null);
            _demo = true;
            if (kind is ItemHudKind.Projectile or ItemHudKind.Flashlight or ItemHudKind.Radio or ItemHudKind.Coin or ItemHudKind.Keycard)
            {
                Finish(kind switch
                {
                    ItemHudKind.Projectile => "已投出",
                    ItemHudKind.Flashlight => "已开启",
                    ItemHudKind.Radio => "频道已开启",
                    ItemHudKind.Coin => "正面",
                    _ => "卡片已查验"
                });
                return;
            }
            _cancelled = cancel;
        }

        public void Reset()
        {
            IsAnimating = false;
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
            _terminal = -1f;
            _observed = _demo = _cancelled = false;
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
                if (_terminal >= 1.35f)
                    Reset();
                return;
            }

            if (_demo && _elapsed >= (_cancelled ? _duration * 0.5f : _duration))
            {
                Finish(_cancelled ? "已中断" : _kind == ItemHudKind.Reload ? "30 / 30" : "使用完成", _cancelled);
                return;
            }

            if (_firearm is FirearmItem firearm)
            {
                if (firearm.IsReloading)
                    _observed = true;
                else if (_observed || Ammo(firearm) > _ammoBefore)
                    FinishReload(firearm);
                else if (_elapsed >= 0.5f)
                    Reset();

                if (_elapsed >= _duration && _firearm != null)
                    FinishReload(firearm);
            }
            else if (_usable is UsableItem item)
            {
                if (item.IsUsing)
                    _observed = true;
                else if (!_observed && _elapsed >= 0.5f)
                    Reset();
                else if (_elapsed > _duration + 0.65f)
                    Reset();
            }
        }

        private static int Ammo(FirearmItem firearm) => firearm.StoredAmmo + firearm.ChamberedAmmo;

        private void FinishReload(FirearmItem firearm)
        {
            int now = Ammo(firearm);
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

            float alpha = _terminal < 0f ? 1f : Easing.SmoothStep((1.35f - _terminal) / 0.4f);
            float p = Math.Min(0.99f, Easing.Clamp01(_elapsed / Math.Max(0.1f, _duration)));
            string color = _cancelled ? "#FFB086" : Accent(_kind);
            string visual = _terminal >= 0f ? TerminalVisual(_kind, _cancelled) : ActiveVisual(_kind, p, _elapsed);
            string status = _terminal >= 0f ? _result : _kind == ItemHudKind.Reload ? "装填中" : $"{(int)(p * 100f)}%";
            string separator = _kind is ItemHudKind.Radio or ItemHudKind.Flashlight ? "  /  " : "    ";
            string label = _demo ? "[预览] " + _label : _label;
            return "<size=21>" + TmpMotionBuilder.Colored(visual + separator + label, color, alpha) +
                TmpMotionBuilder.Colored(separator + status, "#EFF4FC", alpha) + "</size>";
        }

        private static string ActiveVisual(ItemHudKind kind, float progress, float elapsed)
        {
            int phase = (int)(elapsed * 7f);
            return kind switch
            {
                ItemHudKind.Reload => "[" + new string('-', phase % 6) + "#" + new string('-', 5 - phase % 6) + "]",
                ItemHudKind.Medkit => (progress >= 0.33f ? "[+]" : "[ ]") + (progress >= 0.66f ? "[+]" : "[ ]") + "[ ]",
                ItemHudKind.Painkillers => (phase % 3) switch { 0 => "._.", 1 => "_/^", _ => "/^_" },
                ItemHudKind.Adrenaline => new string('=', 1 + (int)(progress * 5)) + ">> <<" + new string('=', 1 + (int)(progress * 5)),
                ItemHudKind.Candy => progress < 0.5f ? "(*) . ." : ". (*) .",
                ItemHudKind.Anomaly => "[" + new string('|', 1 + (int)(progress * 6f)) + "]",
                _ => "..."
            };
        }

        private static string TerminalVisual(ItemHudKind kind, bool cancelled) => cancelled ? "[X]" : kind switch
        {
            ItemHudKind.Medkit => "[+][+][+]",
            ItemHudKind.Projectile => ". . >",
            ItemHudKind.Flashlight => "[=>>]",
            ItemHudKind.Radio => ")))",
            ItemHudKind.Coin => "(*)",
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

        private static string? ItemLabel(ItemType type) => type switch
        {
            ItemType.SCP500 or ItemType.SCP207 or ItemType.SCP268 or ItemType.SCP1853 or
                ItemType.SCP1344 or ItemType.SCP1576 or ItemType.SCP1509 => type.ToString().Insert(3, "-"),
            ItemType.AntiSCP207 => "反向 SCP-207",
            _ => null
        };
    }
}
