using UnityEngine;
using System.Collections.Generic;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class NightWinter {
    // Local metres in the carrier. The slot runs aft of the collar, between
    // the two nozzles. Both leaves remain parallel to the rear bulkhead.
    const float BayY=-.223f, SlideZ=-4.67f, Travel=1.096f;
    readonly List<(Block part,Vector3 origin,int side,int driver)> bay=new List<(Block,Vector3,int,int)>(16);
    int bayFrame,lastLamp;
    void TailGate(){
        bay.Clear();bayFrame=-1;lastLamp=0;
        for(int side=-1;side<=1;side+=2){
            var mount=P(0,BayY,SlideZ);
            var leaf=Make(mount,Vector3.one,navy,moving:true,parent:hullRoot.Transform,pivot:true);
            leaf.SyncInterval=.019f;leaf.MovementSmoothing=41;
            bay.Add((leaf,mount,side,-1));
            void Plate(float x,float y,float z,float w,float h,float d,int col,float roll=0,int driver=0){
                var offset=P(x,side*y,-z);
                var b=Make(offset,P(w,h,d),col,Quaternion.Euler(0,0,roll*side),
                    moving:driver==1||driver==3,parent:leaf.Transform);
                if(driver!=0)bay.Add((b,offset,side,driver));
            }
            // Clipped corners follow the octagonal reveal. Only the short
            // outboard shoes run in the channels beside the two door skins.
            Plate(0,.532f,0,2.114f,1.056f,.124f,0x112037);
            Plate(0,.329f,.001f,2.936f,.65f,.12f,0x112037);
            Plate(0,.526f,.082f,2.069f,.981f,.046f,0x4b627d);
            Plate(0,.327f,.083f,2.842f,.58f,.046f,0x405b75);
            for(int s=-1;s<=1;s+=2){
                Plate(s*1.055f,.649f,0,.581f,.581f,.113f,0x112037,45);
                Plate(s*1.04f,.624f,.08f,.532f,.532f,.044f,0x465c74,45);
                Plate(s*.731f,.561f,.117f,.563f,.768f,.052f,0x344960);
                Plate(s*.731f,.56f,.149f,.514f,.71f,.043f,0x607892);
                Plate(s*1.197f,.696f,.135f,.514f,.123f,.073f,0x22374c,-45*s);
                Plate(s*1.197f,.696f,.181f,.354f,.043f,.029f,0x99b1c1,-45*s);
                Plate(s*1.25f,.355f,.13f,.221f,.212f,.066f,0x273d58);
                Plate(s*1.25f,.355f,.17f,.092f,.085f,.031f,0x8ba3b7,45);
                Plate(s*.732f,.612f,.18f,.403f,.349f,.045f,0x172d46);
                for(int j=-1;j<=1;j++)Plate(s*(.732f+.103f*j),.612f,.216f,.044f,.25f,.04f,0x849bac,-22*s);
                Plate(s*1.467f,.156f,0,.195f,.232f,.083f,0x849ab1);
                Plate(s*.91f,.143f,.151f,.936f,.136f,.063f,0x0b2133);
                Plate(s*.931f,.141f,.19f,.711f,.039f,.027f,0x87e3fc);
            }
            Plate(0,.564f,.146f,.76f,.761f,.081f,0x15507c);
            Plate(0,.786f,.202f,.68f,.225f,.052f,0x172d46);
            var label=LabApi.Features.Wrappers.TextToy.Create(P(0,side*.786f,-.245f),
                Quaternion.identity,Vector3.one*.052f,null,false);
            label.Parent=leaf.Transform;label.IsStatic=true;
            label.DisplaySize=new Vector2(200,50);
            label.TextFormat="<size=38><color=#DCEEFF><b>"+(side>0?"G O C":"0 1")+"</b></color></size>";
            Publish(label);
            Plate(0,.06f,.151f,2.831f,.108f,.088f,0x071528);
            Plate(0,.061f,.204f,2.618f,.028f,.023f,amber,0,2);
            // Consolidate the 3 co-moving latch parts per side under one moving pivot (6 moving -> 2 pivots).
            var latchPivot=Make(Vector3.zero,Vector3.one,navy,moving:true,parent:leaf.Transform,pivot:true);
            bay.Add((latchPivot,Vector3.zero,side,1));
            Make(P(0,side*.213f,-.259f),P(.458f,.412f,.069f),0x21384d,parent:latchPivot.Transform);
            Make(P(0,side*.197f,-.313f),P(.321f,.32f,.057f),0xa7b8c9,parent:latchPivot.Transform);
            var latchLamp=Make(P(0,side*.196f,-.364f),P(.163f,.136f,.051f),amber,parent:latchPivot.Transform);
            bay.Add((latchLamp,Vector3.zero,side,3));
            for(int j=0;j<3;j++)Plate(.641f+.103f*j,.313f,.194f,.053f,.108f,.035f,amber,-29,4+j);
        }
        if(bay.Count!=14)throw new System.InvalidOperationException("Bay driver count");
    }
    void ReleaseDoor(float t){
        int k=Mathf.FloorToInt(30*t);
        if(k==bayFrame||bayFrame>=164)return;
        bayFrame=k;
        float unlock=Settle(t,3.995f,4.39f),slide=Settle(t,4.39f,5.408f);
        int lamps=t>=4.33f?4:Mathf.Clamp(1+Mathf.FloorToInt((t-3.864f)/.148f),0,3);
        foreach(var b in bay){
            if(b.driver==-1)
                b.part.Position=b.origin+P(0,b.side*Travel*slide,0);
            else if(b.driver==1)
                b.part.Position=b.origin+P(0,b.side*.21f*unlock,0);
            if(b.driver>=2){
                int level=b.driver>=4?b.driver-3:4;
                if(level>lastLamp && level<=lamps)b.part.Color=Tint(ice);
            }
        }
        lastLamp=lamps;
    }
}
