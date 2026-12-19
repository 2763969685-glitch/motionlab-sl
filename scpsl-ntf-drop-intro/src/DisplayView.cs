using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using LabApi.Features.Extensions.DisplayKit;
using LabApi.Features.Wrappers;
using UnityEngine;
using UnityEngine.UIElements;

namespace NtfDropIntro;

/// <summary>
/// Per-player LabAPI 2.0 DisplayKit fullscreen canvas driver.
/// Resolves reflection metadata once and binds direct property setter delegates for zero-GC 20 Hz updates.
/// </summary>
internal sealed class DisplayView : IDisposable
{
    private readonly HudTimeline _timeline;
    private readonly BoundNode[] _nodes;
    private Action? _destroy, _show;

    internal DisplayView(Player player, HudTimeline timeline, bool deferSpawn = false)
    {
        _timeline = timeline;
        _nodes = new BoundNode[timeline.Nodes.Count];
        var api = typeof(DisplayCanvasExtensions);
        var create = Method(api, "CreateFullscreen");
        var canvasType = create.ReturnType;
        var destroy = Method(canvasType, "Destroy");
        var spawn = Method(api, "Spawn", canvasType, typeof(Player));
        var canvas = create.Invoke(null, null);
        try
        {
            _destroy = (Action)destroy.CreateDelegate(typeof(Action), canvas);
            var elements = new object[_nodes.Length];
            for (int i = 0; i < _nodes.Length; i++)
            {
                var node = timeline.Nodes[i];
                var parent = node.Parent < 0 ? canvas : elements[node.Parent];
                var element = node.Font > 0f
                    ? Method(parent.GetType(), "AddText", typeof(string)).Invoke(parent, new object[] { node.Content })
                    : Method(parent.GetType(), "AddElement").Invoke(parent, null);
                elements[i] = element;
                _nodes[i] = new BoundNode(element, node);
            }
            _show = () => spawn.Invoke(null, new object[] { canvas, player });
            if (!deferSpawn) Show();
        }
        catch
        {
            if (_destroy == null) destroy.Invoke(canvas, null);
            else Dispose();
            throw;
        }
    }

    internal void Show()
    {
        if (_destroy == null) throw new ObjectDisposedException(nameof(DisplayView));
        var show = _show;
        _show = null;
        show?.Invoke();
    }

    internal void Refresh()
    {
        if (_destroy == null) return;
        for (int i = 0; i < _nodes.Length; i++)
            _nodes[i].Apply(_timeline.Nodes[i]);
    }

    public void Dispose()
    {
        var destroy = _destroy;
        _destroy = null;
        _show = null;
        destroy?.Invoke();
    }

    private static readonly Dictionary<(Type, string, Type?, Type?), MethodInfo> Methods = new();
    private static readonly Dictionary<(Type, string), PropertyInfo> Properties = new();

    private static MethodInfo Method(Type t, string name, params Type[] args)
    {
        if (args.Length > 2) throw new ArgumentOutOfRangeException(nameof(args));
        var key = (t, name, args.Length > 0 ? args[0] : null, args.Length > 1 ? args[1] : null);
        if (Methods.TryGetValue(key, out var method)) return method;
        return Methods[key] = t.GetMethod(name, args)
            ?? throw new MissingMethodException(t.FullName, name);
    }

    private static object Data(object element, string name)
    {
        var key = (element.GetType(), name);
        if (!Properties.TryGetValue(key, out var property))
            Properties[key] = property = key.Item1.GetProperty(name)
                ?? throw new MissingMemberException(key.Item1.FullName, name);
        return property.GetValue(element)
            ?? throw new InvalidOperationException("Empty DisplayKit property " + name);
    }

    private static Action<T> Setter<T>(object data, string name) =>
        (Action<T>)Method(data.GetType(), "set_" + name, typeof(T)).CreateDelegate(typeof(Action<T>), data);

    private sealed class BoundNode
    {
        private readonly Action<StyleLength> _left, _top, _width, _height;
        private readonly Action<StyleFloat> _opacity;
        private readonly Action<StyleRotate> _rotate;
        private readonly Action<string>? _content;
        private readonly Action<StyleLength>? _fontSize;
        private float _fontPixels;
        private readonly bool _root;
        private float _x = float.NaN, _y = float.NaN, _w = float.NaN, _h = float.NaN;
        private float _alpha = 1f, _angle;
        private string _text;

        internal BoundNode(object element, HudNode n)
        {
            _root = n.Parent < 0;
            _text = n.Content;
            var pos = Data(element, "Position");
            var size = Data(element, "Size");
            var display = Data(element, "Display");
            Setter<StyleEnum<Position>>(pos, "Position")(Position.Absolute);
            _left = Setter<StyleLength>(pos, "Left");
            _top = Setter<StyleLength>(pos, "Top");
            _width = Setter<StyleLength>(size, "Width");
            _height = Setter<StyleLength>(size, "Height");
            _opacity = Setter<StyleFloat>(display, "Opacity");
            _rotate = Setter<StyleRotate>(Data(element, "Transform"), "Rotate");
            if (n.Color.Length != 0)
            {
                uint rgb = uint.Parse(n.Color.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var color = new Color((rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
                Setter<StyleColor>(Data(element, n.Font > 0f ? "Text" : "Background"), "Color")(color);
            }
            if (n.Font > 0f)
            {
                _content = Setter<string>(element, "Content");
                var text = Data(element, "Text");
                _fontSize = Setter<StyleLength>(text, "FontSize");
                Setter<StyleEnum<WhiteSpace>>(text, "Wrap")(WhiteSpace.NoWrap);
                Setter<StyleEnum<TextAnchor>>(text, "Align")(n.Align switch
                {
                    "right" => TextAnchor.MiddleRight,
                    "center" => TextAnchor.MiddleCenter,
                    _ => TextAnchor.MiddleLeft
                });
                if (n.Bold) Setter<StyleEnum<FontStyle>>(text, "FontStyle")(FontStyle.Bold);
            }
            else if (n.Color.Length == 0)
            {
                Setter<StyleEnum<Overflow>>(display, "Overflow")(Overflow.Visible);
            }
            if (n.Radius > 0f) Setter<StyleLength>(Data(element, "Border"), "Radius")(n.Radius);
            Apply(n);
        }

        private StyleLength LengthOf(float value, float reference) =>
            _root ? new StyleLength(Length.Percent(100f * value / reference)) : new StyleLength(value);

        internal void Apply(HudNode n)
        {
            if (_x != n.X) _left(LengthOf(_x = n.X, 1920f));
            if (_y != n.Y) _top(LengthOf(_y = n.Y, 1080f));
            if (_w != n.W) _width(LengthOf(_w = n.W, 1920f));
            if (_h != n.H) _height(LengthOf(_h = n.H, 1080f));
            if (_alpha != n.Alpha) _opacity(_alpha = n.Alpha);
            if (_angle != n.Angle) _rotate(new Rotate(Angle.Degrees(_angle = n.Angle)));
            if (_fontSize != null && _fontPixels != n.Font) _fontSize(_fontPixels = n.Font);
            if (_content != null && _text != n.Content) _content(_text = n.Content);
        }
    }
}
