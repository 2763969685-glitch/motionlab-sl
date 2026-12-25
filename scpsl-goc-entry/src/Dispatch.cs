using UnityEngine;
using System.Text;
public sealed partial class GocLive {
    // Times are relative to the first flight frame, independent of render or server FPS.
    // Precompute TMP runs once. Retaining the transparent suffix stops the line from
    // drifting sideways with each new letter in the centered native hint container.
    sealed class Transmission {
        public readonly float at, period;
        public readonly string english;
        public readonly string[] runs;
        public Transmission(float start,float interval,string line,string caption){
            at=start; period=interval; english=caption;
            runs=new string[line.Length];
            for(int i=0;i<line.Length;i++){
                string cursor=(i==line.Length-1)?"":(start>=20?"<#F4FDFF>":"<#FFBE66>")+line[i]+"</color>";
                if(i>0 && line[i]==' '){runs[i]=runs[i-1];continue;}
                runs[i]=i==line.Length-1 ? line :
                    line.Substring(0,i)+cursor+"<#00000000>"+line.Substring(i+1)+"</color>";
            }
        }
    }
    static readonly Transmission[] orders={
        new Transmission(0,.175f,"谈判已然破裂。","01    /    NEGOTIATIONS FAILED"),
        new Transmission(3.02f,.158f,"没有人尊重台风。","02    /    NO ONE RESPECTS A TYPHOON"),
        new Transmission(6.32f,.137f,"就像没有人试图与洪水和地震交流。","03   /   NO ONE NEGOTIATES WITH FLOODS OR QUAKES"),
        new Transmission(11.18f,.157f,"目标锁定 · A 桥","04    /    TARGET LOCK   +   BRIDGE A"),
        new Transmission(14.23f,.144f,"空降航线已确认。","05    /    DROP ROUTE CONFIRMED"),
        new Transmission(17,.152f,"控制 A 桥，封锁入口。","任务  01    /    SECURE GATE A"),
        new Transmission(20.37f,.155f,"清除一切威胁实体。","任务  02    /    ELIMINATE ALL THREAT ENTITIES"),
        new Transmission(23.82f,.108f,"急袭!  急袭!!  急袭!!!","执行    /    STRIKE   STRIKE   STRIKE")
    };
    static int DispatchIndex(float t){
        if(t<FlyStart || t>=Lead+7.22f)return -1;
        for(int i=orders.Length-1;i>=0;i--)if(t>=FlyStart+orders[i].at)return i;
        return -1;
    }
    static int StepAt(int i,float t){
        var item=orders[i];
        float u=t-FlyStart-item.at;
        if(i==7){
            // Three distinct strikes, the final punctuation coincides with release.
            if(u<.66f)return Mathf.Clamp((int)(u/.111f),0,2);
            if(u<1.52f)return 5+Mathf.Clamp((int)((u-.66f)/.116f),0,3);
            return 11+Mathf.Clamp((int)((u-1.52f)/.1015f),0,4);
        }
        int p=Mathf.Clamp((int)(u/item.period),0,item.runs.Length-1);
        // Spaces have width, but no ink. Never flush an unchanged text run.
        while(p>0 && item.runs[p]==item.runs[p-1])p--;
        return p;
    }
    static int DispatchKey(float t){
        int i=DispatchIndex(t);
        return i<0?-1:32*i+StepAt(i,t);
    }
    static bool Dispatch(float t,out string body,out string translation,out bool urgent){
        int i=DispatchIndex(t);
        urgent=i>=6;
        if(i<0){body=translation=null;return false;}
        var item=orders[i];
        body=item.runs[StepAt(i,t)];
        translation=item.english;
        return true;
    }
}
