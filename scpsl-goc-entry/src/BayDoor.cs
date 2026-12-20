using UnityEngine;
using System.Collections.Generic;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
public sealed partial class GocLive {
    // View from aft, along +Z. The latch withdraws before the two heavy leaves travel.
    // The inset slides behind the engine fairings and stays above the ramp floor.
    readonly List<(Block part,Vector3 origin,int side,int driver)> bay=new List<(Block,Vector3,int,int)>(44);
    int bayFrame,lastLamp;
    const float HubSize=.125f;
    void TailGate(){
        bay.Clear();bayFrame=-1;lastLamp=0;
        for(int side=-1;side<=1;side+=2){
            // A hinge block is also the network parent. A uniform, power-of-two
            // scale preserves the diagonal braces without shear. Spawn it first.
            var mount=ship+P(side*1.399f,-.062f,-4.333f);
            var leaf=Make(mount,Vector3.one*HubSize,0x849ab1,moving:stage==1);
            bay.Add((leaf,mount,side,-1));
            void Panel(float x,float y,float z,float w,float h,float d,int col,float roll=0,int driver=0){
                var pos=ship+P(side*x,y,-4.19f-z);
                Vector3 relative=(pos-mount)/HubSize;
                bool latch=driver==1||driver==3;
                var b=Make(relative,P(w,h,d)/HubSize,col,Quaternion.Euler(0,0,roll*side),
                    moving:stage==1&&latch,parent:leaf.Transform);
                if(driver!=0)bay.Add((b,relative,side,driver));
            }
            // Load-bearing panel, gasket, stepped steel skins and inset inspection port.
            Panel(.768f,-.09f,0,1.533f,2.104f,.107f,0x101c2e);
            Panel(.79f,-.085f,.072f,1.399f,2.000f,.044f,0x4d637a);
            Panel(.797f,-.269f,.101f,1.245f,1.372f,.034f,0x243b53);
            Panel(.805f,.596f,.111f,1.177f,.388f,.062f,0x0a1829);
            Panel(.805f,.594f,.15f,1.022f,.238f,.029f,0x14587c);
            Panel(.804f,.664f,.17f,.945f,.022f,.013f,ice);
            Panel(.805f,.592f,.177f,.06f,.298f,.021f,0x617991);
            // Diagonal reinforcing members and satin metal edges.
            for(int sign=-1;sign<=1;sign+=2){
                Panel(.82f,-.28f+sign*.308f,.142f,1.209f,.114f,.046f,0x6f899e,sign*30);
                Panel(.82f,-.28f+sign*.382f,.138f,1.17f,.023f,.034f,0x9abacf,sign*30);
            }
            Panel(.094f,-.078f,.111f,.112f,2.05f,.048f,0x0b1420);
            Panel(.071f,-.083f,.159f,.026f,1.842f,.036f,amber,0,2);

            // Twin locking dogs with chamfered backplates.
            Panel(.207f,-.269f,.176f,.401f,.376f,.074f,0x14273b,0,1);
            Panel(.172f,-.269f,.222f,.307f,.181f,.027f,0x8296a9,0,1);
            Panel(.166f,-.265f,.239f,.152f,.060f,.014f,amber,0,3);
            Panel(.803f,-.869f,.139f,1.09f,.132f,.041f,0x0d2138);
            for(int j=0;j<4;j++)Panel(.437f+.245f*j,-.865f,.169f,.144f,.097f,.023f,amber,-24,4+j);
        }
        if(bay.Count!=18)throw new System.InvalidOperationException("Bay part count");
    }
    void ReleaseDoor(float t){
        int k=Mathf.FloorToInt(30*t);
        if(k==bayFrame||bayFrame>=164)return;
        bayFrame=k;
        float unlock=Settle(t,3.995f,4.39f),slide=Settle(t,4.355f,5.408f);
        int lamps=t>=4.33f?5:Mathf.Clamp(1+Mathf.FloorToInt((t-3.864f)/.113f),0,4);
        foreach(var b in bay){
            if(b.driver==-1){
                b.part.Position=b.origin+P(b.side*1.574f*slide,0,.106f*unlock);
            }else if((b.driver==1||b.driver==3) && t<4.49f){
                b.part.Position=b.origin+P(b.side*.301f*unlock/HubSize,0,0);
            }
            if(b.driver>=2){
                int level=b.driver>=4?b.driver-3:5;
                if(level>lastLamp && level<=lamps)b.part.Color=Tint(ice);
            }
        }
        lastLamp=lamps;
    }
}
