using System;
using System.Text;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    /// <summary>
    /// MTF Tau-5「轮回 / SAMSARA」三线程联合入场动画的阶段枚举。
    /// 可由 ArmorEntranceRig / LEAK-02 逐帧同步，也可自动连播全流程。
    /// </summary>
    public enum SamsaraStage
    {
        Inactive = 0,
        /// <summary>28.0s 第一人称穿甲（0.0-0.65s 神经睁眼 / 0.65-22.0s 装配电焊点火 / 22.0-25.0s 面罩气密 / 25.0-28.0s 泄压开门）。</summary>
        Assembly = 1,
        /// <summary>2.65s 推进至 POD-01 轨道投放舱。</summary>
        PodTransfer = 2,
        /// <summary>7.0s~12.0s ORBITAL-07 巨型地球与空间站全景 + 模块化以太基座充能发射。</summary>
        OrbitalStation = 3,
        /// <summary>10.0s 第一人称平视高速轨道坠落 + 等离子黑障 + P.E.C. 0→100% 过载。</summary>
        OrbitalDrop = 4,
        /// <summary>0.86s 触地 P.E.C. 势能脉冲白光释放与开战交接。</summary>
        ImpactWhiteout = 5
    }

    /// <summary>
    /// 全流程剧场级 UI 状态引擎（同步驱动 顶部状态条 / 左侧遥测 / 右侧遥测 / 底部宽银幕字幕 4 个独立 HSM 槽位）。
    /// 当剧场模式激活时，自动接管画面四周，完全留空中心准星与 3D 机械臂/巨型地球视野。
    /// </summary>
    public sealed class SamsaraCinematicController
    {
        public bool IsActive => _stage != SamsaraStage.Inactive;
        public SamsaraStage CurrentStage => _stage;
        public float StageSeconds => _t;

        private SamsaraStage _stage = SamsaraStage.Inactive;
        private bool _autoAdvance;
        private float _t;
        private int _seed;
        private string _codename = "IRANTU";
        private int _iteration = 43;
        private float _externalMetric = -1f;

        // 4 个独立渲染文本缓存（供 4 个槽位 Widget 读取）
        internal string TopText { get; private set; } = string.Empty;
        internal string LeftText { get; private set; } = string.Empty;
        internal string RightText { get; private set; } = string.Empty;
        internal string BottomText { get; private set; } = string.Empty;

        public void StartAuto(SamsaraStage startStage = SamsaraStage.Assembly, string codename = "IRANTU", int iteration = 43, float startSeconds = 0f)
        {
            _stage = startStage == SamsaraStage.Inactive ? SamsaraStage.Assembly : startStage;
            _autoAdvance = true;
            _t = Math.Max(0f, float.IsNaN(startSeconds) ? 0f : startSeconds);
            _codename = string.IsNullOrWhiteSpace(codename) ? "IRANTU" : codename.ToUpperInvariant();
            _iteration = iteration > 0 ? iteration : 43;
            _externalMetric = -1f;
            RebuildAll();
        }

        public void SyncExternal(SamsaraStage stage, float stageSeconds, float customMetric01 = -1f, string? codename = null, int iteration = 0)
        {
            _stage = stage;
            _autoAdvance = false;
            _t = Math.Max(0f, float.IsNaN(stageSeconds) ? 0f : stageSeconds);
            _externalMetric = customMetric01;
            if (!string.IsNullOrWhiteSpace(codename)) _codename = codename!.ToUpperInvariant();
            if (iteration > 0) _iteration = iteration;

            if (_stage == SamsaraStage.Inactive)
            {
                ClearTexts();
                return;
            }

            RebuildAll();
        }

        public void Stop()
        {
            _stage = SamsaraStage.Inactive;
            _autoAdvance = false;
            _t = 0f;
            ClearTexts();
        }

        public void Tick(float dt, int frameIndex)
        {
            if (_stage == SamsaraStage.Inactive) return;

            _seed = frameIndex;
            if (_autoAdvance)
            {
                _t += dt;
                AdvanceStageIfNeeded();
            }

            if (_stage != SamsaraStage.Inactive)
                RebuildAll();
            else
                ClearTexts();
        }

        private void AdvanceStageIfNeeded()
        {
            switch (_stage)
            {
                case SamsaraStage.Assembly when _t >= 28.0f:
                    _stage = SamsaraStage.PodTransfer;
                    _t = 0f;
                    break;
                case SamsaraStage.PodTransfer when _t >= 2.65f:
                    _stage = SamsaraStage.OrbitalStation;
                    _t = 0f;
                    break;
                case SamsaraStage.OrbitalStation when _t >= 7.0f:
                    _stage = SamsaraStage.OrbitalDrop;
                    _t = 0f;
                    break;
                case SamsaraStage.OrbitalDrop when _t >= 10.0f:
                    _stage = SamsaraStage.ImpactWhiteout;
                    _t = 0f;
                    break;
                case SamsaraStage.ImpactWhiteout when _t >= 1.2f:
                    Stop();
                    break;
            }
        }

        private void ClearTexts()
        {
            TopText = string.Empty;
            LeftText = string.Empty;
            RightText = string.Empty;
            BottomText = string.Empty;
        }

        private void RebuildAll()
        {
            switch (_stage)
            {
                case SamsaraStage.Assembly:
                    BuildAssembly(_t);
                    break;
                case SamsaraStage.PodTransfer:
                    BuildPodTransfer(_t);
                    break;
                case SamsaraStage.OrbitalStation:
                    BuildOrbitalStation(_t);
                    break;
                case SamsaraStage.OrbitalDrop:
                    BuildOrbitalDrop(_t);
                    break;
                case SamsaraStage.ImpactWhiteout:
                    BuildImpact(_t);
                    break;
                default:
                    ClearTexts();
                    break;
            }
        }

        // ==================== 阶段 1：28 秒第一人称穿甲 + 气密目镜开机 ====================
        private void BuildAssembly(float t)
        {
            if (t < 0.65f)
            {
                float p = Easing.EaseOutExpo(t / 0.65f);
                float sync = 62f + 37.4f * p;
                string dec = TmpMotionBuilder.ScrambleText("DIRECT NEURAL LINK", p, _seed, "#22E8FF", p);
                TopText = $"<size=19>{TmpMotionBuilder.Colored("┃", "#22E8FF", p)} {TmpMotionBuilder.Colored(dec, "#D8E4F0", p)} {TmpMotionBuilder.Colored("|", "#3B82D6", p)} {TmpMotionBuilder.Colored($"CORTEX SYNC {sync:0.0}%", "#22E8FF", p)} {TmpMotionBuilder.Colored("┃", "#22E8FF", p)}</size>";
                LeftText = $"<size=15>{TmpMotionBuilder.Colored($"┃ HOST: {_codename}", "#22E8FF", p)}\n{TmpMotionBuilder.Colored($"┃ ITERATION #{_iteration}", "#D8E4F0", p)}</size>";
                RightText = $"<size=15>{TmpMotionBuilder.Colored("MTF TAU-5 // SAMSARA ┃", "#22E8FF", p)}\n{TmpMotionBuilder.Colored("BAY-04 唤醒中... ┃", "#8A99AD", p)}</size>";
                BottomText = $"<size=18><cspace={(0.32f * (1f - p) + 0.06f):F2}em><b>{TmpMotionBuilder.Colored("突触链路接通 · 轮回启动", "#22E8FF", p)}</b></cspace></size>";
                return;
            }

            if (t < 22.0f)
            {
                // 0.65s - 22.0s：装配期极简边缘遥测，不挡机械臂
                float pOpen = Easing.EaseOutExpo((t - 0.65f) / 0.7f);
                float calP = Seg(t, 0.65f, 3.75f);
                bool chestOk = t >= 7.05f;
                bool armOk = t >= 7.42f;
                float waistP = Seg(t, 9.14f, 11.55f);
                bool welding = t >= 12.85f && t <= 14.55f;
                float weldP = Seg(t, 12.85f, 14.55f);
                float coreP = Smooth(Seg(t, 15.18f, 17.20f));
                float totalP = Easing.Clamp01(t / 22.0f * 0.85f);
                float mpa = welding ? 24.0f : (13.8f + 7.4f * Math.Abs((float)Math.Sin(t * 0.72f)));

                TopText = $"<size=18>{TmpMotionBuilder.Colored("[", "#3B82D6", pOpen)} {TmpMotionBuilder.Colored("●", "#22E8FF", pOpen)} {TmpMotionBuilder.Colored($"BAY-04 // PROJECT SAMSARA  |  T+{t:00.0}s", "#D8E4F0", pOpen)} {TmpMotionBuilder.Colored("]", "#3B82D6", pOpen)}</size>";

                string StatusTag(bool ok, bool active, float val)
                {
                    if (ok) return TmpMotionBuilder.Colored("[LOCK]", "#34D399", pOpen);
                    if (active) return TmpMotionBuilder.Colored($"{val * 100f,3:0}%", "#22E8FF", pOpen);
                    return TmpMotionBuilder.Colored("WAIT", "#64748B", pOpen);
                }

                var l = new StringBuilder(320);
                l.Append($"<size=15><b>{TmpMotionBuilder.Colored("┃ SUIT BIT · 装配队列", "#22E8FF", pOpen)}</b>\n");
                l.Append($"{TmpMotionBuilder.Colored("┃ 光学测绘  ", "#D8E4F0", pOpen)}{StatusTag(calP >= 1f, calP > 0f, calP)}\n");
                l.Append($"{TmpMotionBuilder.Colored("┃ 胸甲主壳  ", "#D8E4F0", pOpen)}{StatusTag(chestOk, t >= 3.75f && !chestOk, Seg(t, 3.75f, 7.05f))}\n");
                l.Append($"{TmpMotionBuilder.Colored("┃ 护臂卡扣  ", "#D8E4F0", pOpen)}{StatusTag(armOk, t >= 3.75f && !armOk, Seg(t, 3.75f, 7.42f))}\n");
                l.Append($"{TmpMotionBuilder.Colored("┃ 腰部挂具  ", "#D8E4F0", pOpen)}{StatusTag(waistP >= 1f, waistP > 0f && waistP < 1f, waistP)}\n");
                l.Append($"{TmpMotionBuilder.Colored("┃ 肩甲电焊  ", "#D8E4F0", pOpen)}{(welding ? TmpMotionBuilder.Colored($"ARC {weldP * 100f:0}%", "#22E8FF", pOpen) : StatusTag(weldP >= 1f, false, 0f))}\n");
                l.Append($"{TmpMotionBuilder.Colored("┃ 以太核心  ", "#D8E4F0", pOpen)}{StatusTag(coreP >= 1f, coreP > 0f && coreP < 1f, coreP)}</size>");
                LeftText = l.ToString();

                string mpaBar = TmpMotionBuilder.BuildSubPixelBar(mpa / 24f, 8, "#22E8FF", "#FFFFFF", "#475569", alpha: pOpen);
                string totBar = TmpMotionBuilder.BuildSubPixelBar(totalP, 8, "#3B82D6", "#FFFFFF", "#475569", alpha: pOpen);
                string subHint = t >= 17.5f ? TmpMotionBuilder.Colored("弧面面罩下行扣合中 ┃", "#22E8FF", pOpen)
                    : t >= 15.9f ? TmpMotionBuilder.Colored("L/R 伺服腕部扭矩自检 ┃", "#22E8FF", pOpen)
                    : TmpMotionBuilder.Colored("待面罩闭合启动气密自检 ┃", "#8A99AD", pOpen);

                RightText = $"<size=15><b>{TmpMotionBuilder.Colored("TELEMETRY · 装配遥测 ┃", "#22E8FF", pOpen)}</b>\n" +
                    $"{TmpMotionBuilder.Colored($"液压峰值 {mpa:0.0} MPa", "#D8E4F0", pOpen)} {mpaBar} {TmpMotionBuilder.Colored("┃", "#22E8FF", pOpen)}\n" +
                    $"{TmpMotionBuilder.Colored($"装配进度 {totalP * 100f:0}%", "#D8E4F0", pOpen)} {totBar} {TmpMotionBuilder.Colored("┃", "#22E8FF", pOpen)}\n" +
                    $"{TmpMotionBuilder.Colored($"宿主 {_codename} #{_iteration} ┃", "#8A99AD", pOpen)}\n" +
                    $"{subHint}</size>";

                if (welding)
                {
                    float flash = 0.65f + 0.35f * Easing.Pulse(t, 0.25f);
                    BottomText = $"<size=19><b>{TmpMotionBuilder.Colored($"[ARC] 高压电弧焊缝锁定 · {weldP * 100f:0}%", "#22E8FF", flash)}</b></size>";
                }
                else if (t >= 15.18f && t < 17.5f)
                {
                    BottomText = $"<size=19><b>{TmpMotionBuilder.Colored($"以太动力炉点火 · AETHER REACTOR {coreP * 100f:0}%", "#22E8FF")}</b></size>";
                }
                else if (t >= 17.5f)
                {
                    BottomText = $"<size=18>{TmpMotionBuilder.Colored("弧面头盔面罩下落 · 即将接管光学目镜", "#D8E4F0")}</size>";
                }
                else
                {
                    BottomText = string.Empty;
                }
                return;
            }

            // 22.0s - 28.0s：面罩扣死高潮 · 两侧轮回目镜 HUD 全量自检 + 气密测试 0→100% + 泄压开门
            float sealP = _externalMetric >= 0f ? Easing.Clamp01(_externalMetric) : Smooth(Seg(t, 22.65f, 24.50f));
            int sealPct = (int)Math.Round(sealP * 100f);
            bool sealOk = t >= 24.50f || sealPct >= 100;
            bool venting = t >= 25.0f && t < 27.10f;
            bool exitClear = t >= 27.10f;

            float kpa = 76.0f + 25.3f * sealP;
            float o2 = 94.0f + 5.8f * sealP;
            int armorPct = (int)Math.Round(Easing.EaseOutExpo(Seg(t, 22.10f, 23.0f)) * 100f);
            int powerPct = (int)Math.Round(Easing.EaseOutExpo(Seg(t, 22.20f, 23.2f)) * 100f);
            int bpm = (int)Math.Round(86f - 12f * sealP);
            float bayKpa = venting ? 101.3f * (1f - Seg(t, 25.0f, 27.10f) * 0.44f) : 101.3f;

            string sealCol = sealOk ? "#34D399" : "#22E8FF";
            string hdrL = TmpMotionBuilder.ScrambleText("VISOR // 气密与防护", Seg(t, 22.05f, 22.65f), _seed, "#22E8FF");
            string hdrR = TmpMotionBuilder.ScrambleText("TAU-5 // 轮回核心", Seg(t, 22.05f, 22.65f), _seed, "#22E8FF");

            TopText = exitClear
                ? $"<size=19><b>{TmpMotionBuilder.Colored("┃ ● VISOR ONLINE  |  ALL SYSTEMS GREEN  |  气密门开启 ┃", "#34D399")}</b></size>"
                : sealOk
                ? $"<size=19><b>{TmpMotionBuilder.Colored($"┃ ● 气密核验通过 [100%]  |  {(venting ? "装配舱均压泄压中" : "双侧锁环锁死")} ┃", "#22E8FF")}</b></size>"
                : $"<size=19><b>{TmpMotionBuilder.Colored($"┃ ● 头盔目镜上线  |  HERMETIC SEAL 气密加压 {sealPct}% ┃", "#22E8FF")}</b></size>";

            float RowA(int idx) => Easing.EaseOutExpo(Seg(t, 22.08f + idx * 0.10f, 22.42f + idx * 0.10f));
            string sealBar = TmpMotionBuilder.BuildSubPixelBar(sealP, 8, sealCol, "#FFFFFF", "#475569", alpha: RowA(0));
            string armBar = TmpMotionBuilder.BuildSubPixelBar(armorPct / 100f, 8, "#3B82D6", "#FFFFFF", "#475569", alpha: RowA(2));
            string pwrBar = TmpMotionBuilder.BuildSubPixelBar(powerPct / 100f, 8, "#22E8FF", "#FFFFFF", "#475569", alpha: RowA(0));

            LeftText = $"<size=15><b>{TmpMotionBuilder.Colored($"┃ {hdrL}", "#22E8FF")}</b>\n" +
                $"{TmpMotionBuilder.Colored("┃ 气密性   ", "#D8E4F0", RowA(0))}<b>{TmpMotionBuilder.Colored($"{sealPct,3}%", sealCol, RowA(0))}</b> {sealBar}\n" +
                $"{TmpMotionBuilder.Colored($"┃ 舱内正压 {kpa:0.0} kPa ", "#D8E4F0", RowA(1))}{TmpMotionBuilder.Colored(sealOk ? "[OK]" : "TEST", sealCol, RowA(1))}\n" +
                $"{TmpMotionBuilder.Colored($"┃ 装甲完整 {armorPct}% ", "#D8E4F0", RowA(2))}{armBar}\n" +
                $"{TmpMotionBuilder.Colored("┃ 眼部滤镜 ", "#D8E4F0", RowA(3))}{TmpMotionBuilder.Colored("SCRAMBLE ACTIVE", "#34D399", RowA(3))}\n" +
                $"{TmpMotionBuilder.Colored($"┃ 供氧 {o2:0.1}% · 心率 {bpm} BPM", "#8A99AD", RowA(4))}</size>";

            string gateTag = exitClear ? TmpMotionBuilder.Colored("[气密门已开]", "#34D399", RowA(4))
                : venting ? TmpMotionBuilder.Colored($"[泄压 {bayKpa:0.0}kPa]", "#F59E0B", RowA(4))
                : TmpMotionBuilder.Colored("[气密门锁定]", "#8A99AD", RowA(4));

            RightText = $"<size=15><b>{TmpMotionBuilder.Colored($"{hdrR} ┃", "#22E8FF")}</b>\n" +
                $"{pwrBar} <b>{TmpMotionBuilder.Colored($"{powerPct}%", "#22E8FF", RowA(0))}</b> {TmpMotionBuilder.Colored("核心出力 ┃", "#D8E4F0", RowA(0))}\n" +
                $"{TmpMotionBuilder.Colored("ONLINE", "#34D399", RowA(1))} {TmpMotionBuilder.Colored("皮下奇术铭文 ┃", "#D8E4F0", RowA(1))}\n" +
                $"{TmpMotionBuilder.Colored("STANDBY", "#22E8FF", RowA(2))} {TmpMotionBuilder.Colored("P.E.C. 转换器 ┃", "#D8E4F0", RowA(2))}\n" +
                $"{TmpMotionBuilder.Colored("1.00 Hm", "#34D399", RowA(3))} {TmpMotionBuilder.Colored("休谟稳定指数 ┃", "#D8E4F0", RowA(3))}\n" +
                $"{gateTag} {TmpMotionBuilder.Colored("出舱状态 ┃", "#8A99AD", RowA(4))}</size>";

            if (exitClear)
            {
                float cs = 0.28f * (1f - Easing.EaseOutExpo(Seg(t, 27.10f, 27.8f))) + 0.06f;
                BottomText = $"<size=21><cspace={cs:F2}em><b>{TmpMotionBuilder.Colored("ALL SYSTEMS GREEN  |  进入投放导轨", "#34D399")}</b></cspace></size>";
            }
            else if (venting)
            {
                BottomText = $"<size=19><b>{TmpMotionBuilder.Colored("气密测试通过 · 舱室均压泄压开门中", "#22E8FF")}</b></size>";
            }
            else if (sealOk)
            {
                BottomText = $"<size=20><b>{TmpMotionBuilder.Colored("[OK] HERMETIC SEAL 100% · 气密锁定", "#34D399")}</b></size>";
            }
            else
            {
                BottomText = $"<size=19><b>{TmpMotionBuilder.Colored($"头盔气密加压核验 · {sealPct}%", "#22E8FF")}</b></size>";
            }
        }

        // ==================== 阶段 2：转运进入 POD-01 轨道投放舱 ====================
        private void BuildPodTransfer(float t)
        {
            float p = Smooth(Seg(t, 0f, 2.65f));
            string railBar = TmpMotionBuilder.BuildSubPixelBar(p, 10, "#22E8FF", "#FFFFFF", "#475569");
            TopText = $"<size=19><b>{TmpMotionBuilder.Colored($"┃ ● POD-01 轨道投放舱对接  |  磁锁导轨 {p * 100f:0}% ┃", "#22E8FF")}</b></size>";
            LeftText = $"<size=15>{TmpMotionBuilder.Colored($"┃ HOST: {_codename} // #{_iteration}", "#22E8FF")}\n" +
                $"{TmpMotionBuilder.Colored("┃ 气密性   100% [LOCKED]", "#34D399")}\n" +
                $"{TmpMotionBuilder.Colored("┃ 缓冲支柱 GIMBALS ARMED", "#D8E4F0")}</size>";
            RightText = $"<size=15>{TmpMotionBuilder.Colored("ORBITAL-07 // POD-01 ┃", "#22E8FF")}\n" +
                $"{TmpMotionBuilder.Colored("目标: 格陵兰 · SITE-02 ┃", "#D8E4F0")}\n" +
                $"{TmpMotionBuilder.Colored("CONTINGENCY: EXPENDABLE ┃", "#F59E0B")}</size>";
            BottomText = $"<size=18>{TmpMotionBuilder.Colored("转运导轨推进中", "#D8E4F0")}  {railBar}</size>";
        }

        // ==================== 阶段 3：ORBITAL-07 巨型地球空间站 & 以太基座发射 ====================
        private void BuildOrbitalStation(float t)
        {
            float charge = _externalMetric >= 0f ? Easing.Clamp01(_externalMetric) : Smooth(Seg(t, 3.0f, 6.4f));
            bool armed = t >= 5.6f;
            float pulse = 0.55f + 0.45f * Easing.Pulse(t, armed ? 0.35f : 1.0f);
            string acc = armed ? "#FB7185" : "#22E8FF";

            TopText = $"<size=19><cspace=0.08em><b>{TmpMotionBuilder.Colored("ORBITAL-07 天穹轨道空间站 // PROJECT SAMSARA", "#22E8FF")}</b></cspace></size>";
            LeftText = $"<size=15>{TmpMotionBuilder.Colored("┃ 轨道高度  412.4 km LEO", "#D8E4F0")}\n" +
                $"{TmpMotionBuilder.Colored("┃ 轨道倾角  72.4 DEG · 格陵兰", "#8A99AD")}\n" +
                $"{TmpMotionBuilder.Colored($"┃ 重力环    5.0 DEG/S [NOMINAL]", "#34D399")}</size>";

            string chBar = TmpMotionBuilder.BuildSubPixelBar(charge, 8, acc, "#FFFFFF", "#475569");
            RightText = $"<size=15>{TmpMotionBuilder.Colored("目标 — 格陵兰岛 SITE-02 ┃", "#22E8FF")}\n" +
                $"{chBar} {TmpMotionBuilder.Colored($"以太基座 {charge * 100f:0}% ┃", acc, pulse)}\n" +
                $"{TmpMotionBuilder.Colored(armed ? "[!] 电磁弹射井已解锁 ┃" : "轨道弹道参数已校准 ┃", acc)}</size>";

            string sub;
            if (t < 2.2f) sub = "TARGET — GREENLAND // 轨道参数已校准";
            else if (t < 4.8f) sub = "MODULAR AETHER BASE // 模块化以太基座启动";
            else sub = "LAUNCH READY // 电磁弹射井倒计时释放";

            BottomText = $"<size=20><b>{TmpMotionBuilder.Colored(sub, acc, pulse)}</b></size>";
        }

        // ==================== 阶段 4：10 秒第一人称平视高速轨道坠落 + 黑障 + P.E.C. 过载 ====================
        private void BuildOrbitalDrop(float t)
        {
            float u = Easing.Clamp01(t / 10.0f);
            float descent = 0.18f * u + 0.82f * (float)Math.Pow(u, 1.63f);
            float altKm = Math.Max(0f, 120f * (1f - descent));
            float mach = 1.2f + 13.0f * (float)Math.Pow(u, 0.85f);
            float gForce = 1.4f + 10.6f * (float)Math.Pow(u, 1.2f);
            int tempK = (int)Math.Round(340f + 2180f * Easing.EaseOutExpo(u));
            float pec = _externalMetric >= 0f ? Easing.Clamp01(_externalMetric) : Easing.Clamp01(u * 1.04f);
            bool blackout = t >= 3.6f && t <= 7.4f;
            bool impactSoon = t >= 8.0f;

            string mainCol = impactSoon ? "#FB7185" : blackout ? "#F59E0B" : "#22E8FF";
            float flash = 0.6f + 0.4f * Easing.Pulse(t, impactSoon ? 0.22f : 0.65f);

            string topMsg = impactSoon
                ? $"[!] IMPACT IMMINENT · T-{(10.0f - t):0.0}s · P.E.C. 过载释放"
                : blackout
                ? TmpMotionBuilder.ScrambleText("[!] PLASMA SHEATH BLACKOUT // 黑障区", 0.72f, _seed, "#F59E0B")
                : $"ATMOSPHERIC RE-ENTRY // 大气再入 · MACH {mach:0.0}";

            TopText = $"<size=19><b>{TmpMotionBuilder.Colored($"┃ {topMsg} ┃", mainCol, flash)}</b></size>";

            string pecBar = TmpMotionBuilder.BuildSubPixelBar(pec, 8, impactSoon ? "#FB7185" : "#22E8FF", "#FFFFFF", "#475569");
            string gBar = TmpMotionBuilder.BuildSubPixelBar(gForce / 12f, 8, gForce > 8f ? "#F59E0B" : "#3B82D6", "#FFFFFF", "#475569");

            string altStr = altKm >= 10f ? $"{altKm:0.0} km" : $"{altKm * 1000f:0} m";
            LeftText = $"<size=15><b>{TmpMotionBuilder.Colored("┃ RE-ENTRY · 弹道遥测", mainCol)}</b>\n" +
                $"{TmpMotionBuilder.Colored("┃ 高度 ALT  ", "#8A99AD")}<b>{TmpMotionBuilder.Colored(altStr, "#FFFFFF")}</b>\n" +
                $"{TmpMotionBuilder.Colored("┃ 速度 VEL  ", "#8A99AD")}{TmpMotionBuilder.Colored($"MACH {mach:0.0}", "#22E8FF")}\n" +
                $"{TmpMotionBuilder.Colored("┃ 过载 LOAD ", "#8A99AD")}{TmpMotionBuilder.Colored($"{gForce:0.1} G", gForce > 8f ? "#F59E0B" : "#D8E4F0")} {gBar}\n" +
                $"{TmpMotionBuilder.Colored($"┃ 烧蚀热障  {tempK} K · 气密 100%", "#D8E4F0")}</size>";

            string commStr = blackout
                ? TmpMotionBuilder.Colored("COMM-LINK SEVERED", "#F59E0B", flash)
                : TmpMotionBuilder.Colored("SITE-02 LOCKED", "#34D399");

            RightText = $"<size=15><b>{TmpMotionBuilder.Colored("P.E.C. · 势能过载 ┃", mainCol)}</b>\n" +
                $"{pecBar} <b>{TmpMotionBuilder.Colored($"{pec * 100f:0}%", mainCol)}</b> {TmpMotionBuilder.Colored("P.E.C. 充能 ┃", "#D8E4F0")}\n" +
                $"{TmpMotionBuilder.Colored("ACTIVE", "#22E8FF")} {TmpMotionBuilder.Colored("惯性阻尼器 ┃", "#D8E4F0")}\n" +
                $"{TmpMotionBuilder.Colored("ACTIVE", "#34D399")} {TmpMotionBuilder.Colored("RCS 姿态反推 ┃", "#D8E4F0")}\n" +
                $"{commStr} {TmpMotionBuilder.Colored("通信链路 ┃", "#8A99AD")}</size>";

            string botLine = impactSoon
                ? $"<size=22><b>{TmpMotionBuilder.Colored($"P.E.C. OVERLOAD {pec * 100f:0}%  |  准备撞击接地", "#FB7185", flash)}</b></size>"
                : blackout
                ? TmpMotionBuilder.HorizontalShake($"<size=18><b>{TmpMotionBuilder.Colored("等离子体鞘障高温摩擦 · 保持平视姿态", "#F59E0B")}</b></size>", Easing.DampedShake((t % 0.6f) / 0.6f, 2.5f) * 10f)
                : $"<size=18>{TmpMotionBuilder.Colored("DE-ORBIT BALLISTIC DROP // 势能转换器充能中", "#22E8FF")}</size>";

            BottomText = botLine;
        }

        // ==================== 阶段 5：触地 P.E.C. 势能释放白光 & 落地部署 ====================
        private void BuildImpact(float t)
        {
            float p = Easing.EaseOutExpo(Seg(t, 0f, 0.45f));
            float fade = t > 0.75f ? Easing.Clamp01(1f - (t - 0.75f) / 0.45f) : 1f;
            float cs = 0.42f * (1f - p) + 0.08f;

            TopText = $"<size=18>{TmpMotionBuilder.Colored("┃ ● P.E.C. DISCHARGE COMPLETE  |  MTF TAU-5 DEPLOYED ┃", "#34D399", fade)}</size>";
            LeftText = string.Empty;
            RightText = string.Empty;
            BottomText = $"<size=24><cspace={cs:F2}em><b>{TmpMotionBuilder.Colored("SAMSARA // 轮回已着陆", "#FFFFFF", fade)}</b></cspace></size>";
        }

        private static float Seg(float t, float start, float end)
            => end <= start ? (t >= end ? 1f : 0f) : Easing.Clamp01((t - start) / (end - start));

        private static float Smooth(float x)
        {
            x = Easing.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }

    /// <summary>将 SamsaraCinematicController 的 4 个方位绑定为标准 IMotionWidget 槽位。</summary>
    public sealed class SamsaraSlotWidget : IMotionWidget
    {
        private readonly SamsaraCinematicController _ctrl;
        private readonly Func<SamsaraCinematicController, string> _getter;
        private readonly bool _drivesTick;

        public string SlotId { get; }
        public float YCoordinate { get; }
        public float BaseVOffsetEm { get; }
        public string Alignment { get; }
        public bool IsAnimating => _ctrl.IsActive;

        public SamsaraSlotWidget(
            SamsaraCinematicController ctrl,
            string slotId,
            float yCoordinate,
            float baseVOffsetEm,
            string alignment,
            Func<SamsaraCinematicController, string> getter,
            bool drivesTick = false)
        {
            _ctrl = ctrl;
            SlotId = slotId;
            YCoordinate = yCoordinate;
            BaseVOffsetEm = baseVOffsetEm;
            Alignment = alignment;
            _getter = getter;
            _drivesTick = drivesTick;
        }

        public void Tick(float dt, int frameIndex)
        {
            if (_drivesTick)
                _ctrl.Tick(dt, frameIndex);
        }

        public string Render() => _ctrl.IsActive ? _getter(_ctrl) : string.Empty;
    }
}
