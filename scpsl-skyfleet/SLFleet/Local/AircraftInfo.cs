namespace SkyDuel;

internal static class AircraftInfo {
    internal static string Effect(int id,bool night)=>(id%4) switch {
        0=>"4 秒内脉冲充能加快 75%",
        1=>night?"全队共享目标方位 4 秒":"立即重置机动冷却",
        2=>"全队临时护盾 +1，持续 4 秒",
        _=>"护盾最低的队员恢复 1 格"
    };
    internal static string Detail(int id,bool night)=>(id%4) switch {
        0=>"准星跟住黄框，变绿后点左键",
        1=>night?"全队共用冷却，只显示方向":"雨夜改为侦察，共享方位 4 秒",
        2=>"遭到侦察时临时护盾加倍",
        _=>"全队满盾时不消耗技能"
    };
    internal static string Use(int id,bool night)=>(id%4) switch {
        0=>"持续跟随，缩短得分时间",
        1=>night?"雨幕中找回远处目标":"翻滚后接急转，重新跟随",
        2=>"多名队友同时被追踪",
        _=>"队友只剩最后一格护盾"
    };
}
