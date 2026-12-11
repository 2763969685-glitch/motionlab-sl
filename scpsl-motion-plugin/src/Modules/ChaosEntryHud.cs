using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using MotionLabSL.Core;
using PlayerRoles;

namespace MotionLabSL.Modules
{
    internal sealed class ChaosEntryHud
    {
        private const float Duration = 7f;
        private const string Olive = "#B9C779";
        private const string Amber = "#FFBC68";
        private const string White = "#E3E7D5";
        private float _elapsed;
        private bool _preview;
        private string _role = string.Empty;

        public bool IsActive { get; private set; }

        public void Start(RoleTypeId role, bool preview = false)
        {
            _role = role switch
            {
                RoleTypeId.ChaosConscript => "征召兵",
                RoleTypeId.ChaosMarauder => "掠夺者",
                RoleTypeId.ChaosRepressor => "镇压者",
                _ => "步枪手"
            };
            _preview = preview;
            _elapsed = 0f;
            IsActive = true;
        }

        public void Stop() => IsActive = false;

        public void AppendFrame(List<HintLayer> layers, Player player, float dt)
        {
            if (_elapsed >= Duration)
            {
                Stop();
                return;
            }

            float time = _elapsed;
            float exit = Easing.Clamp01((Duration - time) / 0.65f);
            float Sync(float delay) => Easing.SmoothStep((time - delay) / 0.5f);
            void Row(string id, float y, float nativeY, string alignment, string value, string color, float delay, int size = 19)
            {
                float alpha = exit * Sync(delay);
                if (alpha > 0f)
                    layers.Add(new HintLayer("chaos_" + id, y, nativeY, alignment,
                        $"<size={size}>{TmpMotionBuilder.Colored(value, color, alpha)}</size>"));
            }

            int hp = _preview ? 100 : (int)Math.Ceiling(player.Health);
            int maxHp = _preview ? 100 : (int)Math.Ceiling(player.MaxHealth);
            float scan = Easing.SmoothStep((time - 0.35f) / 1.35f);
            int segments = (int)(scan * 12f);
            string channel = time < 1.7f ? $"接入私频  {(int)(scan * 100)}%" : "私频已接通";
            string strip = new string('█', segments) + new string('░', 12 - segments);

            Row("header", 94f, 13.5f, "center", "CHAOS INSURGENCY  /  混沌分裂者", Olive, 0f, 25);
            Row("identity", 235f, 5.8f, "left", $"[ 身份 ]  {_role}", Olive, 0.25f);
            Row("link", 265f, 4.85f, "left", $"{channel}  [{strip}]", Amber, 0.35f);
            Row("vitals", 295f, 3.9f, "left", $"生命体征  {hp} / {maxHp} HP", White, 0.7f);
            Row("orders", 235f, 5.8f, "right", "[ 行动指令 ]", Amber, 1.35f);
            Row("extract", 265f, 4.85f, "right", "接应 D 级人员 · 护送撤离", White, 1.7f);
            Row("opposition", 295f, 3.9f, "right", "突破基金会封锁", White, 2.05f);
            Row("status", 800f, -10.5f, "center", _preview ? "[ 演示 ]  私频简报已接收" : "[ 就绪 ]  私频简报已接收", Olive, 2.55f, 17);

            _elapsed += dt;
        }
    }
}
