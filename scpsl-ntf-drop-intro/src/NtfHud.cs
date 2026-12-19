using System;
using System.Globalization;
using System.Text;

namespace NtfDropIntro;

/// <summary>Both edits share the approach. Compact skips ten beats under the nose wipe.</summary>
internal static class NtfHud
{
    internal const int StageKeys = 442;
    internal const float FullDuration = (StageKeys - 1) / 20f;
    internal const int IntroSamples = 156800, ResumeSamples = 412800;
    internal const float CompactIntro = IntroSamples / 48000f;
    internal const float CompactResume = ResumeSamples / 48000f;
    internal const float CompactOffset = (ResumeSamples - IntroSamples) / 48000f;
    internal const float WhiteFlashPeak = 21.70f;
    internal const float CabinCut = 3.30f;

    // Seek directly from the unbroken blackout into the reverse-angle shot.
    internal static float SourceTime(float elapsed, bool compact) =>
        compact && elapsed >= CompactIntro ? elapsed + CompactOffset : elapsed;

    private const string Cyan = "#75E1EF", White = "#F1F7F9", Quiet = "#B6CCD8";
    private const string Gold = "#FFCF74";
    private const string Ink = "#030507", Panel = "#071521";

    internal static HudTimeline Build(SquadRoster roster, int viewerSlot, bool compact = false, bool showSkipHint = true)
    {
        var hud = new HudTimeline(FullDuration);
        // A single bright exposure accompanies each new focal length.
        var exposure = hud.Rect(-1,0,0,1920,1080,"#F3F8FF",0);
        hud.Track(t => exposure.Alpha = t >= 1f && t < 1.10f ? (t < 1.05f ? .216f : .097f) :
            t >= 2.05f && t < 2.15f ? (t < 2.10f ? .174f : .065f) : 0f);
        // The lens fills the whole client. Keep the titles clear of the aircraft.
        int s = hud.Group(-1,132,878,.01f,3.14f,.065f);
        hud.Rect(s,0,0,226,124,Panel,.73f);
        hud.Rect(s,0,0,4,124,Cyan);
        hud.Text(s,17,9,206,24,"SITE-02  /  空中增援",17,Cyan,true);
        hud.Text(s,15,34,207,44,"九尾狐特遣队",31,White,true);
        hud.Text(s,17,82,201,23,"MTF  EPSILON-11",18,Quiet,true);
        var line = hud.Rect(s,17,110,2,2,Cyan);
        hud.Track(t => line.W = 2 + 183 * HudTimeline.Clamp(t/3.12f));

        if (!compact)
        {
            var shoulder = hud.Rect(-1,0,0,1920,1080,Ink,0);
            hud.Track(t => shoulder.Alpha = .76f * HudTimeline.Window(t,8.21f,8.41f,.08f));
        }
        if (showSkipHint)
        {
            int skip = hud.Group(-1,1870,36,.20f,17.55f,.15f);
            hud.Rect(skip,-211,0,210,34,Panel,.41f);
            hud.Text(skip,-210,0,198,34,"跳过入场   .ntf skip",18,White,false,"right",.9f);
        }
        Showcase(hud,roster,viewerSlot);

        // The cargo door opens onto snow glare. The squad disappears into it,
        // but the server keeps the viewer seated through the aft tracking shot.
        var glare = hud.Rect(-1,0,0,1920,1080,"#F5F9FC",0);
        hud.Track(t => glare.Alpha = HudTimeline.Ease(t,17.84f,.30f) *
            (1-HudTimeline.Ease(t,18.29f,.53f)));

        // Departure through the title. All sizes, including the two strokes of
        // the red station mark, follow one optical expansion about the vanishing point.
        int destination = hud.Group(-1,960,0,18.42f,21.30f,.20f);
        var shade = hud.Text(destination,-1370,4,2740,194,"SITE-02",138,Ink,true,"center",.24f);
        var station = hud.Text(destination,-1370,0,2740,194,"SITE-02",138,White,true,"center");
        var captionShade = hud.Text(destination,-800,171,1600,58,"收 容 设 施",40,Ink,true,"center",.48f);
        var sub = hud.Text(destination,-800,168,1600,58,"收 容 设 施",40,White,true,"center");
        var mark = hud.Rect(destination,134,170,12,40,"#D33C38");
        hud.Track(t => {
            float u = HudTimeline.Clamp((t-18.54f)/2.81f);
            float k = 1f / Math.Max(.24f,1f-.355f*u-.408f*u*u*u);
            float anchor = 343f + 156f * u * u;
            float fontsize = (float)Math.Round(134f*k);
            station.Font = shade.Font = fontsize;
            station.H = shade.H = 1.21f * fontsize;
            station.Y = anchor - 191f*k;
            shade.Y = station.Y + 3f*k;
            sub.Font = captionShade.Font = (float)Math.Round(40f*k);
            sub.H = captionShade.H = 63f*k;
            sub.Y = anchor-33f*k;
            captionShade.Y = sub.Y + 2f*k;
            mark.X = 128f*k;
            mark.Y = anchor-20f*k;
            mark.W = 13f*k;
            mark.H = 40f*k;
        });

        // One update under full cover on either side of the live teleport.
        var veil = hud.Rect(-1,0,0,1920,1080,"#DCEAF2",0);
        hud.Track(t => veil.Alpha = HudTimeline.Ease(t,21.39f,.25f) *
            (1-HudTimeline.Ease(t,21.756f,.282f)));
        var curtain = hud.Rect(-1,0,0,1920,1080,Ink);
        hud.Track(t => curtain.Alpha = Math.Max(1-HudTimeline.Ease(t,0f,.05f),
            (t < 3.15f ? 0f : 1f) *
            (1-HudTimeline.Ease(t,compact ? CompactResume : 3.40f,compact ? .15f : .265f))));
        hud.Seek(0f);
        return hud;
    }

    private static void Showcase(HudTimeline hud, SquadRoster roster, int viewerSlot)
    {
        // Screen-space projection of the four waist markers at the ends of the
        // slow pullback (60° vertical at 16:9). Stagger labels below the props.
        float[] x0 = {369,727,1191,1510}, x1 = {432,759,1166,1466};
        float[] row = {685,747,717,693};
        for (int i=0; i<4; ++i)
        {
            int j = i;
            bool me = viewerSlot == i;
            var member = roster.Slots[i];
            var accent = me ? Gold : Cyan;
            float cue = 15.25f + .125f * (j == 1 ? 0 : j == 2 ? 1 : j == 0 ? 2 : 3);
            int slot = hud.Group(-1,x0[i]-130,row[i],cue-.02f,17.538f,.099f);
            var group = hud.Nodes[slot];
            var plate = hud.Rect(slot,0,0,260,86,Panel,.88f);
            var bar = hud.Rect(slot,0,0,4,86,accent);
            var sweep = hud.Rect(slot,0,28,2,15,accent,0);
            var grade = hud.Text(slot,17,7,220,27,$"{member.RankCn}  /  {member.RankEn}",17,accent,true);
            var call = hud.Text(slot,16,35,231,42,member.Callsign,26,White,true);
            hud.Rect(slot,241,12,7,7,accent,.84f);
            if (me)
            {
                hud.Rect(slot,0,86,99,32,Gold);
                hud.Text(slot,0,86,99,32,"▲  你",18,Ink,true,"center");
            }
            string[] steps = DecodeFrames(member.Callsign,i);
            hud.Track(t => {
                float age = t-cue;
                float follow = HudTimeline.Ease(t,15.25f,2.30f);
                group.X = (float)Math.Round(x0[j]-130+(x1[j]-x0[j])*follow);
                float open = HudTimeline.Out(t,cue,.16f);
                plate.W = 5+255*open;
                plate.Alpha = .88f*open;
                bar.Alpha = HudTimeline.Ease(t,cue,.05f);
                float u = HudTimeline.Clamp(age/.21f);
                sweep.X = 4+252*Math.Max(0,2*u-1);
                sweep.W = 2+249*(1-Math.Abs(2*u-1));
                sweep.Alpha = age>=0 && age<.21f ? .95f : 0;
                grade.Alpha = call.Alpha = HudTimeline.Ease(t,cue+.075f,.138f);
                call.Content = age < .085f ? steps[0] :
                    age < .25f ? steps[Math.Min(3,(int)((age-.085f)*24))] : member.Callsign;
            });
        }

        if (roster.Extras.Count == 0) return;
        int footer = hud.Group(-1,960,969,15.76f,17.51f,.157f);
        hud.Rect(footer,-623,-27,1246,54,Panel,.89f);
        hud.Text(footer,-603,-20,209,40,$"增援编队  /  {roster.TotalCount} 人",20,Cyan,true);
        hud.Rect(footer,-401,-13,2,26,Quiet,.6f);
        if (roster.Extras.Count <= 4)
        {
            for (int i=0; i<roster.Extras.Count; i++)
            {
                bool me = viewerSlot==4+i;
                string call = SquadMember.Fit(roster.Extras[i].Callsign,me ? 159 : 208,21);
                hud.Text(footer,-383+i*248,-20,235,40,(me?"你  /  ":"")+call,21,
                    me ? Gold : White,true,"center");
            }
        }
        else
        {
            bool me = viewerSlot>=4 && viewerSlot<roster.TotalCount;
            var label = me ? "你  /  "+roster.Extras[viewerSlot-4].Callsign
                           : "先遣组已就位";
            hud.Text(footer,-364,-20,408,40,$"后续队员  {roster.Extras.Count} 人",21,Quiet,true);
            hud.Text(footer,52,-20,538,40,label,22,me ? Gold : White,true,"right");
        }
    }

    // Precompute the four states once. Reveal Unicode text elements atomically.
    private static string[] DecodeFrames(string name,int salt)
    {
        const string alphabet="JK7X9E1M4V0ZR8";
        var frames = new string[4];
        int[] starts = StringInfo.ParseCombiningCharacters(name);
        for (int stage=0; stage<4; stage++)
        {
            var sb = new StringBuilder();
            for (int i=0; i<starts.Length; i++)
            {
                int end = i+1==starts.Length ? name.Length : starts[i+1];
                if (i*4 < stage*starts.Length || " 1.:ilI|-/".IndexOf(name[starts[i]])>=0)
                    sb.Append(name,starts[i],end-starts[i]);
                else sb.Append(alphabet[(i*5+stage+salt*3)%alphabet.Length]);
            }
            frames[stage] = sb.ToString();
        }
        return frames;
    }
}
