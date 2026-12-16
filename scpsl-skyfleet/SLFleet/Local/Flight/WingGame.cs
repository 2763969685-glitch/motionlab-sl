#nullable enable
using System;
using System.Text;
using System.Globalization;

namespace SkyDuel;

// Even numbered seats fly for GOC, odd numbered seats for Sigma-9. The index is
// stable from the first credit to the podium, even if a pilot disconnects.
internal sealed partial class WingGame
{
    internal const int Duration=90;
    // Count actual pilots. An optional training size requires a unanimous request.
    internal static int Seats(int count,int unanimous=0)
    {
        if(count<1||unanimous<0)throw new ArgumentOutOfRangeException();
        return checked((Math.Max(count,unanimous)+1)/2*2);
    }
    internal static int ActualModel(int preferred,int assignedSlot)=>preferred;

    internal readonly Pilot[] Jets;
    internal readonly int[] Hp, Focus, Struck, Dodged, LastLost, LastEvade;
    internal readonly bool[] Bots;
    internal readonly string[] Names;
    private readonly int[] damage;
    internal readonly V[] PulseFrom,PulseTo;
    internal readonly int[] LostAmount,LastBlock,LastRoll,PulseTarget,Deflected,MoveReadyAt;
    internal int EventFrame(int i)=>Math.Max(Math.Max(LastLost[i],LastEvade[i]),
        Math.Max(Healed[i],Math.Max(LastSkill[i],Math.Max(Jets[i].ChargedAt,Jets[i].PulseFrame))));
    private readonly Aim[] commands;
    internal int Frame {get;private set;}
    internal int Remaining=>Math.Max(0,Duration-Frame/Match.Hz);
    internal int Winner {get;private set;}=-2;
    internal bool Ended=>Winner!=-2;
    internal int Size=>Jets.Length;
    internal bool Rain;
    internal Vortex? Storm=>Rain?new Vortex(Frame):null;
    internal int Width=>Size/2;
    internal int MVP
    {
        get
        {
            int best=-1;
            for(int i=0;i<Size;i++) {
                if(Winner>=0 && i%2!=Winner) continue;
                if(best<0 || Better(i,best)) best=i;
            }
            return best;
        }
    }
    private bool Better(int a,int b)
    {
        int delta=Jets[a].Points-Jets[b].Points;
        if(delta!=0) return delta>0;
        if(Hp[a]!=Hp[b]) return Hp[a]>Hp[b];
        if(Dodged[a]!=Dodged[b]) return Dodged[a]>Dodged[b];
        return !Bots[a] && Bots[b];
    }
    internal int Total(int team)
    {
        int sum=0;
        for(int i=team;i<Size;i+=2) sum+=Hp[i];
        return sum;
    }
    internal int Alive(int team)
    {
        int n=0;
        for(int i=team;i<Size;i+=2) if(Hp[i]>0) n++;
        return n;
    }
    // Preserve both preferences where possible. Reserve the remaining places
    // for the other side once the preferred side fills.
    internal static int[] Assign(int[] preferences,int capacity)
    {
        if(capacity<2 || capacity%2!=0 || preferences.Length>capacity)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        var result=new int[preferences.Length];
        var used=new int[2];
        for(int pass=0;pass<2;pass++)
        for(int i=0;i<preferences.Length;i++)
        {
            int side=preferences[i];
            if((side<0)!=(pass==1)) continue;
            if(side<0) side=used[0]<=used[1]?0:1;
            if(side>1) throw new ArgumentOutOfRangeException(nameof(preferences));
            if(used[side]>=capacity/2) side=1-side;
            result[i]=2*(used[side]++)+side;
        }
        return result;
    }
    internal static string CleanName(string? raw,int ordinal)
    {
        var b=new StringBuilder();
        var elements=StringInfo.GetTextElementEnumerator(raw??"");
        while(elements.MoveNext() && b.Length<12)
        {
            var s=elements.GetTextElement();
            if(b.Length+s.Length>12) break;
            if(s.IndexOfAny(Unsafe)>=0 || char.IsControl(s,0) ||
                CharUnicodeInfo.GetUnicodeCategory(s,0)==UnicodeCategory.Format) continue;
            b.Append(s);
        }
        return b.ToString().Trim() is string name && name.Length!=0 ? name : "飞行员"+(ordinal+1);
    }
    private static readonly char[] Unsafe={'<','>','{','}','\u2028','\u2029'};
    internal string Call(int i)=>(i%2==0?"F":"V")+(i/2+1).ToString("00");
    internal string Label(int i)=>Call(i)+" "+(Bots[i]?"AI ":"")+Names[i];

    // The first element is always the leader. Extra flights of up to three
    // peel into separate chevrons instead of extending one unbounded line.
    internal static V Formation(int rank,int count)
    {
        int group=rank/3, offset=rank%3;
        int wing=offset==0?0:offset==1?-1:1;
        int lane=group%3,row=group/3;
        double x=lane==0?0:lane==1?-86:86;
        double y=lane==0?0:lane==1?24:-24;
        if(count==2 && rank==1) wing=1;
        return new V(x+wing*27,y+Math.Abs(wing)*4,-row*74-(lane>0?48:0)-Math.Abs(wing)*23);
    }
    internal WingGame(int size)
    {
        if(size<2 || size%2!=0) throw new ArgumentOutOfRangeException(nameof(size));
        Jets=new Pilot[size]; Focus=new int[size]; Hp=new int[size]; Bots=new bool[size]; Names=new string[size];
        AssignRoles(size);
        LastLost=new int[size]; LastEvade=new int[size]; Struck=new int[size]; Dodged=new int[size];
        commands=new Aim[size]; damage=new int[size];
        PulseFrom=new V[size];PulseTo=new V[size];
        LostAmount=new int[size];LastBlock=new int[size];LastRoll=new int[size];PulseTarget=new int[size];
        Deflected=new int[size];MoveReadyAt=new int[size];
        for(int i=0;i<size;i++)
        {
            int sign=i%2==0?1:-1;
            var v=Formation(i/2,Width);
            Jets[i]=new Pilot(new V(sign*(v.X-18),v.Y,sign*(v.Z-192)),new Aim(i%2*180,0));
            Focus[i]=i^1;
            Names[i]="云雀"+(i/2+1);
            Hp[i]=Match.Goal;
            LastLost[i]=LastEvade[i]=LastBlock[i]=LastRoll[i]=MoveReadyAt[i]=-1000;PulseTarget[i]=-1;
        }
    }
    internal void TakeOver(int i)
    {
        Bots[i]=true;
        Jets[i].PulseQueued=false;
        Names[i]="接替"+(i/2+1);
    }
    private int Pick(int i,bool friendly,bool cycle,int after)
    {
        double best=-1e9;
        int found=-1;
        var p=Jets[i]; var forward=p.Nose.Forward;
        for(int step=1;step<=Size;step++)
        {
            int j=(after+step)%Size;
            if(j==i || Hp[j]==0 || ((j%2==i%2)!=friendly)) continue;
            if(cycle) return j;
            var rel=Jets[j].P-p.P;
            double length=Math.Max(.01,rel.Length);
            double value=forward.Dot(rel)/length-length/1100;
            if(value>best) {best=value; found=j;}
        }
        return found;
    }
    private void Select(int i,int j)
    {
        if(j==Focus[i]) return;
        var p=Jets[i];
        p.PulseQueued=false;
        p.Progress=0; p.Tracking=false; p.ChargedAt=p.AlignedAt=-500;
        Focus[i]=j;
    }
    internal bool Cycle(int i)
    {
        if(Ended || Jets[i].PulseQueued) return false;
        int next=Pick(i,Hp[i]==0,true,Focus[i]);
        if(next<0 || next==Focus[i]) return false;
        Select(i,next); return true;
    }
    internal bool Act(int i,Move move)
    {
        if(Ended || Hp[i]==0) return false;
        var p=Jets[i];
        if(move!=Move.Pulse) return p.Activate(move);
        if(!p.Charged || p.PulseQueued || Hp[Focus[i]]==0) return false;
        return p.PulseQueued=true;
    }
    // Bounded selection for the cockpit. Keep the visible focus, plus the
    // closest neighbours. Concealed contacts consume no slots in the pool.
    internal int Contacts(int i,int[] ids,double[] distances,V? look=null)
    {
        int filled=0, limit=ids.Length;
        for(int j=0;j<Size;j++){
            if(j==i||Hp[j]<=0)continue;
            V delta=Jets[j].P-Jets[i].P;
            double d=delta.Dot(delta);
            if(Rain && i%2!=j%2 && !Recon.Nearby(delta))continue;
            if(j==Focus[i])d=-1; // always keep the pointer, even at the rear pole
            else if(look.HasValue){
                // More than 160 degrees of horizontal coverage, including a
                // margin for a turn between draws. Keep very close passes.
                double front=look.Value.Dot(delta);
                if(d>35*35&&(front<=0||front*front<.0225*d))continue;
            }
            int k=filled;
            if(k==limit && d>=distances[k-1])continue;
            for(;k>0 && d<distances[k-1];k--){
                if(k<limit){ids[k]=ids[k-1];distances[k]=distances[k-1];}
            }
            ids[k]=j;distances[k]=d;
            if(filled<limit)filled++;
        }
        return filled;
    }
    internal int Threat(int i)
    {
        int best=-1;
        for(int j=1-i%2;j<Size;j+=2)
            if(Hp[j]>0 && Focus[j]==i && Jets[j].Progress>0 &&
               (best<0 || Jets[j].Progress>Jets[best].Progress)) best=j;
        return best;
    }
    private Aim Computer(int i)
    {
        var p=Jets[i];
        if((Frame+i*7)%48==0 && p.Progress<.05 && !p.PulseQueued)
            Select(i,Pick(i,false,false,i));
        if(p.Charged && Frame-p.ChargedAt>=17+i%8) Act(i,Move.Pulse);
        var rel=Jets[Focus[i]].P-p.P;
        var aim=rel.Bearing;
        double yaw=Math.Abs(Aim.Delta(p.Nose.Heading,aim.Heading)), t=Frame*Match.Step;
        if(p.Cooldown<=0 && !p.Returning)
        {
            int threat=Threat(i);
            if(threat>=0 && Jets[threat].Progress>.81 && (Frame/120+i)%3==0) Act(i,Move.Burst);
            else if(yaw>110) Act(i,Move.Curve);
            else if(rel.Length<26) Act(i,Move.Burst);
        }
        double weave=Math.Sin(t*.94+i*2.5);
        if((Frame+i*37)%560>425 && p.Progress<.1)
            return new Aim(aim.Heading+weave*52,aim.Climb+15*Math.Cos(t+i));
        return new Aim(aim.Heading+5*weave,aim.Climb+4*Math.Cos(t*.7+i));
    }
    internal void Tick(Aim[] inputs)
    {
        if(Ended) return;
        for(int i=0;i<Size;i++)
            if(Hp[i]>0){
                if(Bots[i])AutoSkill(i);
                commands[i]=Bots[i]?Computer(i):inputs[i];
            }
        Frame++;
        var field=Storm;
        for(int i=0;i<Size;i++)
        {
            damage[i]=0;
            if(Hp[i]>0){
                bool recovering=Jets[i].Cooldown>0;
                Jets[i].Advance(commands[i],Match.Step,field);
                if(recovering&&Jets[i].Cooldown==0)MoveReadyAt[i]=Frame;
            }
        }
        // Read the same frame for every seat. Cap overkill and rotate credit
        // priority so simultaneous last-shield contacts never create extra points.
        for(int k=0;k<Size;k++)
        {
            int i=(k+Frame)%Size;
            if(Hp[i]==0) continue;
            int j=Focus[i];
            var p=Jets[i];
            // A contact outside the rain curtain cannot score, even for AI seats.
            if(Rain && !Recon.Nearby(Jets[j].P-p.P))
            {
                p.PulseQueued=p.Tracking=false;
                p.Progress=0;p.ChargedAt=p.AlignedAt=-500;
                continue;
            }
            // Humans track with the camera sample taken for this tick. Banking,
            // steering limits and weather affect the hull, never the reticle.
            Aim sight=Bots[i]?p.Nose:commands[i];
            double hold=Rain?.65:Match.Hold;
            if(Frame<FocusUntil[i])hold/=1.75;
            bool result=Match.ResolvePair(p,Jets[j],Frame,sight,hold);
            if(p.PulseFrame==Frame){
                PulseTarget[i]=j;PulseFrom[i]=p.P;PulseTo[i]=Jets[j].P;
                Deflected[i]=Jets[j].Shield?1:Guarded(j)?2:0;
            }
            if(result)
            {
                if(Guarded(j)){
                    Armor[j]--;LastBlock[j]=Frame;p.PulseHit=false;LastEvade[j]=Frame;Dodged[j]++;continue;
                }
                if(damage[j]<Hp[j])
                {
                    damage[j]++; p.Points++; Struck[j]=i; LastLost[j]=Frame;
                }
                else p.PulseHit=false;
            }
            else if(p.PulseFrame==Frame && Jets[j].Shield)
            {
                LastRoll[j]=LastEvade[j]=Frame; Dodged[j]++;
            }
        }
        // Count consecutive simulation ticks in the moving weather volume.
        // Allocate simultaneous contact points first and never credit the weather.
        for(int i=0;i<Size;i++){
            var p=Jets[i];
            p.StormTicks=Hp[i]>0&&field.HasValue&&field.Value.Contains(p.P)?p.StormTicks+1:0;
            if(p.StormTicks>0&&p.StormTicks%Vortex.LossInterval==0&&damage[i]<Hp[i]){
                if(damage[i]==0)Struck[i]=-1;
                ++damage[i];
                LastLost[i]=p.LastStormLoss=Frame;
            }
            if(damage[i]==0)continue;
            LostAmount[i]=damage[i];
            Hp[i]-=damage[i];
            if(Hp[i]==0)p.StormTicks=0;
        }
        int blue=Total(0),gold=Total(1);
        if(blue==0 || gold==0 || Frame>=Match.Hz*Duration)
        {
            Winner=blue==gold?-1:blue>gold?0:1;
            return;
        }
        for(int i=0;i<Size;i++)
            if(Hp[Focus[i]]==0 || (Hp[i]==0 && Focus[i]%2!=i%2))
                Select(i,Pick(i,Hp[i]==0,false,i));
    }
}
