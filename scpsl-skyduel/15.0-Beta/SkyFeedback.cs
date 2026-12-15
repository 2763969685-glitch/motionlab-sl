using UnityEngine;

namespace SkyDuel;

internal sealed partial class Sky
{
    private const int TravelFrames=8, RippleFrames=20, EdgeFrames=24;
    private Kit pointer=null!,edges=null!,shards=null!,slipstream=null!;
    private bool pointing;
    private float turnSide=1;

    // Four reusable groups (5 + 5 + 9 + 7 network objects including roots).
    private void BuildFeedback()
    {
        pointer=Add(false,0);
        for(int s=-1;s<=1;s+=2)
            pointer.Beam(Pt(-.049f,s*.043f,0),Pt(.022f,0,0),.009f,.016f,opponent);
        for(int s=-1;s<=1;s+=2)
            pointer.Beam(Pt(-.056f,s*.047f,.014f),Pt(.036f,0,.014f),.01f,.033f,"112F49");

        edges=Add(false,0);
        for(int s=-1;s<=1;s+=2)
            for(int t=-1;t<=1;t+=2)
                edges.Beam(Pt(.91f*s,.027f*t,0),Pt(.84f*s,.195f*t,0),.012f,.024f,Impact);

        shards=Add(false,0);
        for(int s=-1;s<=1;s+=2)
            for(int t=-1;t<=1;t+=2)
            {
                shards.Beam(Pt(s*.36f,t*.36f,0),Pt(s*.80f,t*.80f,0),.06f,.135f,"F8FFF1");
                shards.Beam(Pt(s*.98f,t*1.22f,0),Pt(s*1.15f,t*1.44f,0),.055f,.10f,Ready);
            }

        // Straight, parallel filaments converge in perspective. Keep all six
        // on one transform so neither cockpit needs a particle emitter.
        slipstream=Add(false,40);
        for(int s=-1;s<=1;s+=2)
        {
            slipstream.Box(Pt(3.04f*s,.69f,.07f),Pt(.009f,.009f,1.12f),"F2FCFF");
            slipstream.Box(Pt(3.21f*s,.84f,-.23f),Pt(.007f,.007f,.55f),accent);
            slipstream.Box(Pt(3.03f*s,-.96f,.1f),Pt(.01f,.01f,.83f),"E2F7FF");
        }
    }

    private void ShowSlipstream(Vector3 eye,Quaternion camera,Pilot p,int tailFrames)
    {
        bool burst=p.Mode==Move.Burst;
        float remaining=(float)p.PowerTime-tailFrames/(float)Match.Hz;
        if((!burst && p.Mode!=Move.Curve) || remaining<=0)
        {
            slipstream.Visible(false);
            return;
        }
        // A roll sweeps the streaks once. A tight curve instead pulls the
        // shorter streaks across the outside of the bank. Leave the pointer
        // and damage notches clear, including at maximum stroke length.
        float bank=(float)p.Bank/65f;
        float lean=burst?15*Mathf.Sin((float)(p.Roll-p.Bank)*Mathf.Deg2Rad):bank*21;
        float envelope=Mathf.Clamp01(Mathf.Min((1.8f-remaining)*5,remaining*3));
        float length=burst?1.36f:.48f+.26f*Mathf.Abs(bank);
        var rotation=camera*Quaternion.AngleAxis(lean,Vector3.forward);
        slipstream.Set(eye+rotation*Pt(burst?0:bank*.26f,0,3.55f+.42f*envelope),rotation);
        slipstream.Scale(Pt(1,1,.025f+envelope*length));
        slipstream.Visible(true);
    }

    // SL supplies the view orientation, but individual client FOVs can differ.
    // Keep the cue within an inner ellipse with hysteresis at its boundary.
    private void PointToRival(Vector3 eye,Quaternion camera,Vector3 normal,string color)
    {
        Vector3 local=Quaternion.Inverse(camera)*normal;
        float x=local.x,y=local.y;
        if(local.z<.5f)
        {
            // Beyond 60 degrees, blend toward the actual yaw and pitch
            // changes. A projection alone can point up for a lower rival
            // behind the pilot, or vanish entirely at the rear pole.
            Vector3 forward=camera*Vector3.forward;
            float behind=-(forward.x*normal.x+forward.z*normal.z);
            float blend=Mathf.Clamp01(1-2*local.z);
            y=Mathf.Lerp(y,normal.y-forward.y,blend);
            if(behind>0)
            {
                if(Mathf.Abs(x)>.04f) turnSide=Mathf.Sign(x);
                x=turnSide*(Mathf.Abs(x)+behind*blend);
            }
            if(x*x+y*y<.001f) x=turnSide;
        }
        const float width=.48f,height=.265f,depth=1.6f;
        float r=Mathf.Sqrt(x*x/(width*width)+y*y/(height*height));
        pointing=local.z<.5f || r>local.z*(pointing?1.15f:1.29f);
        if(pointing)
        {
            float angle=Mathf.Atan2(y,x)*Mathf.Rad2Deg;
            var position=eye+camera*Pt(depth*x/r,depth*y/r,depth);
            pointer.Set(position,camera*Quaternion.AngleAxis(angle,Vector3.forward));
            pointer.Tint(color,0,2);
        }
        pointer.Visible(pointing);
    }

    // Only the exterior model or cockpit moves. The camera, steering and
    // reticle always retain their real orientations.
    private float Incoming(Vector3 eye,Quaternion camera,int age,bool hit)
    {
        if(age>=EdgeFrames)
        {
            edges.Visible(false);
            return 0;
        }
        float t=age/(float)EdgeFrames;
        edges.Set(eye+camera*Vector3.forward*1.6f,camera);
        edges.Scale(Pt(.94f+.19f*t,1-t*t,1));
        edges.Tint(hit?(age<10?Impact:"FFA26F"):Evade);
        edges.Visible(true);
        return hit?(1-t)*(1-t)*Mathf.Cos(t*Mathf.PI*2):0;
    }

    // The resolved frame drives every phase, including skipped render ticks.
    // A dodged pulse contracts in violet without a hit cross or shield ripple.
    private void Outgoing(Vector3 eye,Vector3 normal,float distance,Quaternion billboard,int age,bool hit)
    {
        int contact=age-TravelFrames;
        bool wave=contact<(hit?RippleFrames:10);
        bool burst=hit && contact>=0 && contact<14;
        if(wave)
        {
            float travel=Mathf.Clamp01(age/(float)TravelFrames);
            float t=Mathf.Clamp01(contact/(float)RippleFrames);
            float radius=Mathf.Lerp(.31f,2.20f*Horizon,travel);
            radius*=hit?1+1.52f*t*(2-t):1-1.65f*t;
            ring.Set(eye+normal*Mathf.Lerp(3.4f,distance-.35f,travel),billboard);
            ring.Scale(Vector3.one*radius);
            ring.Tint(contact<0?accent:hit?Ready:Evade);
        }
        ring.Visible(wave);
        if(burst)
        {
            float t=contact/14f;
            // Put the cross just in front of the model. Bound its angular
            // size so a close pass never fills the screen with fragments.
            float depth=distance-2.1f;
            float scale=Mathf.Min(depth*.071f,1.25f)*(.71f+.64f*t*(2-t));
            shards.Set(eye+normal*depth,billboard);
            shards.Scale(Vector3.one*scale);
        }
        shards.Visible(burst);
    }
}
