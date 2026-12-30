using System;
using UnityEngine;

public sealed partial class BlackSunLive
{
    // Only intersect the Gate A collision mesh. Players, props and doors cannot shift the lock.
    internal bool BridgeCentre(out Vector3 aim)
    {
        aim=default;
        foreach(var collider in Physics.OverlapBox(new Vector3(0,300,-43),new Vector3(1,1,1),Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) {
            if(!(collider is MeshCollider) || collider.transform.parent?.name!="GateA")continue;
            bool Surface(float x,float z,out RaycastHit hit) =>
                collider.Raycast(new Ray(new Vector3(x,302.3f,z),Vector3.down),out hit,4f);
            bool Solid(float x,float z)=>Surface(x,z,out var hit)&&hit.point.y>=299.9f;
            float Edge(float inside,float outside,Func<float,bool> predicate){
                if(!predicate(inside)||predicate(outside))return float.NaN;
                for(int i=0;i<18;i++) {
                    float mid=(inside+outside)*.5f;
                    if(predicate(mid)) inside=mid; else outside=mid;
                }
                return (inside+outside)*.5f;
            }
            // Locate each abutment on both sides, then bisect the bridge edges across the span.
            float End(float x,float start)=>Edge(start,-42,z=>Solid(x,z));
            float s1=End(-4,-51),s2=End(4,-51),n1=End(-4,-32),n2=End(4,-32);
            if(!(Mathf.Abs(s1-s2)<.15f && Mathf.Abs(n1-n2)<.15f && n1-s1>12 && n1-s1<16)) continue;
            float z=(s1+s2+n1+n2)*.25f;
            float left=Edge(0,-5,x=>Solid(x,z)),right=Edge(0,5,x=>Solid(x,z));
            if(!(right-left>6 && right-left<8))continue;
            float x=(left+right)*.5f;
            if(!Surface(x,z,out var hit)||hit.normal.y<.99f||Mathf.Abs(hit.point.y-300)>.1f)continue;
            aim=hit.point;
            return true;
        }
        return false;
    }
}
