using System;
using System.Collections.Generic;
using MotionLabSL.Core;
using PlayerRoles;

namespace MotionLabSL.Modules
{
    internal enum FactionEntryStyle { Scientist, ClassD, Guard, Ntf, Scp, Scp079 }

    internal sealed class FactionEntryHud
    {
        private const float Duration = 6f;
        private FactionEntryStyle _style;
        private RoleTypeId _role;
        private float _elapsed;

        public bool IsActive { get; private set; }

        public bool StartForRole(RoleTypeId role)
        {
            FactionEntryStyle? style = role switch
            {
                RoleTypeId.Scientist => FactionEntryStyle.Scientist,
                RoleTypeId.ClassD => FactionEntryStyle.ClassD,
                RoleTypeId.FacilityGuard => FactionEntryStyle.Guard,
                RoleTypeId.NtfCaptain or RoleTypeId.NtfSergeant or RoleTypeId.NtfPrivate or RoleTypeId.NtfSpecialist => FactionEntryStyle.Ntf,
                RoleTypeId.Scp079 => FactionEntryStyle.Scp079,
                RoleTypeId.Scp049 or RoleTypeId.Scp0492 or RoleTypeId.Scp096 or RoleTypeId.Scp106 or RoleTypeId.Scp173 or RoleTypeId.Scp939 or RoleTypeId.Scp3114
                    => FactionEntryStyle.Scp,
                _ => null
            };
            if (!style.HasValue)
                return false;

            Start(style.Value, role);
            return true;
        }

        private void Start(FactionEntryStyle style, RoleTypeId role)
        {
            _style = style;
            _role = role;
            _elapsed = 0f;
            IsActive = true;
        }

        public void Stop() => IsActive = false;

        public void AppendFrame(List<HintLayer> layers, float dt, bool reducedMotion)
        {
            if (_elapsed >= Duration)
            {
                Stop();
                return;
            }

            float time = _elapsed;
            float fade = Easing.SmoothStep((Duration - time) / 0.75f);
            void Row(string id, float y, string alignment, string text, string color, float delay, int size = 20, float opacity = 1f)
            {
                float entrance = Easing.SmoothStep((time - delay) / 0.36f);
                float alpha = fade * entrance * opacity;
                if (alpha < 1f / 255f || text.Length == 0)
                    return;

                if (!reducedMotion)
                    y += 8f * (1f - entrance);

                layers.Add(new HintLayer("faction_" + id, y, 16.7f - y / 30f, alignment,
                    $"<size={size}>{TmpMotionBuilder.Colored(text, color, alpha)}</size>"));
            }

            switch (_style)
            {
                case FactionEntryStyle.Scientist:
                {
                    const string ice = "#ACDBE5";
                    float scan = Easing.SmoothStep((time - 0.45f) / 1.2f);
                    Row("file", 176f, "left", "基金会人员档案   /   RESEARCH", ice, 0f, 19);
                    Row("title", 216f, "left", "科学家", "#F4FCFF", 0.18f, 31);
                    Row("scan", 266f, "left", scan >= 1f ? "凭证已核验" : $"{Blocks(scan)}   {Percent(scan)}%", ice, 0.42f, 19);
                    const string evacuation = "优先撤离 · 寻找门禁卡并联系安保";
                    string instructions = reducedMotion ? evacuation : TmpMotionBuilder.Typewriter(evacuation, (time - 1.6f) / 1.15f, false);
                    Row("brief", 309f, "left", instructions, "#F4FCFF", 1.6f, 21);
                    break;
                }
                case FactionEntryStyle.ClassD:
                {
                    const string orange = "#FFA963";
                    int ticks = (int)(Easing.SmoothStep(time / 0.72f) * 10f);
                    Row("stamp", 707f, "center", "[  D-CLASS  /  D 级人员  ]", orange, 0.08f, 27);
                    Row("rule", 750f, "center", new string('=', ticks) + "   " + new string('=', ticks), "#E99163", 0.1f, 15);
                    const float changeAt = 2.55f;
                    bool second = time >= changeAt;
                    float taskAlpha = Easing.SmoothStep(Math.Abs(time - changeAt) / 0.24f);
                    Row("brief", 793f, "center", second ? "02 / 02   寻找通向地表的出口" : "01 / 02   搜寻门禁卡",
                        "#FFF0D9", 0.62f, 23, taskAlpha);
                    break;
                }
                case FactionEntryStyle.Guard:
                {
                    const string green = "#91D9BB";
                    Row("title", 180f, "right", "设施警卫   /   SECURITY", green, 0f, 28);
                    Row("check1", 230f, "right", "01   与科学家会合", "#EAF8F3", 0.48f, 22);
                    Row("check2", 272f, "right", "02   护送人员撤离", "#EAF8F3", 0.91f, 22);
                    Row("check3", 314f, "right", "03   留意异常实体", "#EAF8F3", 1.34f, 22);
                    Row("status", 367f, "right", "简报已下发", green, 1.8f, 19);
                    break;
                }
                case FactionEntryStyle.Ntf:
                {
                    const string blue = "#74B8FF";
                    string rank = _role switch
                    {
                        RoleTypeId.NtfCaptain => "指挥官",
                        RoleTypeId.NtfSergeant => "中士",
                        RoleTypeId.NtfSpecialist => "收容专家",
                        _ => "列兵"
                    };
                    int sweep = (int)(Easing.SmoothStep(time / 1.25f) * 12f);
                    Row("call", 115f, "center", $"E-11   /   九尾狐 {rank}", blue, 0f, 30);
                    Row("sweep", 163f, "center", $"[{new string('-', sweep)}+{new string('-', sweep)}]", blue, 0.16f, 19);
                    Row("escort", 230f, "left", "01   接应科研人员", "#DFEEFF", 0.8f, 22);
                    Row("contain", 230f, "right", "02   重新收容异常", "#DFEEFF", 1.26f, 22);
                    Row("ready", 815f, "center", "E-11  /  部署简报完毕", blue, 1.88f, 20);
                    break;
                }
                case FactionEntryStyle.Scp:
                {
                    const string red = "#FF8795";
                    string code = _role == RoleTypeId.Scp0492
                        ? "SCP-049-2"
                        : _role.ToString().ToUpperInvariant().Replace("SCP", "SCP-");
                    string title = reducedMotion ? code : TmpMotionBuilder.ScrambleText(code,
                        Easing.Clamp01((time - 0.3f) / 0.8f), (int)(time * 8f), red);
                    Row("alert", 116f, "center", "[ 收容状态失效 ]", red, 0f, 22);
                    Row("id", 180f, "center", title, "#FFD5DA", 0.3f, 34);
                    Row("brief", 798f, "center", "突破封锁  /  阻止人类撤离", red, 1.35f, 19);
                    break;
                }
                case FactionEntryStyle.Scp079:
                {
                    const string phosphor = "#C8E89B";
                    float boot = Easing.SmoothStep((time - 0.4f) / 1.6f);
                    Row("boot", 152f, "left", "> SCP-079 / 本地终端", phosphor, 0f, 27);
                    Row("read", 201f, "left", "> 读取操作界面", phosphor, 0.4f, 21);
                    Row("bar", 240f, "left", $"  {Blocks(boot)}  {Percent(boot)}%", "#EBFFD0", 0.6f, 19);
                    Row("tip", 293f, "left", "> 切换摄像头检查区域", phosphor, 1.45f, 21);
                    Row("state", 152f, "right", time < 2f ? "BOOT" : "READY", phosphor, 0.38f, 21);
                    break;
                }
            }

            _elapsed += dt;
        }

        private static int Percent(float value) => (int)Math.Round(value * 100f);

        private static string Blocks(float value)
        {
            int cells = (int)(value * 12f);
            return new string('█', cells) + new string('░', 12 - cells);
        }
    }
}
