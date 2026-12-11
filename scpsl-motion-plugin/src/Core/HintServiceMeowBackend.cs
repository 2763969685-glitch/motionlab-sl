#if HAS_HSM
using System.Collections.Generic;
using HintServiceMeow.Core.Enum;
using HintServiceMeow.Core.Models.Hints;
using HintServiceMeow.Core.Utilities;
using LabApi.Features.Wrappers;

namespace MotionLabSL.Core
{
    /// <summary>
    /// HintServiceMeow 5.x 原生适配后端：
    /// 每个微动效槽位作为独立 Hint 挂载在 PlayerDisplay 上，与服内其他 HSM 插件（如 RoundHud 等）100% 零冲突共存。
    /// </summary>
    public sealed class HintServiceMeowBackend : IHintBackend
    {
        private readonly Dictionary<string, Dictionary<string, Hint>> _playerHints = new();

        public string BackendName => "HintServiceMeow";

        public void PushFrame(Player player, IReadOnlyList<HintLayer> layers, float holdSeconds)
        {
            if (player is null || player.IsNpc || string.IsNullOrEmpty(player.UserId))
                return;

            PlayerDisplay display = PlayerDisplay.Get(player.ReferenceHub);
            if (display is null)
                return;

            if (!_playerHints.TryGetValue(player.UserId, out var slotMap))
            {
                slotMap = new Dictionary<string, Hint>(8);
                _playerHints[player.UserId] = slotMap;
            }

            var activeIds = new HashSet<string>();

            for (int i = 0; i < layers.Count; i++)
            {
                HintLayer layer = layers[i];
                if (string.IsNullOrEmpty(layer.Content))
                    continue;

                activeIds.Add(layer.SlotId);

                if (!slotMap.TryGetValue(layer.SlotId, out Hint? hint))
                {
                    hint = new Hint
                    {
                        Id = $"motionlab_{layer.SlotId}",
                        YCoordinate = layer.YCoordinate,
                        XCoordinate = 0f,
                        YCoordinateAlign = HintVerticalAlign.Top,
                        Alignment = ParseAlignment(layer.Alignment),
                        SyncSpeed = HintSyncSpeed.Fastest,
                        FontSize = 20,
                        Text = layer.Content,
                        Hide = false
                    };
                    slotMap[layer.SlotId] = hint;
                    display.AddHint(hint);
                }
                else
                {
                    hint.YCoordinate = layer.YCoordinate;
                    hint.Alignment = ParseAlignment(layer.Alignment);
                    hint.Text = layer.Content;
                    hint.Hide = false;
                }
            }

            // 隐藏本帧不再显示的槽位，保留对象避免频繁 Add/Remove 分配
            foreach (var kv in slotMap)
            {
                if (!activeIds.Contains(kv.Key) && !kv.Value.Hide)
                {
                    kv.Value.Hide = true;
                    kv.Value.Text = string.Empty;
                }
            }
        }

        public void Clear(Player player)
        {
            if (player is null || string.IsNullOrEmpty(player.UserId))
                return;

            if (!_playerHints.TryGetValue(player.UserId, out var slotMap))
                return;

            PlayerDisplay? display = player.ReferenceHub != null ? PlayerDisplay.Get(player.ReferenceHub) : null;
            foreach (var hint in slotMap.Values)
            {
                hint.Hide = true;
                hint.Text = string.Empty;
                display?.RemoveHint(hint);
            }

            slotMap.Clear();
            _playerHints.Remove(player.UserId);
        }

        private static HintAlignment ParseAlignment(string alignment)
        {
            return alignment switch
            {
                "left" => HintAlignment.Left,
                "right" => HintAlignment.Right,
                _ => HintAlignment.Center
            };
        }
    }
}
#endif
