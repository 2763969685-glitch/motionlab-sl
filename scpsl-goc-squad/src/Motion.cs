using UnityEngine;

internal sealed partial class Shell {
    static Quaternion Down(Vector3 dir)=>Quaternion.FromToRotation(Vector3.down,dir.normalized);
    internal float FlightBlend {get;private set;}
    internal float LandCompression {get;private set;}
    internal int JumpEvents {get;private set;}
    bool flying,recovering;
    bool FlightActive=>flying||recovering;
    float launchUntil=-1,missingGround=-1,launchAt,landAt,impactSpeed;
    float tuck,legWeight;
    int leadSide=-1;

    internal void Jump(){
        JumpEvents++;
        // Jumped can be delivered just before the motor clears its ground flag.
        launchUntil=Time.realtimeSinceStartup+.085f;
        Actions.TriggerJump();
    }
    void UpdateFlight(float t,bool grounded,float vy){
        bool launched=t<launchUntil;
        if(grounded){
            missingGround=-1;
            if(!FlightActive&&!launched)return;
        }
        else if(missingGround<0)missingGround=t;
        // Ignore momentary losses of contact on stairs. A confirmed jump
        // bypasses this filter, while walking off a ledge needs no event.
        bool air=(!grounded&&(flying||Mathf.Abs(vy)>1.65f||t-missingGround>.060f))
                 || (launched&&!player.IsNpc);
        if(air){
            if(!flying){
                flying=true;recovering=false;awake=true;
                launchAt=t;impactSpeed=0;
                LandCompression=0;
                // Continue the forward stride with the same knee in front.
                var left=sentAngles[Left+2]*Vector3.down;
                var right=sentAngles[Right+2]*Vector3.down;
                leadSide=right.z>left.z+.04f?1:-1;
            }
            if(!grounded)launchUntil=-1;
            float age=t-launchAt;
            impactSpeed=Mathf.Max(impactSpeed,-vy);
            FlightBlend=Mathf.SmoothStep(0,1,(age+.014f)/.090f);
            // Fold as the trailing foot leaves the floor. Extend before contact,
            // even when the fall lasts longer than an ordinary jump.
            tuck=Mathf.SmoothStep(0,1,age/.16f)*(1-Mathf.SmoothStep(0,1,(-vy-.20f)/3.45f));
            legWeight=FlightBlend;
            return;
        }
        if(flying){
            flying=false;recovering=true;awake=true;
            landAt=t;FlightBlend=tuck=0;
        }
        if(!recovering)return;
        float elapsed=t-landAt;
        legWeight=1-Mathf.SmoothStep(0,1,(elapsed-.075f)/.185f);
        float strength=Mathf.Lerp(.48f,1f,Mathf.InverseLerp(1f,4.25f,impactSpeed));
        LandCompression=strength*Mathf.SmoothStep(0,1,elapsed/.082f)
            *(1-Mathf.SmoothStep(0,1,(elapsed-.082f)/.218f));
        if(elapsed>=.30f){
            recovering=false;awake=true;
            legWeight=LandCompression=0;
        }
    }

    // Owner-relative ankle targets feed the regular two-link solver. During
    // compression the pelvis yields while both soles stay at floor height.
    void JumpFoot(int side,ref Vector3 foot,ref float toe){
        bool lead=side==leadSide;
        float z=lead?.108f:-.102f;
        float rise=0,angle=0;
        if(flying){
            z+=tuck*(lead?.065f:-.126f);
            rise=lead?.014f+.302f*tuck:.036f+.204f*tuck;
            angle=lead?3f+9f*tuck:12f+23f*tuck;
        }
        var target=new Vector3(side*(.143f+.022f*tuck),-.838f+rise,z);
        foot=Vector3.Lerp(foot,target,legWeight);
        toe=Mathf.Lerp(toe,angle,legWeight);
    }

    // Feet on the ground interpolate from one contact to the next. A walk
    // keeps both knees bent by 10 degrees; only the hips swap each step.
    float moveSpeed;
    int strideKey,appliedKey;
    bool sparseStep, sprint, crouched;
    ContactGait cadence;
    bool StepEdge(bool stride){
        sparseStep=stride&&!FlightActive&&!crouched;
        return sparseStep&&strideKey!=appliedKey;
    }
    // A short counter-rotation carries both shoulders in the close-formation
    // guard pose. It follows the same contacts as the hips, including reversals.
    float counterTurn;
    float ShoulderTurn(){
        // Carry the same shoulder through takeoff instead of briefly squaring up.
        if(!DenseGait)return counterTurn=0;
        if(FlightActive)return counterTurn;
        if(!sparseStep)return counterTurn=0;
        if(limbsDue)counterTurn=((appliedKey&1)==0?8f:-8f)*strideVector.y;
        return counterTurn;
    }
    void GroundPose(int side,int arm,bool carry){
        bool leading=(side==1)==((strideKey&1)==0);
        var axis=new Vector3(strideVector.y,0,-strideVector.x);
        if(axis.sqrMagnitude<.01f)axis=Vector3.right;
        float reach=(sprint?(DenseGait?26f:32f):24f)*(leading?-1:1);
        // The longer shin and boot are authored straight. Offset the thigh
        // so the folded rear calf stays below the pelvis on the backswing.
        // Under crowd pressure a flexed knee travels with its hip. Footfall
        // phase, side steps and direction reversals are still distance-driven.
        // Compact walk and sprint share a guard stance. The motor can
        // report a single walking frame before each sprint, even at speed.
        float knee=DenseGait?26f:ContactGait.Knee(sprint,leading);
        var hip=Quaternion.AngleAxis(reach,axis)*R(-.48f*knee,0,-side*1.5f);
        Local(arm+2,hip);
        Local(arm+3,R(knee));
        Local(arm+4,R(-10,side*7),true);
        if(!carry){
            if(DenseGait){
                if(side<0&&!bodyDue)Local(Chest,R(1.4f-Mathf.Clamp(lastPitch*.22f,-16,10),ShoulderTurn()));
                Local(arm,R(8,-side*8,side*9),true);
            }else Local(arm,R(9-reach*strideVector.y*.83f,-side*8,side*9),true);
            Local(arm+1,R(-51,0,-side*14),true);
        }
    }

    // Compression has a single crest. In a crowd, transmit it once and
    // return to the current step, rather than re-sending a curve each tick.
    bool EconomyFlight => (busy||band==2)&&FlightActive&&!crouched;
    void AirPose(int side,int arm,bool carry){
        bool lead=side==leadSide;
        // The lead leg already reaches about -38 degrees on a full step.
        // Keep that contact through flight and drive the tuck with the
        // trailing leg. Still plant the lead if jumping from rest or sideways.
        float hip=lead?-40f:(flying?-11f:-26f);
        // Hold one fold through contact. The hips and root provide the landing.
        // Keep the leading shin on its current hinge. The trailing foot tucks
        // up and the pelvis takes the impact as the leading leg reaches down.
        float knee=lead?26f:62f;
        Local(arm+2,R(hip,0,-side*3));
        Local(arm+3,R(knee));
        Local(arm+4,R(-10,side*7),true);
        if(!carry){
            Local(arm,R(lead?14:2,-side*8,side*12),true);
            Local(arm+1,R(-51,0,-side*14),true);
        }
    }
    Vector2 strideVector;
    void Advance(Vector3 delta,float dt,float yaw){
        delta.y=0;
        float d=delta.magnitude;
        if(d>.95f){cadence=default;moveSpeed=0;strideVector=Vector2.zero;return;}
        moveSpeed=Mathf.Lerp(moveSpeed,d/Mathf.Max(.005f,dt),Mathf.Min(1f,dt*14f));
        if(d<=.001f)return;
        Vector3 local=Quaternion.Inverse(R(0,yaw))*delta/d;
        strideVector=new Vector2(local.x,local.z);
        if(!FlightActive)strideKey+=cadence.Advance(d,moveSpeed,DenseGait);
    }
}
