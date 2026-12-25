using System.Collections.Generic;
using UnityEngine;
using Block=LabApi.Features.Wrappers.PrimitiveObjectToy;
using Light=LabApi.Features.Wrappers.LightSourceToy;
internal sealed partial class Briefing {
    // Keep the original terrain and flight model on their existing network identities.
    Block chartRoot,locator;
    int mapCount,gilded;
    Light mapKey,mapRim;
    readonly List<(Block part,Color original,float order)> shell=
        new List<(Block,Color,float)>(384);
    static float Holo(float v)=>Settle(v,5.85f,7.82f)-Settle(v,9.86f,11.99f);
    void Projector(){
        if(parked.Count!=mapCount||mapCount<1||chartRoot.IsDestroyed)
            throw new System.InvalidOperationException("Missing chart for tracking pass");
        shell.Clear();gilded=0;
        foreach(var part in skin){
            // Glass and nose facets use scaled parent frames with local zero
            // vertices. Evaluate all surfaces in the same runway coordinates.
            var local=part.Transform.position-ship;
            // Sweep from the nose along the swept leading edge and out to the tips.
            float weight=Mathf.Clamp01((10.65f-local.z+.7f*Mathf.Abs(local.x))/26.5f);
            shell.Add((part,part.Color,weight));
        }
        shell.Sort((a,b)=>a.order.CompareTo(b.order));
        // Keep the exact nose-to-tail order. Index pacing spreads the dense
        // wing-root cluster across multiple packets on both colour sweeps.
        for(int i=0;i<shell.Count;i++){
            var b=shell[i];shell[i]=(b.part,b.original,(i+.5f)/shell.Count);
        }
        Note("Chart projection="+mapCount+" painted="+shell.Count);
    }
    void BuildLocator(){
        locator=Make(ship,Vector3.one*.002f,navy,moving:true,pivot:true);
        for(int i=0;i<12;i++){
            var q=Spin(i*30);
            bool marker=i%3==0;
            Make(q*P(0,1,0),P(marker?.32f:.446f,marker?.036f:.017f,.014f),
                 marker?0xf6fdff:0x87e3fc,q,parent:locator.Transform);
            if(marker)Make(q*P(0,1.071f,0),P(.019f,.087f,.011f),amber,q,parent:locator.Transform);
        }
        mapKey=Lamp(ship+P(0,-2,0),0x54dfff,0,62);
        mapRim=Lamp(ship+P(-14,-1.6f,4),0x53beff,0,46);
    }
    void Paint(float t){
        // Two ramps leave space for the last moving corridor and the
        // returning lights. Keep the centre of the orbital shot fully gold.
        if(t<5.88f)return;
        if(t<9.55f){
            float front=.30f*Mathf.InverseLerp(5.88f,6.58f,t)
                       +.70f*Mathf.InverseLerp(6.58f,7.88f,t);
            int before=gilded, batch=t>7.9f?10:7;
            while(gilded<shell.Count && shell[gilded].order<=front && batch-->0){
                var b=shell[gilded++];
                float x=Mathf.Clamp01((b.original.grayscale-.046f)*2.12f);
                b.part.Color=new Color(.19f+2.32f*x,.044f+.769f*x,.010f+.127f*x,1);
            }
            if(before<gilded && gilded==shell.Count)Note($"GOLD at={t:F3} covered={gilded}/{shell.Count}");
        }else{
            float threshold=1-.59f*Mathf.InverseLerp(9.55f,10.66f,t)
                             -.41f*Mathf.InverseLerp(10.66f,11.93f,t);
            int batch=t>=12.18f?shell.Count:t>11.82f?10:7;
            while(gilded>0 && shell[gilded-1].order>=threshold && batch-->0){
                var b=shell[--gilded];b.part.Color=b.original;
            }
        }
    }
    void Projection(float t){
        if(t<5.96f){Paint(t);return;}
        if(t<12.31f&&parked.Count>0){
            float k=Holo(t);
            float slide=Ease(t,5.95f,11.65f);
            float form=Settle(t,6.01f,7.51f);
            float away=Settle(t,9.84f,11.72f);
            chartRoot.Position=ship+P(-3+6*slide,-17+7.65f*k-29*away,18-28*slide);
            chartRoot.Scale=Vector3.one*(.002f+1.49f*form+.42f*slide+.34f*away);
            mapKey.Position=ship+P(-4+6*slide,-.94f,10-13*slide);
            mapKey.Intensity=955*k;
            mapRim.Intensity=682*k;
            Paint(t);
            float ring=Settle(t,6.03f,7.41f);
            float exit=Settle(t,10.09f,11.56f);
            locator.Position=ship+P(0,-3.17f-13*exit,1.65f);
            locator.Rotation=XY*Spin(-82+143*slide);
            locator.Scale=Vector3.one*(.002f+(17.61f)*ring*(1-exit));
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
