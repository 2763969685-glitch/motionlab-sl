#nullable enable
using System;
namespace SkyDuel;

internal sealed partial class WingGame {
    internal readonly Recon Scan=new();
    internal int[] Uses=null!,Models=null!,SkillReady=null!,Armor=null!,GuardUntil=null!,FocusUntil=null!,LastSkill=null!,Healed=null!;
    void AssignRoles(int n){
        Uses=new int[n];Models=new int[n];SkillReady=new int[n];Armor=new int[n];GuardUntil=new int[n];
        FocusUntil=new int[n];LastSkill=new int[n];Healed=new int[n];
        for(int i=0;i<n;i++){
            Models[i]=4*(1-i%2)+(i/2)%4;
            LastSkill[i]=Healed[i]=-1000;
        }
    }
    internal bool Guarded(int i)=>Armor[i]>0&&GuardUntil[i]>Frame;
    internal int Wait(int i){
        var rest=Math.Max(0,(SkillReady[i]-Frame+Match.Hz-1)/Match.Hz);
        return Rain&&Recon.Scout(Models[i])?Math.Max(rest,Scan.Wait(this,i)):rest;
    }
    internal static int Delay(int type)=>type%4==2?16:type%4==3?15:12;
    internal string SkillName(int i)=>Ability(Models[i],Rain);
    internal static string Ability(int type,bool Rain)=>(type%4) switch{0=>"聚焦",1=>Rain?"侦察":"回旋",2=>"护航",_=>"补给"};
    internal bool Skill(int i,out string msg){
        msg="当前无法使用技能。";
        if(Ended||i<0||i>=Size||Hp[i]<=0)return false;
        if(Wait(i)>0){msg=SkillName(i)+" 冷却 "+Wait(i)+"s";return false;}
        int delay=Delay(Models[i]);
        switch(Models[i]%4){
            case 0:
                FocusUntil[i]=Frame+4*Match.Hz;msg="聚焦　脉冲充能加快 75% · 4 秒";break;
            case 1:
                if(Rain){
                    if(!Scan.Scan(this,i,Models[i],true,out msg))return false;
                }else{
                    if(Jets[i].Cooldown<=0){msg="机动已就绪";return false;}
                    Jets[i].Cooldown=0;msg="回旋　机动恢复";
                }
                break;
            case 2:
                bool applied=false;
                for(int j=i%2;j<Size;j+=2)if(Hp[j]>0&&!Guarded(j)){
                    Armor[j]=Scan.Active(this,1-i%2)?2:1;
                    GuardUntil[j]=Frame+4*Match.Hz;applied=true;
                }
                if(!applied){msg="护航已生效";return false;}
                msg="护航　全队临时盾 4 秒";break;
            default:
                int best=-1;
                for(int j=i%2;j<Size;j+=2)
                    if(Hp[j]>0 && Hp[j]<Match.Goal && (best<0||Hp[j]<Hp[best]||(Hp[j]==Hp[best]&&best==i)))best=j;
                if(best<0){msg="全队护盾完好";return false;}
                Hp[best]++;Healed[best]=Frame;
                msg="补给　"+Call(best)+" 恢复一格";break;
        }
        LastSkill[i]=Frame;SkillReady[i]=Frame+delay*Match.Hz;Uses[i]++;return true;
    }
    void AutoSkill(int i){
        if(Frame<Match.Hz*3 || (Frame+i*41)%193!=0 || Wait(i)>0)return;
        int role=Models[i]%4;
        if(role==1 && Rain)return; // Do not take the team's scan cooldown away from a pilot.
        if(role==0&&!Jets[i].Tracking)return;
        if(role==2&&Threat(i)<0)return;
        Skill(i,out _);
    }
}
