namespace MotionLabSL.Modules
{
    // Each strip reserves its last frame for a confirmed UsedItem event.
    internal sealed class AnomalyItemStyle
    {
        private static readonly AnomalyItemStyle Scp500 = new(
            "SCP-500", "#80EEBF", "使用中",
            "[    +    ]", "[   -+-   ]", "[  --+--  ]", "[ ---+--- ]", "[----+----]", "[ +  +  + ]");

        private static readonly AnomalyItemStyle Scp207 = new(
            "SCP-207", "#FFBA71", "饮用中",
            ">> . . . .", "= >> . . .", "= = >> . .", "= = = >> .", "= = = = >>", "======= >>");

        private static readonly AnomalyItemStyle AntiScp207 = new(
            "反向 SCP-207", "#76DDF7", "饮用中",
            ". . . . <<", ". . . << =", ". . << = =", ". << = = =", "<< = = = =", "<< =======");

        private static readonly AnomalyItemStyle Scp268 = new(
            "SCP-268", "#BEAAFF", "使用中",
            "[|||||||||]", "[.|||||||.]", "[..|||||..]", "[...|||...]", "[....|....]", "[.   .   .]");

        private static readonly AnomalyItemStyle Scp1853 = new(
            "SCP-1853", "#D7E87C", "使用中",
            "/|________", "_/|_______", "__/|______", "___/|_____", "____/|____",
            "_____/|___", "______/|__", "_______/|_", "________/|", "__/|__/|__");

        private static readonly AnomalyItemStyle Scp1344 = new(
            "SCP-1344", "#FF96C2", "使用中",
            "(    .    )", " (   .   ) ", "  (  .  )  ", "   ( . )   ", "    (.)    ", "   [(+)]   ");

        private static readonly AnomalyItemStyle Scp1576 = new(
            "SCP-1576", "#86E2E7", "使用中",
            "    (|)    ", "   ( | )   ", "  (  |  )  ", " (  (|)  ) ", "(  ( | )  )", "((  (|)  ))");

        public static AnomalyItemStyle? For(ItemType type) => type switch
        {
            ItemType.SCP500 => Scp500,
            ItemType.SCP207 => Scp207,
            ItemType.AntiSCP207 => AntiScp207,
            ItemType.SCP268 => Scp268,
            ItemType.SCP1853 => Scp1853,
            ItemType.SCP1344 => Scp1344,
            ItemType.SCP1576 => Scp1576,
            _ => null
        };

        public string Label { get; }
        public string Color { get; }
        public string Action { get; }
        private readonly string[] _frames;

        private AnomalyItemStyle(string label, string color, string action, params string[] frames)
        {
            Label = label;
            Color = color;
            Action = action;
            _frames = frames;
        }

        public string Visual(float progress, bool finished, bool reducedMotion)
        {
            int last = _frames.Length - 1;
            if (finished) return _frames[last];
            if (reducedMotion) return _frames[last / 2];
            return _frames[(int)(progress * last)];
        }
    }
}
