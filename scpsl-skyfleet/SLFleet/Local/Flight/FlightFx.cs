using System;
using RainControl;
using UnityEngine;
namespace SkyDuel;

// A camera-relative stage for unmodified clients. The projected world moves
// away from the eye as a unit. The screen-space air fragments stay at the eye.
internal sealed class FlightFx:IDisposable {
    Kit target,pointer,flanks,flame,motes,shear,spray,wake,pulse,launch,impact,inbound;
    static readonly Vector3[] Tips={
        new(6.05f,1.05f,4.36f),new(5.25f,1.36f,-2.54f),new(6.1f,.02f,1.46f),new(6.5f,1.66f,1.63f),
        new(7.5f,1.29f,.77f),new(4.46f,.68f,4.09f),new(6.53f,.08f,.78f),new(5.88f,-.04f,1.5f)
    };
    internal static Vector3 ChaseOffset(Pilot p,Quaternion r)=>r*new Vector3(0,-.405f,2.12f)*(float)p.Pull;
    internal static Vector3 Hull(Vector3 origin,Quaternion r)=>origin+r*new Vector3(0,-.94f,4.28f);
    internal FlightFx(Vector3 at,SeatStream stream,int model,Kit plane){
        Kit Rig(byte smooth=55)=>new Kit(at,false,smooth,stream,grouped:true);
        // The hull is turned around and scaled to fit the chase view. Mount
        // fixed offsets once, then only length/colour can dirty an attachment.
        Kit Mount(Vector3 offset){
            var flip=Quaternion.Euler(0,180,0);
            var local=flip*offset/AirSpace.PlaneScale;
            var kit=new Kit(local,false,0,stream,parent:plane,grouped:true);
            kit.Set(local,flip);
            return kit;
        }
        try{
            var ports=Airframe.Nozzles(model);
            var tip=Tips[model]*AirSpace.PlaneScale;
            target=Rig(0);pointer=Rig(0);BuildLock();
            flanks=Mount(Vector3.zero);
            flame=Mount(new Vector3(0,ports[0].y,-ports[0].z)*AirSpace.PlaneScale);
            wake=Mount(new Vector3(0,tip.y,-tip.z));
            motes=Rig(42);shear=Rig(42);spray=Rig(42);
            pulse=Rig(28);launch=Mount(Vector3.forward*.46f);impact=Rig(32);inbound=Rig(30);
            bool ice=model>=4;
            foreach(int d in new[]{-1,1}){
                foreach(int y in new[]{-1,1}){
                    flanks.Beam(new Vector3(d*1.12f,0,0),new Vector3(d*.99f,y*.26f,0),.028f,.028f,"A4EEFF");
                }
                // A broken, tapering ribbon on each wing, moving with the roll.
                var a=new Vector3(d*tip.x,0,0);
                var b=a+new Vector3(d*.048f,.04f,-.59f);
                var c=a+new Vector3(d*.165f,.08f,-1.43f);
                wake.Beam(a,b,.026f,.019f,"EBFCFF");
                wake.Beam(b,c,.017f,.013f,"91DCEE");
                wake.Beam(c+new Vector3(d*.022f,0,-.14f),c+new Vector3(d*.066f,.02f,-.56f),.009f,.009f,"D1EFF8");

                // Split pulse, white central filaments and coloured trailing sparks.
                float x=d*.62f;
                launch.Oval(new Vector3(x,0,.04f),new Vector3(.21f,.17f,.125f),"F3FFFF",Quaternion.Euler(90,0,0));
                launch.Box(new Vector3(x,0,0),new Vector3(.62f,.021f,.035f),"98F6FF",new Vector3(0,0,18*d));
                launch.Box(new Vector3(x,0,0),new Vector3(.023f,.31f,.027f),"E0FEFF",new Vector3(0,0,18*d));
                pulse.Box(new Vector3(x,0,0),new Vector3(.115f,.115f,.56f),"E8FFFF",new Vector3(0,0,45));
                pulse.Box(new Vector3(x,0,-1.18f),new Vector3(.064f,.054f,2.46f),"E6FFFF");
                pulse.Box(new Vector3(x,.051f,-1.64f),new Vector3(.041f,.035f,3.18f),"4CCAFF");
                inbound.Box(new Vector3(d*.052f,0,-.87f),new Vector3(.043f,.046f,1.78f),"FFB36B");
            }
            inbound.Box(Vector3.zero,new Vector3(.115f,.115f,.54f),"FFF2C6",new Vector3(0,0,45));
            for(int k=0;k<shards;k++){
                float a=k*137.51f;
                var q=Quaternion.Euler(0,0,a);
                impact.Plate(q*new Vector3(0,.43f+k%5*.19f,(k%3-1)*.25f),
                    new Vector3(.044f+k%2*.028f,.35f+(k*7%6)*.13f,.046f),"A6FFE2",q);
            }
            impact.Box(Vector3.zero,new Vector3(1.32f,.05f,.07f),"F1FFFF",new Vector3(0,0,11));
            impact.Oval(Vector3.zero,new Vector3(.39f,.105f,.39f),"FFFFFF",Quaternion.Euler(90,0,0));
            float width=(model==4||model==6)?.213f:model==2?.18f:.145f;
            foreach(var port in ports){
                float x=-port.x*AirSpace.PlaneScale;
                flame.Ball(new Vector3(x,0,-.097f),new Vector3(width,width,.29f),ice?"F0FEFF":"FFF7CC");
                flame.Ball(new Vector3(x,0,-.303f),new Vector3(width*.86f,width*.86f,.41f),ice?"68F3FF":"FFD16A");
                flame.Ball(new Vector3(x,0,-.575f),new Vector3(width*.52f,width*.52f,.51f),ice?"209FFF":"FF8829");
                flame.Box(new Vector3(x,0,-.803f),new Vector3(width*.155f,width*.155f,.39f),ice?"89DBFF":"FFB245",new Vector3(0,0,45));
            }
            BuildAir();
        }catch{Dispose();throw;}
    }
    void BuildAir(){
        // Perspective projects short strokes parallel to local Z into diagonal
        // slashes. Leave the central view and the text columns mostly clear.
        for(int i=0;i<4;i++){
            int x=i%2==0?-1:1,y=i<2?-1:1;
            motes.Box(new Vector3(x*(2.21f+.12f*i),y*1.25f,i%2*.16f),new Vector3(.008f,.01f,.18f),"DBF8FF");
            motes.Box(new Vector3(x*2.54f,y*(.98f+.06f*i),-.08f),new Vector3(.007f,.009f,.105f),"9AC7DC");
        }
        void Rip(Kit kit,float x,float y,float z,float length,bool split){
            var a=new Vector3(x,y,z);
            var b=a+new Vector3(.024f,-.015f,-length*.47f);
            var c=a+new Vector3(-.012f,.008f,-length);
            if(!split){kit.Beam(a,c,.011f,.012f,"C3EEFC");return;}
            kit.Beam(a,b,.009f,.011f,"97D9ED");
            kit.Beam(b,c,.013f,.013f,"E5FBFF");
            kit.Beam(b+new Vector3(.043f,.019f,-.05f),c+new Vector3(.079f,.031f,-.19f),.007f,.008f,"A7D8EA");
        }
        Rip(shear,-2.16f,1.25f,.02f,1.53f,true);
        Rip(shear,2.34f,.36f,.28f,1.85f,true);
        Rip(shear,-2.47f,-.74f,-.24f,1.31f,false);
        Rip(shear,1.48f,-1.24f,.1f,1.44f,false);
        Rip(shear,.82f,1.47f,.32f,1.35f,false);
        Rip(spray,2.11f,1.09f,.13f,1.62f,true);
        Rip(spray,-2.18f,.28f,-.13f,1.84f,true);
        Rip(spray,2.56f,-.86f,.34f,1.42f,false);
        Rip(spray,-1.63f,-1.25f,.26f,1.55f,true);
        Rip(spray,-.67f,1.48f,-.12f,1.32f,false);
    }
    const int shards=8;
    const string Amber="FFAE32",Acquiring="4CE4FF",Ready="42FF84",Shadow="102536";
    bool pointing;
    float turnSide=1;
    void BuildLock(){
        // One moving root for all four corners and the five charge indicators.
        // The dark layer extends past both edges on a bright sky.
        for(int layer=0;layer<2;layer++){
            float z=.055f*layer,w=.084f+.075f*layer;
            string ink=layer==0?Amber:Shadow;
            for(int x=-1;x<=1;x+=2){
                for(int y=-1;y<=1;y+=2){
                    target.Box(new Vector3(x*.79f,y*.61f,z),new Vector3(.34f+w,w,.034f),ink);
                    target.Box(new Vector3(x*.96f,y*.485f,z),new Vector3(w,.25f+w,.034f),ink);
                }
                pointer.Box(new Vector3(0,x*.031f,z*.48f),new Vector3(.107f+.022f*layer,.024f+.022f*layer,.014f),
                    ink,new Vector3(0,0,-x*40));
            }
        }
        for(int x=-2;x<=2;x++)
            target.Box(new Vector3(x*.224f,-.8f,0),new Vector3(.184f,.077f,.034f),"425D6E");
        target.Box(new Vector3(0,-.8f,.055f),new Vector3(1.18f,.15f,.034f),Shadow);
    }
    void DrawLock(Pilot p,Vector3 eye,Quaternion camera,Vector3 point,bool seen){
        if(!seen||(point-eye).sqrMagnitude<.001f){
            target.Visible(false);pointer.Visible(false);pointing=false;return;
        }
        var relative=point-eye;
        var v=Quaternion.Inverse(camera)*relative;
        string ink=p.Charged?Ready:p.Tracking?Acquiring:Amber;
        // At a fixed depth, a distant mark stays legible without changing its
        // screen centre. Scale up for nearby planes to keep the wings clear.
        bool inFront=v.z>0&&Mathf.Abs(v.x)<v.z*1.45f&&Mathf.Abs(v.y)<v.z*1.06f;
        target.Visible(inFront);
        if(inFront){
            const float depth=2.55f;
            target.Set(eye+relative*(depth/v.z),camera);
            // Keep the centre exact. Quantise the border size only.
            target.Scale(Vector3.one*(Mathf.Round(depth*Mathf.Max(.069f,1.12f/v.z)*160)/160));
            target.Tint(ink,0,8);
            int lit=p.Charged?5:Math.Min(4,(int)(p.Progress*5));
            target.Tint(p.Charged?Ready:Acquiring,16,lit);
            target.Tint("425D6E",16+lit,5-lit);
        }
        // Keep the cue inside a conservative field of view. At the rear pole
        // hold the last turning side instead of flickering between directions.
        var local=v.normalized;
        float x=local.x,y=local.y;
        if(local.z<.5f){
            var forward=camera*Vector3.forward;
            var normal=relative.normalized;
            float rear=-(forward.x*normal.x+forward.z*normal.z);
            float t=Mathf.Clamp01(1-2*local.z);
            y=Mathf.Lerp(y,normal.y-forward.y,t);
            if(rear>0){
                if(Mathf.Abs(x)>.04f)turnSide=Mathf.Sign(x);
                x=turnSide*(Mathf.Abs(x)+rear*t);
            }
            if(x*x+y*y<.001f)x=turnSide;
        }
        const float width=.62f,height=.39f;
        float radius=Mathf.Sqrt(x*x/(width*width)+y*y/(height*height));
        pointing=local.z<.5f||radius>local.z*(pointing?1.14f:1.28f);
        pointer.Visible(pointing);
        if(pointing){
            pointer.Set(eye+camera*new Vector3(x/radius,y/radius,1)*1.72f,
                camera*Quaternion.AngleAxis(Mathf.Atan2(y,x)*Mathf.Rad2Deg,Vector3.forward));
            pointer.Tint(ink,0,2);
        }
    }
    internal void Draw(WingGame g,int i,Vector3 eye,Vector3 hull,Quaternion r,Vector3 point,bool seen,bool down,Quaternion q){
        var p=g.Jets[i];
        DrawLock(p,eye,q,point,seen);
        float time=g.Frame/60f,pull=(float)p.Pull;
        flame.Visible(!down);motes.Visible(!down);
        if(!down){
            float length=Mathf.Clamp(.53f+((float)p.Speed-91)*.007f,.26f,.58f)+1.58f*pull;
            // A few discrete nozzle lengths avoid resending imperceptible jitter.
            float extent=length*(1+.049f*Mathf.Sin(time*31)+.021f*Mathf.Sin(time*17));
            flame.Scale(new Vector3(1,1,Mathf.Round(extent*24)/24)/AirSpace.PlaneScale);
            motes.Set(eye+q*Vector3.forward*(3.57f-1.09f*Mathf.Repeat(time*.83f,1)),q);
        }
        bool fast=!down&&pull>.055f;
        shear.Visible(fast);spray.Visible(fast);wake.Visible(fast);
        if(fast){
            // Offset the two passes so that individual tears leave the edges
            // at different times. Integrate phase using current speed.
            var axis=q*Vector3.forward;
            float t=(float)p.AirPhase;
            shear.Set(eye+axis*(4.52f-2.52f*Mathf.Repeat(t,1)),q);
            spray.Set(eye+axis*(4.52f-2.52f*Mathf.Repeat(t+.51f,1)),q);
            var size=new Vector3(1,1,.31f+pull*.86f);
            shear.Scale(size);spray.Scale(size);
            wake.Scale(new Vector3(1,1,.32f+pull*.91f)/AirSpace.PlaneScale);
        }
        Pulse(g,i,eye,hull+r*Vector3.forward*.46f,r);
        int lost=g.LastLost[i],heal=g.Healed[i],dodge=g.LastEvade[i],skill=g.LastSkill[i];
        int ev=Math.Max(Math.Max(lost,heal),Math.Max(dodge,skill));
        float fade=(g.Frame-ev)/36f;
        bool active=!down&&(fade<1||g.Guarded(i));
        flanks.Visible(active);
        if(active){
            flanks.Scale(Vector3.one*(fade>=1?1.27f:1.09f+fade*.56f)/AirSpace.PlaneScale);
            flanks.Tint(fade>=1?"A3DFFF":ev==lost?"FFAC83":ev==heal?"8DF3C9":ev==dodge?"F3FAFF":"80DCFF");
        }
    }
    void Pulse(WingGame g,int i,Vector3 eye,Vector3 from,Quaternion r){
        var p=g.Jets[i];
        int age=g.Frame-p.PulseFrame;
        const int flight=16;
        // Retain the contact snapshot across a focus switch or elimination.
        bool recent=g.PulseTarget[i]>=0&&age>=0&&age<flight+24;
        launch.Visible(recent&&age<8);
        pulse.Visible(recent&&age<flight);
        impact.Visible(recent&&age>=flight);
        if(recent){
            Vector3 to=eye+AirSpace.Project(g.PulseTo[i]-g.PulseFrom[i],p.Pull);
            if(age<8){
                float flash=1.35f-age*.14f;
                launch.Scale(new Vector3(1,flash,flash)/AirSpace.PlaneScale);
            }
            if(age<flight){
                float u=(age+1)/(float)flight;
                var delta=to-from;
                pulse.Set(Vector3.Lerp(from,to,u),Quaternion.LookRotation(delta,r*Vector3.up));
                pulse.Scale(new Vector3(1-.86f*u,1,Mathf.Min(1.36f,delta.magnitude*u*.3f)));
            }else{
                float t=(age-flight)/24f;
                impact.Set(to,((to-eye).sqrMagnitude>.0001f?Quaternion.LookRotation(to-eye):Quaternion.identity)*Quaternion.Euler(0,0,16*t));
                impact.Scale(Vector3.one*(.4f+1.21f*Mathf.Sqrt(t)));
                impact.Tint(p.PulseHit?"97FFE5":"FFD08A",0,shards);
            }
        }
        int last=-1;
        for(int j=0;j<g.Size;j++)if(g.PulseTarget[j]==i&&g.Frame-g.Jets[j].PulseFrame<flight
            &&(last<0||g.Jets[j].PulseFrame>g.Jets[last].PulseFrame))last=j;
        inbound.Visible(last>=0);
        if(last>=0){
            var source=eye+AirSpace.Project(g.PulseFrom[last]-g.PulseTo[last],p.Pull);
            inbound.Set(Vector3.Lerp(source,from,(g.Frame-g.Jets[last].PulseFrame+1)/(float)flight),Quaternion.LookRotation(from-source));
        }
    }
    public void Dispose(){
        target?.Dispose();pointer?.Dispose();flanks?.Dispose();flame?.Dispose();motes?.Dispose();shear?.Dispose();spray?.Dispose();wake?.Dispose();
        pulse?.Dispose();launch?.Dispose();impact?.Dispose();inbound?.Dispose();
    }
}
