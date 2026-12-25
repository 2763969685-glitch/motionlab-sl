using UnityEngine;
using System.Collections.Generic;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    // Each recessed leaf pivots into the bay and rolls against its sloping wall.
    // Register only the hinges, moving dogs and switchable lights for updates.
    readonly List<(Block part,Vector3 origin,int side,int driver)> bay=new List<(Block,Vector3,int,int)>(16);
    int bayFrame,lastLamp;
    bool latchFinalized;
    const float HubSize=.125f;
    void TailGate(){
        bay.Clear();bayFrame=-1;lastLamp=0;latchFinalized=false;
        for(int side=-1;side<=1;side+=2){
            // A hinge block is also the network parent. A uniform, power-of-two
            // scale preserves the diagonal braces without shear. Spawn it first.
            var mount=ship+P(side*1.722f,-.223f,-3.774f);
            var leaf=Make(mount-ship,Vector3.one*HubSize,0x849ab1,moving:true,parent:hullRoot.Transform);
            bay.Add((leaf,mount-ship,side,-1));
            void Panel(float x,float y,float z,float w,float h,float d,int col,float roll=0,int driver=0){
                var pos=ship+P(side*x,y,-3.774f-z);
                Vector3 relative=(pos-mount)/HubSize;
                bool latch=driver==1||driver==3;
                var b=Make(relative,P(w,h,d)/HubSize,col,Quaternion.Euler(0,0,roll*side),
                    moving:latch,parent:leaf.Transform);
                if(driver!=0)bay.Add((b,relative,side,driver));
            }
            // The diamond cuts both outside corners. Two thinner skins step
            // forward from the rubber seal, following the bevel of the throat.
            Panel(.547f,-.224f,0,1.087f,2.12f,.106f,0x101c2e);
            Panel(1.082f,-.225f,.009f,1.486f,1.486f,.105f,0x101c2e,45);
            Panel(.552f,-.228f,.068f,.971f,1.982f,.054f,0x405b75);
            Panel(1.013f,-.227f,.081f,1.347f,1.347f,.059f,0x46617a,45);
            Panel(.867f,-.21f,.122f,1.513f,.463f,.049f,0x10243a);
            Panel(.956f,-.21f,.154f,1.149f,.203f,.036f,0x14587c);
            Panel(1.071f,-.18f,.179f,.814f,.037f,.019f,ice);
            for(int sign=-1;sign<=1;sign+=2){
                Panel(.981f,-.224f+sign*.623f,.118f,.937f,.066f,.046f,0x87a3b8,-sign*38);
            }
            Panel(.069f,-.22f,.111f,.129f,1.998f,.063f,0x0b1829);
            Panel(.074f,-.221f,.157f,.029f,1.832f,.028f,amber,0,2);
            // Consolidate the 3 co-moving locking dogs per side under 1 moving pivot (6 moving -> 2 pivots).
            var latchPivot=Make(Vector3.zero,Vector3.one,navy,moving:true,parent:leaf.Transform,pivot:true);
            bay.Add((latchPivot,Vector3.zero,side,1));
            void LatchChild(float x,float y,float z,float w,float h,float d,int col,int drv=0){
                var pos=ship+P(side*x,y,-3.774f-z);
                var rel=(pos-mount)/HubSize;
                var b=Make(rel,P(w,h,d)/HubSize,col,Quaternion.identity,moving:false,parent:latchPivot.Transform);
                if(drv!=0)bay.Add((b,rel,side,drv));
            }
            LatchChild(.203f,-.21f,.196f,.388f,.406f,.064f,0x14273b);
            LatchChild(.179f,-.21f,.235f,.319f,.209f,.036f,0x8296a9);
            LatchChild(.174f,-.21f,.259f,.167f,.069f,.019f,amber,3);
            for(int j=0;j<3;j++)Panel(.295f+.161f*j,-.921f,.134f,.079f,.127f,.031f,amber,-29,4+j);
        }
        if(bay.Count!=14)throw new System.InvalidOperationException("Bay driver count");
    }
    void ReleaseDoor(float t){
        int k=Mathf.FloorToInt(30*t);
        if(k==bayFrame||bayFrame>=164)return;
        bayFrame=k;
        float unlock=Settle(t,3.995f,4.39f),swing=Settle(t,4.355f,5.408f);
        float unseat=Settle(t,4.302f,4.557f);
        int lamps=t>=4.33f?4:Mathf.Clamp(1+Mathf.FloorToInt((t-3.864f)/.148f),0,3);
        foreach(var b in bay){
            if(b.driver==-1){
                b.part.Position=b.origin+P(b.side*.124f*(unseat-swing),-.32f*swing*(1-swing),.404f*swing);
                b.part.Rotation=Quaternion.Euler(0,0,-b.side*35*swing*swing)*
                                Quaternion.Euler(0,b.side*94*swing,0);
            }else if(b.driver==1 && (t<4.49f || !latchFinalized)){
                b.part.Position=b.origin+P(b.side*.301f*unlock/HubSize,0,0);
            }
            if(b.driver>=2){
                int level=b.driver>=4?b.driver-3:4;
                if(level>lastLamp && level<=lamps)b.part.Color=Tint(ice);
            }
        }
        if(t>=4.49f)latchFinalized=true;
        lastLamp=lamps;
    }
}
