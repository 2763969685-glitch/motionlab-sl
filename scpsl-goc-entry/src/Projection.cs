using System.Collections.Generic;
using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using Light=LabApi.Features.Wrappers.LightSourceToy;
public sealed partial class GocLive {
    // Keep the original terrain and flight model on their existing network identities.
    Block chartRoot,locator;
    int mapCount,gilded;
    Light mapKey,mapRim;
    readonly List<(Block part,Color original,float order)> shell=
        new List<(Block,Color,float)>(256);
    static float Holo(float v)=>Settle(v,5.85f,7.82f)-Settle(v,9.86f,11.99f);
    void Projector(){
        if(parked.Count!=mapCount||mapCount<1||chartRoot.IsDestroyed)
            throw new System.InvalidOperationException("Missing chart for tracking pass");
        shell.Clear();gilded=0;
        for(int i=0;i<carry;i++){
            var part=(Block)items[i];
            if((int)part.Flags==0)continue;
            var local=part.Transform.position-ship;
            // Sweep from the nose along the swept leading edge and out to the tips.
            float weight=Mathf.Clamp01((10.65f-local.z+.7f*Mathf.Abs(local.x))/26.5f);
            shell.Add((part,part.Color,weight));
        }
        shell.Sort((a,b)=>a.order.CompareTo(b.order));
        locator=Make(ship,Vector3.one*.002f,navy,moving:true,pivot:true);
        for(int i=0;i<36;i++){
            var q=Spin(i*10);
            bool marker=i%6==0;
            Make(q*P(0,1,0),P(marker?.121f:.161f,marker?.036f:.017f,.014f),
                 marker?0xf6fdff:0x87e3fc,q,parent:locator.Transform);
            if(marker)Make(q*P(0,1.071f,0),P(.019f,.087f,.011f),amber,q,parent:locator.Transform);
        }
        mapKey=Lamp(ship+P(0,-2,0),0x54dfff,0,62);
        mapRim=Lamp(ship+P(-14,-1.6f,4),0x53beff,0,46);
        Note("Chart projection="+mapCount+" painted="+shell.Count);
    }
    void Paint(float t){
        if(t<6.27f)return;
        if(t<9.79f){
            // Mildly ease color batch on HUD Dispatch ticks while strictly keeping original 6.27-7.40 scan front.
            float front=Ease(t,6.27f,7.40f);
            int batch=t>7.4f?24:(hudOnCurrentTick?10:14);
            while(gilded<shell.Count && shell[gilded].order<=front && batch-->0){
                var b=shell[gilded++];float x=b.original.grayscale;
                b.part.Color=new Color(1.38f+2.9f*x,.252f+.77f*x,.041f+.176f*x,1);
            }
        }else{
            float threshold=1-Ease(t,9.79f,10.97f);
            int batch=t>=11.72f?shell.Count:(t>10.97f?24:(hudOnCurrentTick?10:14));
            while(gilded>0 && shell[gilded-1].order>=threshold && batch-->0){
                var b=shell[--gilded];b.part.Color=b.original;
            }
        }
    }
    void Projection(float t){
        if(t<5.75f)return;
        if(t<12.31f&&parked.Count>0){
            float k=Holo(t);
            float slide=Ease(t,5.95f,11.65f);
            float form=Settle(t,6.01f,7.51f);
            float away=Settle(t,9.84f,11.72f);
            chartRoot.Position=ship+P(-3+6*slide,-17+7.65f*k-29*away,18-28*slide);
            chartRoot.Scale=Vector3.one*(.002f+1.73f*form+.42f*slide+.34f*away);
            mapKey.Position=ship+P(-4+6*slide,-.94f,10-13*slide);
            mapKey.Intensity=830*k;
            mapRim.Intensity=550*k;
            Paint(t);
            float ring=Settle(t,6.03f,7.41f);
            float exit=Settle(t,10.09f,11.56f);
            locator.Position=ship+P(0,-3.17f-13*exit,1.65f);
            locator.Rotation=XY*Spin(-82+143*slide);
            locator.Scale=Vector3.one*(.002f+(17.53f+.34f*Mathf.Sin(5*t))*ring*(1-exit));
        }
        if(t>=12.31f&&parked.Count>0){
            Paint(12.32f);
            mapKey.Intensity=mapRim.Intensity=0;
            locator.Scale=Vector3.one*.002f;
            ArchiveTable();
            Note("Chart archived="+mapCount+" pending paint="+gilded);
        }
        if(t<13.76f || t>16.98f)return;
        // The same locator reacquires the lock and expands past the lens.
        var a=Settle(t,13.86f,14.81f);
        var b=Settle(t,14.48f,16.14f);
        var iris=Settle(t,16.12f,16.82f);
        locator.Position=ship+P(0,-.21f,-4.48f+.28f*b);
        locator.Rotation=Spin(30+83*a-53*b-46*iris);
        locator.Scale=Vector3.one*(.002f+a*(2.57f-2.13f*b+1.27f*iris));
    }
}
