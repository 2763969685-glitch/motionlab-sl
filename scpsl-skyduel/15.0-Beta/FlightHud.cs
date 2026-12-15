using System;
using System.Globalization;
using System.Text;

namespace SkyDuel;

// The native client has one hint channel. Compose persistent layers, input
// acknowledgements and short events together so they cannot erase one another.
internal sealed class FlightHud
{
    private const string Blue="78E5FF",Gold="FFD28A",Mint="78FFBE",Red="FF8B75",
        White="F1F8FF",Muted="B3CADF",Violet="CEB0FF";
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private const string Layers="<line-height=0>";
    private readonly StringBuilder frame=new(1152);
    private string notice="";
    private float noticeUntil;
    private static string Paint(string rgb,string text)=>$"<color=#{rgb}>{text}</color>";
    private static string Clock(double seconds)=>Math.Max(.1,Math.Ceiling(seconds*10-1e-8)/10).ToString("0.0",Inv)+"s";
    private static string Tone(int side)=>side==0?Blue:Gold;
    private static string Name(int side)=>side==0?"自由之鸟":"女武神";

    internal static string LevelName(Difficulty level)=>
        level==Difficulty.Cadet?"练习":level==Difficulty.Ace?"王牌":"标准";
    private static string LevelTint(Difficulty level)=>
        level==Difficulty.Cadet?Mint:level==Difficulty.Ace?Gold:Blue;

    internal static string Hangar(bool multiplayer,FlightLog? book=null)
    {
        Difficulty level=book?.Level??Difficulty.Standard;
        string again=book!=null && book.HasRun?
            "上局 "+book.LastResult+"     {2} 再战 · "+Name(book.LastSide)+(book.LastAssist?" / 辅助":" / 手动"):
            "鼠标转向，跟住光框，按住 {2} 等待充满";
        string mode=multiplayer?"{3}  邀请双人":"90 秒     /     5 格护盾";
        return "<size=16><color=#B7D8E9>GOC  1781      /      SKY DUEL      /      Σ-9</color></size>\n"+
            "<size=35><b>云 上 交 锋</b></size>\n"+
            "<size=23><b><color=#78E5FF>{0}  自由之鸟</color>      <color=#FFD28A>{1}  女武神</color></b></size>\n"+
            "<size=20>{5}  电脑  "+Paint(LevelTint(level),"<b>"+LevelName(level)+"</b>")+"     "+mode+"</size>\n"+
            "<size=19><color=#A9FFDC>潜行键（默认 C）  辅助单人    ·    只需鼠标跟随</color></size>\n"+
            "<size=18>"+again+"</size>\n"+
            "<size=15><color=#BDCDDE>未绑定？Esc → 服务器专属设置 → SkyDuel    /    控制台 .skyduel easy</color></size>";
    }
    internal static string Replay(ReplayShot shot)
    {
        int n=Math.Min(16,Math.Max(0,(int)(16*shot.Seconds/FinishReplay.Duration)));
        string bar=Paint(Tone(shot.Winner),new string('█',n))+Paint("7696AE",new string('░',16-n));
        return Layers+"<voffset=8.8em><size=18>"+Paint(Gold,"REPLAY")+"     决胜回放     /     "+
            Paint(Tone(shot.Winner),Name(shot.Winner))+"</size></voffset>\n"+
            "<voffset=-7.1em><size=16>"+bar+"      退格跳过</size></voffset></line-height>";
    }
    internal static string Results(Match m,int slot,string summary,bool assisted,bool solo)
    {
        var p=m.Pilots[slot]; var q=m.Pilots[1-slot];
        string outcome=m.Winner<0?"平  局":m.Winner==slot?"胜  利":"惜  败";
        string mode=solo?LevelName(m.Difficulty)+(assisted?" · 辅助":" · 手动"):"双人";
        string tip=p.Shots==0?"跟住光框，按住左键直到充满":p.Points==0?"等对手的紫光消退再释放":
            q.Points>=3?"对手充能时按 J 闪避":m.Health(slot)==Match.Goal && m.Winner==slot?"全盾获胜":"";
        if(summary.Length>0) summary="<size=17>"+Paint(Gold,summary)+"</size>\n";
        return $"<size=17>{Paint(Tone(slot),Name(slot))}   /   {mode}   /   {m.Elapsed:F1}s</size>\n"+
            $"<size=33><b>{outcome}</b></size>\n"+
            $"<size=21>{Paint(Blue,"GOC  "+m.Health(0))}     剩余护盾     {Paint(Gold,m.Health(1)+"  Σ-9")}</size>\n"+
            $"<size=19>释放 {p.Shots}     命中 {p.Points}     闪避 {q.Shots-q.Points}</size>\n"+
            summary+"<size=17>"+tip+(solo && summary.Length>0?"    左键再战":"")+"</size>";
    }
    internal void Notify(string message,float now)
    {
        notice=message.Replace("左键","{2}").Replace("J / K","{0} / {1}"); noticeUntil=now+.87f;
    }
    // Indices must match Input.ActionKey. Native hints are formatted on the client.
    internal static readonly string[] DefaultKeys={"J","K","左键","V","退格","L"};
    private bool detailed=true;
    private int previousLight;
    private bool previousCockpit;
    private float viewUntil;
    internal bool ToggleDetails() => detailed=!detailed;

    // One native TMP frame per pilot. Explicit offsets keep changing numbers and
    // multi-byte labels from shifting a row on the opposite side of the screen.
    // TMP defaults to pixels without a suffix, saving two bytes per row.
    private void Line(int y,string text)
    {
        frame.Append("<voffset=").Append(y.ToString(Inv)).Append(">")
             .Append(text).Append("</voffset>\n");
    }
    private static string Tint(string rgb,string label)=>"<#"+rgb+">"+label+"</color>";
    private static string Shields(int count,int age,string tint)
    {
        bool lost=count<Match.Goal && age>=0 && age<37;
        string ghost=lost?Tint("FFF0C1"+Math.Min(255,(37-age)*10).ToString("X2"),"■"):"";
        return (count==0?"":Tint(tint,new string('■',count)))+
            ghost+new string('□',Match.Goal-count-(lost?1:0));
    }
    private const int Segments=10;
    // A filled block and a rule may resolve to different fonts on the client.
    private static readonly string[] Bars=MakeBars();
    private static string[] MakeBars()
    {
        var shapes=new string[Segments+1];
        for(int i=0;i<=Segments;i++) shapes[i]=new string('█',i)+new string('─',Segments-i);
        return shapes;
    }
    private void Meter(int y,string icon,string name,double fraction,string value,string color)
    {
        int n=(int)Math.Floor(Math.Min(1,Math.Max(0,fraction))*Segments+1e-8);
        Line(y,icon+" "+name+"  "+"<mspace=16>"+Tint(color,Bars[n])+"</mspace>"+"  "+value);
    }
    private static string Percent(double fraction) =>
        ((int)(100*Math.Min(1,Math.Max(0,fraction))+1e-8)).ToString(Inv)+"%";
    private void Meters(Pilot p,string tone)
    {
        Meter(-29,"◢","空速",p.Speed/150,Math.Round(p.Speed).ToString(Inv)+" m/s",White);
        if(p.Rest>0)
            Meter(-85,"≈","恢复",1-p.Rest/Match.Recovery,Clock(p.Rest),Gold);
        else
            Meter(-85,"≈","脉冲",p.Progress,Percent(p.Progress),p.Charged?Mint:tone);
        Meter(-141,"▲","机动",1-p.Cooldown/Pilot.MoveRecovery,
            p.Cooldown>0?Clock(p.Cooldown):"就绪",p.Cooldown>0?Gold:Mint);
    }
    internal static string Direction(Aim sight,Aim goal)
    {
        double dx=Aim.Delta(sight.Heading,goal.Heading),dy=goal.Climb-sight.Climb;
        string x=dx< -7?"左":dx>7?"右":"",y=dy< -6?"下":dy>6?"上":"";
        if(Math.Abs(dx)>112) return x+"后方"+(y.Length==0?"":" · 向"+y);
        return x.Length+y.Length==0?"正前方":x+y+"方";
    }
    private static string Cue(Match m,int i,string heading,double distance,bool held,bool assist)
    {
        Pilot p=m.Pilots[i],q=m.Pilots[1-i];
        if(p.Returning) return "← 自动返场";
        if(m.CanPulse(i)) return assist||held?"◎ 充满 · 正在释放":"◎ 已充满 · 单击{2}";
        if(q.Shield) return "◇ 对手翻滚 · 等紫光消退";
        if(p.Mode==Move.Burst) return p.Shield?"↗ 翻滚冲刺 · 闪避中":"↗ 翻滚冲刺";
        if(p.Mode==Move.Curve) return "← 减速急转";
        if(p.Rest>0) return "≈ 脉冲恢复 "+Clock(p.Rest);
        if(distance>Match.Range) return "→ 跟随光框靠近";
        if(distance<Match.MinRange) return "← 交错 · 转向追踪";
        if(p.Tracking) return assist?"◎ 辅助充能":held?"◎ 保持按住":"◎ 按住{2}";
        if(heading.StartsWith("左后") || heading.StartsWith("右后"))
            return "向"+heading[0]+"转"+(p.Cooldown<=0&&!assist?" · {1} 急转":"");
        return heading=="正前方"?"◎ 等机头跟上":"→ 跟随光框";
    }
    private static string Event(Pilot p,Pilot q,int outgoing,int incoming)
    {
        bool sent=outgoing>=0 && outgoing<49,received=incoming>=0 && incoming<49;
        if(sent && received && p.PulseHit && q.PulseHit) return Tint(Gold,"◆ 双方命中 · 护盾各 -1");
        if(sent && (!received || outgoing<=incoming))
            return p.PulseHit?Tint(Mint,"⊕ 命中 · 对手护盾 -1"):Tint(Violet,"◇ 对手闪避");
        if(received) return q.PulseHit?Tint(Red,"◇ 受击 · 护盾 -1"):Tint(Violet,"↗ 闪避成功");
        return "";
    }
    private static string Key(string label,bool active,bool locked,string tone)
    {
        string cell="【"+label+"】";
        return active?Tint(tone,cell):locked?Tint(Muted,cell):cell;
    }
    private static string Keys(Pilot p,bool held,string tone)
    {
        bool cooling=p.Cooldown>0;
        return Key("↗ {0} 闪避",p.Mode==Move.Burst,cooling,tone)+
            Key("← {1} 急转",p.Mode==Move.Curve,cooling,tone)+
            Key("◎ {2} 脉冲",p.Charged||held,p.Rest>0,p.Charged?Mint:tone);
    }
    internal string Draw(Match m,int i,Aim sight,int countdown,bool cockpit,int light,float now,
        bool held,bool assist,int tailFrames)
    {
        var p=m.Pilots[i]; var q=m.Pilots[1-i];
        V rel=m.Relative(i); double d=rel.Length;
        string heading=Direction(sight,rel.Bearing);
        int outgoing=m.Frame+tailFrames-p.PulseFrame,incoming=m.Frame+tailFrames-q.PulseFrame;
        string status=Event(p,q,outgoing,incoming);
        string own=Tone(i),other=Tone(1-i);
        string time=(m.Remaining/60).ToString(Inv)+":"+(m.Remaining%60).ToString("00",Inv);
        bool danger=q.Progress>.52 && !p.Shield && !p.Returning;
        bool settings=previousLight!=light || previousCockpit!=cockpit;
        if(settings) { previousLight=light;previousCockpit=cockpit;viewUntil=now+1.6f; }
        frame.Clear().Append(Layers);
        Line(373,"<size=30>◎ "+(m.Remaining<=15?Tint(Red,time):time)+"</size>");
        frame.Append("<size=21><margin=3%><align=left>");
        Line(373,Shields(m.Health(i),q.PulseHit?incoming:-1,own)+"  "+Name(i)+"  护盾 "+m.Health(i)+"/5");
        if(detailed&&!m.Ended) Meters(p,own);
        if(status.Length>0) Line(-230,"[ "+status+" ]");
        else if(!m.Ended && countdown<=0)
        {
            string cue=Cue(m,i,heading,d,held,assist);
            if(!detailed && p.Tracking && !p.Charged) cue+=" "+Percent(p.Progress);
            Line(-230,"[ "+cue+" ]");
        }
        frame.Append("</align><align=right>");
        if(!m.Ended)
        {
            if(detailed||danger)
            {
                string alert="≈ 对手充能 "+Percent(q.Progress);
                if(danger && p.Cooldown<=0 && !assist) alert+="  {0} 闪避";
                Line(90,Tint(danger?Red:other,alert));
            }
            double rate=(p.Nose.Forward*p.Speed-q.Nose.Forward*q.Speed).Dot(rel)/Math.Max(.01,d);
            string closing=rate>18?"→← 接近":rate< -18?"←→ 拉远":"＝ 平行";
            Line(-75,heading+"  "+((int)d).ToString(Inv)+" m"+(detailed?"  "+closing:""));
        }
        string foe=Name(1-i)+"  ◇ "+m.Health(1-i)+"/5";
        Line(-195,Tint(p.PulseHit && outgoing>=0 && outgoing<37?Mint:other,foe));
        if(!m.Ended) Line(-365,Keys(p,held,own));
        frame.Append("</align></margin>");
        if(!m.Ended)
        {
            if(countdown>0) Line(160,"<b>准备 "+countdown+"  ·  鼠标转向</b>");
            if(now<noticeUntil) Line(-305,Tint(Gold,notice));
            if(countdown>0 || now<viewUntil)
            {
                string mode=m.Versus?"双人":LevelName(m.Difficulty)+(assist?" · 辅助":" · 手动");
                Line(-267,"<size=16>"+mode+"   {3} "+(cockpit?"跟拍":"座舱")+"   {5} 亮度"+light+"   {4}退出</size>");
            }
        }
        return frame.Append("</size></line-height>").ToString();
    }
}
