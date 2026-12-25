using UnityEngine;
using LabApi.Features.Wrappers;

internal sealed partial class Briefing {
    // These two labels are native scene objects, independent of the HUD and
    // the rotating seal. Keep the untyped suffix transparent to lock the pen.
    const string TeamName="GOC急袭小组", TeamEn="GOC  STRIKE  TEAM";
    static readonly int[] Prefix={0,1,2,3,6,7,8,9,10,11,14,15,16,17};
    // Right ink bounds in the native font's reference plane. The caret
    // never enters the TMP string, so it cannot shift a centre-aligned line.
    static readonly int[] NameEdge={0,760,786,810,842,875,908,940};
    static readonly int[] EnEdge={0,776,788,799,818,827,837,841,852,862,880,889,900,911};
    const float NameSize=.322f, EnSize=.172f;
    TextToy titleZh,titleEn;
    PrimitiveObjectToy caret,titlePin,titleRule;
    bool closed,ruleSettled;
    int typedZh,typedEn;
    void PrepareTitle(){
        TextToy Line(float y,float scale){
            var label=TextToy.Create(seal+P(3.42f,y,0),Quaternion.identity,
                                    Vector3.one*scale,null,false);
            label.IsStatic=true;
            label.DisplaySize=new Vector2(435,68);
            label.TextFormat="";
            Publish(label);
            return label;
        }
        titleZh=Line(-.016f,NameSize);
        titleEn=Line(-.996f,EnSize);
        caret=Moving(seal+P(0,0,6),P(.044f,.52f,.016f),0xffdb72);
        caret.MovementSmoothing=0;
        // Sleek horizontal cyan tactical divider bar + gold anchor pin sweeping in during dock.
        titlePin=Moving(seal+P(1.58f,-.555f,0),P(.001f,.001f,.014f),0xffdb72,Spin(45));
        titlePin.MovementSmoothing=128;
        titleRule=Moving(seal+P(1.70f,-.555f,0),P(.001f,.024f,.014f),0x72e9ff);
        titleRule.MovementSmoothing=128;
        closed=ruleSettled=false;
        typedZh=typedEn=0;
    }
    static string TypeLine(string text,int n,string col){
        return "<size=38><b><#"+col+">"+text.Substring(0,n)
            +(n==text.Length?"":"<alpha=#00>"+text.Substring(n))+"</color></b></size>";
    }
    void TypeTitle(float u){
        if(!ruleSettled && titleRule!=null && u>=SealLock+.12f){
            float k=Settle(u,SealLock+.12f,SealClear+.42f);
            float pk=Snap(u-(SealLock+.10f),.24f);
            if(titlePin!=null){
                float ps=Mathf.Max(.001f,.085f*pk);
                titlePin.Scale=P(ps,ps,.014f);
            }
            float w=Mathf.Max(.001f,3.52f*k);
            titleRule.Position=seal+P(1.70f+w*.5f,-.555f,0);
            titleRule.Scale=P(w,.024f,.014f);
            if(u>=SealClear+.50f){
                if(titlePin!=null)Hold(titlePin,true);
                Hold(titleRule,true);
                ruleSettled=true;
            }
        }
        float t=u-SealClear;
        if(t<0||closed)return;
        if(t>=.95f&&typedEn==Prefix.Length-1){
            caret.Flags=(AdminToys.PrimitiveFlags)0;
            closed=true;
            return;
        }
        // Absolute cue time skips obsolete intermediate prefixes after a hitch.
        int a=Mathf.Min(TeamName.Length,1+Mathf.FloorToInt(t/(bladePitch/3)));
        int b=Mathf.Clamp(1+Mathf.FloorToInt((t-.457f)/.034f),0,Prefix.Length-1);
        if(a==typedZh&&b==typedEn)return;
        float edge=b==0?(NameEdge[a]-839.5f)*NameSize/.284f+7
                       :(EnEdge[b]-839.5f)*EnSize/.128f+5;
        caret.Position=seal+P(3.42f+edge/58.42f,b==0?-.048f:-1.018f,0);
        if(b>0&&typedEn==0)caret.Scale=P(.035f,.267f,.016f);
        if(a!=typedZh){
            titleZh.TextFormat=TypeLine(TeamName,a,EdgeDisplay.White);
            typedZh=a;
        }
        if(b!=typedEn){
            titleEn.TextFormat=TypeLine(TeamEn,Prefix[b],EdgeDisplay.Ice);
            typedEn=b;
            if(b==Prefix.Length-1)Note($"TITLE complete at={u+SealStart:F3} zh={a} en={b}");
        }
    }
}
