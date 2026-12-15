using System;

namespace SkyDuel;

// Input state belongs to one seat, never to the lobby or to the next match.
// Manual play still requires a press. A held button is consumed by one pulse.
internal sealed class FlightControls
{
    internal bool Held { get; private set; }
    internal bool Assisted { get; private set; }
    internal bool UsedAssistance { get; private set; }
    private bool buttonDown;
    private Move pending;
    private int pendingUntil=-1;
    private const int BufferTicks=12;
    private int presses,used;
    internal string Summary=>$"{used}/{presses}{(UsedAssistance?" +assist":"")}";

    internal void Assistance(bool on)
    {
        Assisted=on; UsedAssistance|=on;
        pendingUntil=-1;
        Held=false;
    }

    internal string Request(Match m,int slot,Move move,bool started,out bool accepted)
    {
        accepted=false;
        if(m.Ended) return "本局已结束";
        presses++;
        if(!started) return "已收到按键  /  等倒计时结束";
        var p=m.Pilots[slot];
        accepted=m.Activate(slot,move);
        if(accepted)
        {
            used++;
            if(move==Move.Pulse) Held=false; else pendingUntil=-1;
            return move==Move.Burst?"翻滚冲刺 · 短暂闪避":move==Move.Curve?"减速盘旋 · 鼠标转向":"脉冲已释放";
        }
        if((move==Move.Burst || move==Move.Curve) && p.Cooldown>0 && p.Cooldown<=BufferTicks*Match.Step+1e-9)
        {
            // Only the last request survives this short window. Never reduce recovery.
            pending=move; pendingUntil=m.Frame+BufferTicks+1; accepted=true;
            return move==Move.Burst?"冷却将结束 · 已预按翻滚":"冷却将结束 · 已预按急转";
        }
        if(move!=Move.Pulse) return $"J / K 共用冷却  ·  还需 {Math.Max(.1,Math.Ceiling(p.Cooldown*10)/10):F1}s";
        if(p.Rest>0) return $"脉冲恢复中  ·  还需 {Math.Max(.1,Math.Ceiling(p.Rest*10)/10):F1}s";
        if(p.PulseQueued) return "脉冲已释放";
        if(m.Pilots[1-slot].Shield) return "对手翻滚中  /  等紫光消退";
        return p.Tracking?"还没充满  /  按住左键":"未对准  /  跟随光框";
    }

    internal string? Button(Match m,int slot,bool down,bool started)
    {
        if(down==buttonDown) return null;
        buttonDown=down;
        if(!down)
        {
            bool cancelled=Held;
            Held=false;
            return cancelled?"已松开  /  框变绿再点，或按住等充满":null;
        }
        string status=Request(m,slot,Move.Pulse,started,out bool sent);
        if(!sent && !m.Ended && !m.Pilots[slot].PulseQueued)
        {
            Held=true;
            return "已按下  /  保持按住，充满释放一次";
        }
        return status;
    }

    internal void BeforeTick(Match m,int slot)
    {
        if(pendingUntil>=m.Frame && m.Pilots[slot].Cooldown<=0)
        {
            if(m.Activate(slot,pending)) used++;
            pendingUntil=-1;
        }
        if((Held || Assisted) && m.CanPulse(slot) && m.Activate(slot,Move.Pulse))
        {
            if(Held) used++;
            Held=false;
        }
        if(!Assisted) return;
        Pilot p=m.Pilots[slot],q=m.Pilots[1-slot];
        if(p.Cooldown>0 || p.Returning) return;
        if(q.Progress>.74 && !p.PulseQueued) m.Activate(slot,Move.Burst);
        else if(Math.Abs(Aim.Delta(p.Nose.Heading,m.Relative(slot).Bearing.Heading))>108)
            m.Activate(slot,Move.Curve);
    }
}