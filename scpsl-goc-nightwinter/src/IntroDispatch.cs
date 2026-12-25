internal sealed partial class Briefing {
    // One atomic bilingual update per cue. Never expose half of a deleted sentence.
    static readonly string[] TrackZh={"全息航迹接入","目标锁定  ·  A 桥","空降航线已确认","幽灵一号  ·  投放许可"};
    static readonly string[] TrackEn={"FLIGHT TRACK LINKED","TARGET LOCK   /   BRIDGE A","DROP ROUTE CONFIRMED","GHOST ONE   /   CLEARED FOR DROP"};
    static int DispatchKey(float t)=>t<SealStart?(t<1.26f?-4:t<3.82f?-3:-2):
        t<FlyStart?-1:t<17.72f?0:t<21.68f?1:t<24.73f?2:3;
}
