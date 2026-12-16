using System;
using RainControl;
using UnityEngine;

namespace SkyDuel;

// The weather is simulated once per match. Two private roots give the
// funnel and the cloud deck different angular speeds, with no moving parts.
internal sealed class VortexRig : IDisposable {
    readonly Kit stormFunnel,stormCloud;
    static float Radius(float t)=>.34f+1.35f*t+1.32f*t*t*t+1.8f*Mathf.Pow(t,8);
    static Vector3 Axis(float t){
        float w=.56f*(1-t);
        return new Vector3(w*Mathf.Sin(t*6+.9f),t*17.6f-8.8f,w*Mathf.Cos(t*6+.9f));
    }
    static Vector3 Strip(float t){
        float a=t*14.5f,r=Radius(t)*1.10f+.27f;
        return Axis(t)+new Vector3(Mathf.Sin(a)*r,0,Mathf.Cos(a)*r);
    }
    internal VortexRig(Vector3 eye,SeatStream stream){
        try{
            // Yaw commutes with the deck's equal X/Z scales. Send the common
            // translation and size once, plus just the funnel's local spin.
            stormCloud=new Kit(eye,false,118,stream,grouped:true);
            stormFunnel=new Kit(Vector3.zero,false,103,stream,parent:stormCloud,grouped:true);
            // Continuous curved spine. Each tilted lobe overlaps its neighbours,
            // with a broad rotating wall cloud and a narrow tail of spray.
            for(int i=0;i<=7;i++){
                float t=i/7f,a=5.8f*t+.9f,w=Radius(t)*2;
                stormFunnel.Ball(Axis(t),new Vector3(w,4.86f+.5f*t,w*.96f),
                    i%2==0?"395973":"416580",new Vector3(0,a*Mathf.Rad2Deg,-6));
            }
            for(int i=0;i<17;i++){
                float t=i/17f;
                stormFunnel.Beam(Strip(t),Strip((i+1)/17f),.10f+.27f*t,.13f+.2f*t,i%5==2?"CBF2F8":"8FBFD6");
            }
            stormCloud.Ball(new Vector3(0,9.2f,0),new Vector3(11.6f,2.3f,10.4f),"293F58");
            for(int i=0;i<6;i++){
                float a=i*Mathf.PI/3;
                var v=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                stormCloud.Ball(v*(4.4f+i%2)+Vector3.up*(9.18f+i%2*.38f),
                    new Vector3(6.6f,2.1f,3.35f),i%2==0?"496881":"5B7D97",new Vector3(5,a*Mathf.Rad2Deg,-7));
                stormCloud.Box(v*(1.9f+i%3*.86f)+Vector3.up*(i*2.38f-8.4f),
                    new Vector3(.84f+i*.17f,.095f,.14f),i%2==0?"A5D2DF":"7394AF",new Vector3(0,a*Mathf.Rad2Deg,18));
            }
        }catch{Dispose();throw;}
    }
    internal void Draw(Vortex field,V position,Vector3 eye){
        var local=field.Center-position;
        float radius=(float)local.Radius;
        // The full field spans a 1 km arena plus the motion of the funnel.
        // Keep its silhouette on the horizon, even from the far bank.
        bool on=radius<1320f;
        stormCloud.Visible(on);stormFunnel.Visible(on&&radius>18f);
        if(!on)return;
        // The near end stays clear of the chase camera. Inside the eye only
        // drifting cloud and spray remain, so the pilot can still steer out.
        float d=AirSpace.Distance(radius);
        float ratio=d/Mathf.Max(1f,radius);
        var at=eye+new Vector3((float)local.X*ratio,0,(float)local.Z*ratio);
        // Broaden the distant silhouette, then taper the growth on approach
        // so the wall cloud cannot engulf the camera. No extra network roots.
        float width=Mathf.Clamp(ratio*23.5f,.85f,2.15f);
        float height=Mathf.Clamp(ratio*19.5f,.76f,2.10f);
        var scale=new Vector3(width,height,width);
        // Keep the two rotating layers together when flying over or under it.
        at.y=eye.y+Mathf.Clamp((float)local.Y*ratio,-height*9.4f,height*9.4f);
        float a=(float)field.Spin;
        if(radius>18f)stormFunnel.Set(Vector3.zero,Quaternion.Euler(0,a*.48f,0));
        stormCloud.Set(at,Quaternion.Euler(0,a*.52f,0));
        stormCloud.Scale(scale);
    }
    public void Dispose(){stormFunnel?.Dispose();stormCloud?.Dispose();}
}
