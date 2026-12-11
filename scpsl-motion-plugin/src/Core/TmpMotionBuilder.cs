using System;
using System.Text;

namespace MotionLabSL.Core
{
    /// <summary>
    /// TextMeshPro (TMP) 富文本微动效构建器（已针对 SCP:SL 原版中文 TMP 字体与 HintServiceMeow 深度适配）：
    /// - 严禁使用高不透明深色 &lt;mark&gt;（Unity TMP 中 mark 会盖住文字本体）
    /// - 使用标准 8 位 RGBA &lt;color=#RRGGBBAA&gt; 实现无闪烁透明度渐变（避免无效的 &lt;/alpha&gt; 标签）
    /// - 仅使用 SCP:SL 全字体兼容字符，杜绝 □ 缺字方块
    /// </summary>
    public static class TmpMotionBuilder
    {
        private const string ScrambleGlyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789#%*+";

        /// <summary>
        /// 将 #RRGGBB 与 0..1 透明度合成为标准 Unity TMP 8 位 RGBA 色值 #RRGGBBAA。
        /// </summary>
        public static string WithAlpha(string rgbHex, float alpha)
        {
            string clean = rgbHex.StartsWith("#") ? rgbHex.Substring(1) : rgbHex;
            if (clean.Length > 6) clean = clean.Substring(0, 6);
            int a = Math.Max(0, Math.Min(255, (int)Math.Round(Easing.Clamp01(alpha) * 255f)));
            return $"#{clean}{a:X2}";
        }

        /// <summary>
        /// 用带透明度的颜色包裹文本（安全替代 &lt;alpha&gt;...&lt;/alpha&gt;）。
        /// </summary>
        public static string Colored(string content, string rgbHex, float alpha = 1f)
        {
            return $"<color={WithAlpha(rgbHex, alpha)}>{content}</color>";
        }

        /// <summary>
        /// 渲染高对比度平滑进度条（使用 SCP:SL 全字体兼容方块 █ / ▓ / ░，支持延迟残影条）。
        /// </summary>
        public static string BuildSubPixelBar(
            float progress,
            int totalCells,
            string fillHex = "#38BDF8",
            string trailHex = "#F8FAFC",
            string emptyHex = "#475569",
            float? trailProgress = null,
            float alpha = 1f)
        {
            progress = Easing.Clamp01(progress);
            float trail = trailProgress.HasValue ? Easing.Clamp01(trailProgress.Value) : progress;

            string fillColor = WithAlpha(fillHex, alpha);
            string trailColor = WithAlpha(trailHex, alpha * 0.9f);
            string emptyColor = WithAlpha(emptyHex, alpha * 0.55f);

            var sb = new StringBuilder(totalCells * 24 + 48);
            sb.Append("<mspace=0.62em>");

            float fillExact = progress * totalCells;
            float trailExact = Math.Max(fillExact, trail * totalCells);

            for (int i = 0; i < totalCells; i++)
            {
                if (i + 0.65f <= fillExact)
                {
                    sb.Append("<color=").Append(fillColor).Append(">█</color>");
                }
                else if (i + 0.15f <= fillExact)
                {
                    sb.Append("<color=").Append(fillColor).Append(">▓</color>");
                }
                else if (i < trailExact)
                {
                    sb.Append("<color=").Append(trailColor).Append(">▓</color>");
                }
                else
                {
                    sb.Append("<color=").Append(emptyColor).Append(">░</color>");
                }
            }

            sb.Append("</mspace>");
            return sb.ToString();
        }

        /// <summary>
        /// Matrix 文字解码重组（#15 Text Scramble）：按 progress [0..1] 从左至右锁定真字。
        /// </summary>
        public static string ScrambleText(string target, float progress, int frameSeed, string scrambleHex = "#38BDF8", float alpha = 1f)
        {
            progress = Easing.Clamp01(progress);
            if (progress >= 1f) return target;

            int revealed = (int)(progress * target.Length);
            string scColor = WithAlpha(scrambleHex, alpha);
            var sb = new StringBuilder(target.Length + 64);

            for (int i = 0; i < target.Length; i++)
            {
                char ch = target[i];
                if (char.IsWhiteSpace(ch) || i < revealed)
                {
                    sb.Append(ch);
                }
                else
                {
                    int hash = Math.Abs((i * 31 + frameSeed * 17) % ScrambleGlyphs.Length);
                    sb.Append("<color=").Append(scColor).Append('>').Append(ScrambleGlyphs[hash]).Append("</color>");
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// 打字机逐字显示 + 闪烁光标（#14 Streaming Typewriter）。
        /// </summary>
        public static string Typewriter(string text, float progress, bool showCursor, string cursorHex = "#818CF8", float alpha = 1f)
        {
            int len = (int)(Easing.Clamp01(progress) * text.Length);
            string slice = len >= text.Length ? text : text.Substring(0, len);
            return showCursor ? slice + Colored("_", cursorHex, alpha) : slice;
        }

        /// <summary>
        /// 包裹水平阻尼偏移（用于 #26 Invalid Shake 权限拒绝与受击抖动）。
        /// 使用 TMP 空间位移，兼容居中与左对齐。
        /// </summary>
        public static string HorizontalShake(string content, float offsetPx)
        {
            if (float.IsNaN(offsetPx) || float.IsInfinity(offsetPx) || Math.Abs(offsetPx) < 0.8f) return content;
            float clamped = Math.Max(-40f, Math.Min(40f, offsetPx));
            if (clamped > 0f)
                return $"<space={clamped:F0}px>{content}";
            return $"{content}<space={Math.Abs(clamped):F0}px>";
        }
    }
}
