using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LabApi.Features.Wrappers;

namespace MotionLabSL.Core
{
    /// <summary>
    /// Hint 渲染后端抽象：优先自动对接 HintServiceMeow，无 HSM 时无缝降级到原生 LabAPI 合成器。
    /// </summary>
    public interface IHintBackend
    {
        string BackendName { get; }
        void PushFrame(Player player, IReadOnlyList<HintLayer> layers, float holdSeconds);
        void Clear(Player player);
    }

    public readonly struct HintLayer
    {
        public string SlotId { get; }
        public float YCoordinate { get; }
        public float VerticalOffsetEm { get; }
        public string Alignment { get; }
        public string Content { get; }

        public HintLayer(string slotId, float yCoordinate, float verticalOffsetEm, string alignment, string content)
        {
            SlotId = slotId;
            YCoordinate = yCoordinate;
            VerticalOffsetEm = verticalOffsetEm;
            Alignment = alignment;
            Content = content;
        }
    }

    /// <summary>
    /// 零第三方依赖的 LabAPI 原生多图层 TMP 合成器（当服务器未安装 HintServiceMeow 时自动启用）。
    /// </summary>
    public sealed class NativeLabApiHintBackend : IHintBackend
    {
        private readonly StringBuilder _buffer = new(1536);

        public string BackendName => "NativeLabApi";

        public void PushFrame(Player player, IReadOnlyList<HintLayer> layers, float holdSeconds)
        {
            if (player is null || player.IsNpc)
                return;

            _buffer.Clear();
            _buffer.Append("<line-height=0>");

            bool hasContent = false;
            for (int i = 0; i < layers.Count; i++)
            {
                HintLayer layer = layers[i];
                if (string.IsNullOrEmpty(layer.Content))
                    continue;

                hasContent = true;
                _buffer.Append("<align=").Append(layer.Alignment).Append('>');
                _buffer.Append("<voffset=").Append(layer.VerticalOffsetEm.ToString("F2", CultureInfo.InvariantCulture)).Append("em>");
                _buffer.Append(layer.Content);
                _buffer.Append("</voffset></align>\n");
            }

            _buffer.Append("</line-height>");

            if (!hasContent)
            {
                Clear(player);
                return;
            }

            player.SendHint(_buffer.ToString(), holdSeconds);
        }

        public void Clear(Player player)
        {
            if (player is null || player.IsNpc)
                return;

            player.SendHint(string.Empty, 0.1f);
        }
    }
}
