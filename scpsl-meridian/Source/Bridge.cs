using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class Meridian
{
    // Identify the bridge by its own collider, then measure both pairs of
    // abutments and both open sides. Other players and props never enter the ray tests.
    internal static bool LocateBridge(out Vector3 center)
    {
        center=default;
        foreach(var mesh in Physics.OverlapBox(new Vector3(0,300,-42),Vector3.one,
                Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
            if(!(mesh is MeshCollider) || mesh.transform.parent?.name!="GateA")continue;
            bool Deck(float x,float z,out RaycastHit h) =>
                mesh.Raycast(new Ray(new Vector3(x,302.3f,z),Vector3.down),out h,4) &&
                h.point.y>=299.9f;
            float Border(Vector2 solid,Vector2 air,bool across=false){
                if(!Deck(solid.x,solid.y,out _) || Deck(air.x,air.y,out _))return float.NaN;
                for(int k=0;k<17;k++){
                    var m=(solid+air)*.5f;
                    if(Deck(m.x,m.y,out _))solid=m;else air=m;
                }
                var point=(solid+air)*.5f;
                return across?point.x:point.y;
            }
            float End(float x,float z)=>Border(new(x,z),new(x,-42));
            float sw=End(-4,-51),se=End(4,-51),nw=End(-4,-32),ne=End(4,-32);
            float span=(nw+ne-sw-se)*.5f;
            if(!(span>12&&span<16&&Abs(sw-se)<.15f&&Abs(nw-ne)<.15f))continue;
            float z=(sw+se+nw+ne)*.25f;
            float w=Border(new(0,z),new(-5,z),true),e=Border(new(0,z),new(5,z),true);
            if(!(e-w>6&&e-w<8))continue;
            if(!Deck((w+e)*.5f,z,out var hit)||hit.normal.y<.99f||Abs(hit.point.y-300)>.1f)continue;
            center=hit.point;
            return true;
        }
        return false;
    }
}
