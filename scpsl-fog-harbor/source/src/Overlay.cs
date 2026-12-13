using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Features.Wrappers;
using Log = LabApi.Features.Console.Logger;

namespace TandemEntry;

internal sealed class Overlay(Player player, bool meow, bool clearNative = false)
{
    private const float HoldSeconds = .55f;
    private bool looking = meow;
    private string? lastNative;
    private float sentAt;
    private HintSlots? slots;
    internal void Present(Canvas canvas)
    {
        if (looking || slots != null)
        {
            try
            {
                if (looking) { looking = false; slots = HintSlots.TryOpen(player); }
                if (slots != null) { slots.Show(canvas.Rows); return; }
            }
            catch (Exception ex)
            {
                slots?.RemoveAll();
                slots = null;
                Log.Warn("[TandemEntry] 提示插件接口不可用，改用游戏原生提示。" + ex.Message);
            }
        }
        // 停镜与点名期间不重复发相同内容，在提示过期前续发一次。
        string hint = canvas.Native();
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (hint == lastNative && (hint.Length == 0 || now - sentAt < HoldSeconds * .6f)) return;
        player.SendHint(hint, hint.Length == 0 ? .05f : HoldSeconds);
        sentAt = now;
        lastNative = hint;
    }

    internal void Dispose(bool clear)
    {
        slots?.RemoveAll();
        if (clear && clearNative && !string.IsNullOrEmpty(lastNative)) player.SendHint("", .05f);
        lastNative = null;
    }
}

// 可选 HintServiceMeow 5.x。只从已加载的程序集解析公开接口。
// 首帧建立槽位，以后只推送变化项；结束时不清空其他插件的 Hint。
internal sealed class HintSlots
{
    private sealed class Slot(object hint)
    {
        internal readonly object Hint = hint;
        internal Row Previous;
        internal bool Visible;
    }
    private readonly List<Slot> slots = new(20);
    private readonly object display;
    private readonly Type type;
    private readonly MethodInfo add, remove;
    private readonly PropertyInfo x, y, size, content, hidden, alignment;
    private readonly object left, right, center;
    private readonly string prefix = "fogin_" + Guid.NewGuid().ToString("N") + "_";

    internal static HintSlots? TryOpen(Player player)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (asm.GetName().Name?.StartsWith("HintServiceMeow", StringComparison.OrdinalIgnoreCase) != true) continue;
            var t = asm.GetType("HintServiceMeow.Core.Utilities.PlayerDisplay");
            if (t == null) continue;
            var get = t.GetMethod("Get", new[] { typeof(ReferenceHub) });
            object? display = get?.Invoke(null, new object[] { player.ReferenceHub });
            if (display != null) return new HintSlots(asm, t, display);
        }
        return null;
    }

    private HintSlots(Assembly asm, Type manager, object display)
    {
        this.display = display;
        type = asm.GetType("HintServiceMeow.Core.Models.Hints.Hint", true)!;
        var parent = asm.GetType("HintServiceMeow.Core.Models.Hints.AbstractHint", true)!;
        add = manager.GetMethod("AddHint", new[] { parent }) ?? throw new MissingMethodException("AddHint");
        remove = manager.GetMethod("RemoveHint", new[] { parent }) ?? throw new MissingMethodException("RemoveHint");
        alignment = Prop("Alignment");
        left = Enum.Parse(alignment.PropertyType, "Left");
        right = Enum.Parse(alignment.PropertyType, "Right");
        center = Enum.Parse(alignment.PropertyType, "Center");
        x = Prop("XCoordinate"); y = Prop("YCoordinate");
        size = Prop("FontSize"); content = Prop("Text"); hidden = Prop("Hide");
    }

    private PropertyInfo Prop(string name) => type.GetProperty(name) ?? throw new MissingMemberException(name);
    private static void Number(PropertyInfo property, object obj, int n) =>
        property.SetValue(obj, Convert.ChangeType(n, property.PropertyType));

    private Slot Create()
    {
        var hint = Activator.CreateInstance(type)!;
        void Set(string name, string value)
        {
            var property = Prop(name);
            property.SetValue(hint, Enum.Parse(property.PropertyType, value));
        }
        Prop("Id").SetValue(hint, prefix + slots.Count);
        Set("YCoordinateAlign", "Top");
        Set("SyncSpeed", "Fastest");
        hidden.SetValue(hint, true);
        var slot = new Slot(hint);
        slots.Add(slot);
        add.Invoke(display, new[] { hint });
        return slot;
    }

    internal void Show(List<Row> rows)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            var next = rows[i];
            var slot = i < slots.Count ? slots[i] : Create();
            object hint = slot.Hint;
            bool realign = !slot.Visible || slot.Previous.Align != next.Align;
            if (realign)
                alignment.SetValue(hint, next.Align == "left" ? left : next.Align == "right" ? right : center);
            if (realign || slot.Previous.X != next.X)
                Number(x, hint, next.Align == "center" ? next.X - 960 : 0);
            if (!slot.Visible || slot.Previous.Y != next.Y || slot.Previous.H != next.H)
                Number(y, hint, next.Y - next.H / 2);
            if (!slot.Visible || slot.Previous.H != next.H) Number(size, hint, next.H);
            if (!slot.Visible || slot.Previous.Tmp != next.Tmp) content.SetValue(hint, next.Tmp);
            if (!slot.Visible) hidden.SetValue(hint, false);
            slot.Previous = next;
            slot.Visible = true;
        }
        for (int i = rows.Count; i < slots.Count; i++)
        {
            if (!slots[i].Visible) continue;
            hidden.SetValue(slots[i].Hint, true);
            slots[i].Visible = false;
        }
    }

    internal void RemoveAll()
    {
        foreach (var slot in slots)
        {
            try { hidden.SetValue(slot.Hint, true); }
            catch (Exception ex) { Log.Warn("[TandemEntry] 隐藏提示失败。" + ex.Message); }
            try { remove.Invoke(display, new[] { slot.Hint }); }
            catch (Exception ex) { Log.Warn("[TandemEntry] 移除提示失败。" + ex.Message); }
        }
        slots.Clear();
    }
}
