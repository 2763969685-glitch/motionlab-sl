using UnityEngine;

namespace SkyDuel;

// Foundation pilots share only the skeletal attachment points with the birds.
// Positive local Z points out of the hangar towards the selecting player.
internal sealed partial class PilotStand {
    const float FoundationDeckHeight=.148f;
    const string Carbon="192126",Lens="0E1A22";
    void FoundationDeck(Kit deck){
        float r=scale*.49f;
        void Plate(Vector3 p,Vector3 size,float angle,string material)=>
            deck.Plate(facing*p,size,material,facing*Q(0,angle,0));
        // Three inscribed rectangles give the hexagonal floor its actual footprint.
        for(int i=0;i<3;i++)
            Plate(V(0,.072f,0),V(r,.142f+(.001f*i),1.73205f*r),60*i,lining);
        for(int i=0;i<6;i++){
            int a=i*60;
            var outwards=Q(0,a,0)*Vector3.forward;
            Plate(outwards*(r*.867f)+Vector3.up*.078f,V(.81f*r,.115f,.056f),a,shell);
            Plate(outwards*(r*.867f+.03f)+Vector3.up*.079f,V(.55f*r,.046f,.012f),a,Carbon);
            Plate(outwards*(r*.867f+.038f)+Vector3.up*.079f,V(.37f*r,.019f,.006f),a,glass);
        }
    }
    void FoundationArmor(){
        // Recessed horizontal visor and a high, split collar.
        Head.Box(V(0,-.002f,-.013f),V(.225f,.208f,.196f),hinge);
        Head.Box(V(0,.073f,-.014f),V(.198f,.091f,.205f),shell,V(-7,0,0));
        Head.Box(V(0,.043f,.089f),V(.232f,.043f,.081f),top,V(-9,0,0));
        Head.Box(V(0,-.002f,.087f),V(.234f,.071f,.071f),Lens);
        Head.Box(V(0,-.002f,.124f),V(Type==2?.124f:.195f,.009f,.004f),glass);
        Head.Box(V(0,-.078f,.081f),V(.144f,.088f,.072f),Carbon,V(-14,0,0));
        Head.Box(V(0,-.078f,.121f),V(.075f,.019f,.012f),hinge,V(-14,0,0));
        Chest.Box(V(0,.122f,0),V(.253f,.123f,.202f),Carbon);
        Chest.Box(V(0,-.045f,-.005f),V(.348f,.309f,.218f),lining);
        Chest.Box(V(0,-.027f,.101f),V(.299f,.204f,.073f),hinge,V(-6,0,0));
        Chest.Box(V(0,-.044f,.144f),V(.096f,.177f,.035f),Carbon);
        Chest.Box(V(0,.001f,.164f),V(.043f,.041f,.008f),shell,V(0,0,45));
        Chest.Box(V(0,-.194f,0),V(.296f,.122f,.19f),Carbon);
        Chest.Box(V(0,-.022f,-.155f),V(.285f,.33f,.116f),hinge);
        Hips.Box(V(0,.077f,0),V(.3f,.186f,.211f),lining);
        Hips.Box(V(0,.136f,0),V(.35f,.084f,.237f),Carbon);
        Hips.Box(V(0,.135f,.127f),V(.113f,.056f,.025f),shell);
        for(int s=-1;s<=1;s+=2){
            var arm=s<0?ArmL:ArmR;var fore=s<0?ForeL:ForeR;
            var thigh=s<0?ThighL:ThighR;var shin=s<0?ShinL:ShinR;var boot=s<0?FootL:FootR;
            Head.Box(V(s*.108f,-.015f,-.017f),V(.044f,.124f,.108f),Carbon);
            Head.Box(V(s*.083f,-.068f,.079f),V(.058f,.076f,.088f),shell,V(5,s*21,0));
            Chest.Box(V(s*.146f,.115f,0),V(.074f,.108f,.23f),shell,V(0,0,s*11));
            Chest.Box(V(s*.106f,.002f,.131f),V(.134f,.158f,.041f),top,V(-7,s*14,-s*6));
            Chest.Box(V(s*.102f,-.123f,.126f),V(.102f,.047f,.031f),trim);
            ArmBase(arm,fore,s);
            thigh.Box(V(0,0,0),V(.157f,.342f,.167f),lining);
            thigh.Box(V(s*.033f,.009f,.06f),V(.122f,.213f,.076f),hinge,V(0,s*15,0));
            shin.Box(V(0,.02f,0),V(.14f,.319f,.145f),Carbon);
            shin.Box(V(0,.14f,.07f),V(.156f,.123f,.071f),shell,V(-12,0,0));
            shin.Box(V(0,-.015f,.064f),V(.114f,.166f,.057f),trim,V(6,0,0));
            boot.Box(V(0,-.025f,.036f),V(.157f,.127f,.251f),Carbon);
            boot.Box(V(0,-.011f,.112f),V(.16f,.072f,.117f),hinge,V(14,0,0));
            FoundationDetails(s,arm);
        }
    }
    void ArmBase(Kit arm,Kit fore,int s){
        arm.Box(V(0,.003f,0),V(.131f,.308f,.14f),Carbon);
        arm.Box(V(s*.023f,.087f,0),V(.162f,.17f,.19f),hinge);
        fore.Box(V(0,.025f,0),V(.131f,.218f,.142f),lining);
        fore.Box(V(0,.009f,.064f),V(.117f,.155f,.047f),shell,V(5,0,0));
        fore.Box(V(0,-.141f,.013f),V(.129f,.132f,.147f),Carbon);
    }
    void FoundationDetails(int s,Kit arm){
        switch(Type){
            case 0: // Edge: angular ear covers and two swept dorsal rails
                Head.Box(V(s*.116f,.04f,-.041f),V(.033f,.07f,.151f),top,V(-25,0,0));
                arm.Box(V(s*.051f,.142f,0),V(.184f,.09f,.212f),top,V(0,0,-21*s));
                Chest.Beam(V(s*.098f,-.125f,-.203f),V(s*.306f,.253f,-.256f),.058f,.089f,shell);
                Chest.Box(V(s*.097f,-.068f,-.213f),V(.104f,.187f,.041f),Carbon);
                break;
            case 1: // Veil: offset optics, folding antennae and a narrow satchel
                arm.Box(V(s*.055f,.14f,0),V(.117f,.112f,.181f),trim,V(0,0,s*9));
                Chest.Box(V(s*.096f,.038f,-.218f),V(.074f,.33f,.062f),Carbon);
                if(s>0){
                    Head.Box(V(.125f,0,.069f),V(.071f,.073f,.163f),hinge);
                    Head.Box(V(.125f,0,.152f),V(.05f,.038f,.01f),glass);
                }else{
                    Chest.Box(V(-.22f,.212f,-.179f),V(.043f,.408f,.058f),shell,V(-8,0,7));
                    Chest.Box(V(-.261f,.15f,-.19f),V(.023f,.331f,.03f),trim,V(-8,0,11));
                }
                break;
            case 2: // Bastion: a full-width yoke, armored jaw and flared side guards
                Head.Box(V(s*.107f,-.074f,.04f),V(.059f,.072f,.146f),Carbon,V(0,s*9,0));
                arm.Box(V(s*.074f,.144f,0),V(.242f,.125f,.249f),top,V(0,0,-6*s));
                arm.Box(V(s*.146f,.044f,0),V(.096f,.175f,.236f),shell,V(0,0,s*9));
                Chest.Box(V(s*.223f,.058f,-.214f),V(.168f,.408f,.133f),lining,V(-12,0,-s*7));
                Chest.Box(V(s*.244f,.22f,-.19f),V(.187f,.071f,.142f),trim,V(-12,0,-s*7));
                break;
            case 3: // Beacon: high white rescue pack with paired vertical canisters
                Head.Box(V(s*.119f,.003f,-.025f),V(.04f,.106f,.103f),top,V(0,0,s*10));
                arm.Box(V(s*.045f,.136f,.004f),V(.163f,.122f,.222f),top,V(0,0,-s*13));
                Chest.Box(V(s*.195f,.046f,-.193f),V(.123f,.352f,.141f),shell,V(12,0,-s*5));
                Chest.Box(V(s*.208f,.218f,-.164f),V(.109f,.082f,.119f),Carbon);
                Chest.Box(V(s*.208f,.23f,-.099f),V(.072f,.021f,.017f),glass);
                break;
        }
    }

    // Heel and toe remain planted through the rise. Each pair of limb segments
    // solves to a fixed length even at the deepest point of the crouch.
    static Vector3 Hinge(Vector3 root,Vector3 end,Vector3 pole,float length){
        Vector3 chord=end-root;
        return (root+end)*.5f+Vector3.ProjectOnPlane(pole,chord).normalized*
            Mathf.Sqrt(Mathf.Max(0f,length*length-.25f*chord.sqrMagnitude));
    }
    void FoundationArrival(float t){
        float rise=Ease((t-.07f)/(Type==2?.9f:.69f));
        float action=Ease((t-.48f)/.57f)*(1f-Ease((t-1.44f)/.58f));
        float lean=1-rise,sign=Type==1||Type==3?-1:1;
        float stance=Type==2?.168f:.136f;
        var hip=V(sign*.031f*lean,.737f-(Type==2?.198f:.172f)*lean,-.012f-.15f*lean);
        var torso=Q(lean*24+action*(Type==3?10:3),sign*(29*lean+7+action*(Type==2?0:14)),0);
        var chest=hip+torso*V(0,.443f,0);
        void Put(Kit k,Vector3 p,Quaternion r)=>k.Set(origin+facing*(p*scale),facing*r);
        void Link(Kit k,Vector3 a,Vector3 b,float pivot=.5f)=>Put(k,Vector3.Lerp(a,b,pivot),Quaternion.FromToRotation(Vector3.down,b-a));
        Put(Hips,hip,Q(0,sign*(3+11*lean),0));Put(Chest,chest,torso);
        float look=Type switch{0=>-13,1=>39,2=>6,_=>-24};
        Put(Head,chest+torso*V(0,.259f,.006f),Q(lean*38+action*(Type==3?27:5),sign*18*lean+look*action,0));
        for(int s=-1;s<=1;s+=2){
            bool l=s<0;
            var ankle=V(stance*s,.089f,s*sign*.055f);
            var socket=hip+V(s*.098f,0,0);
            var knee=Hinge(socket,ankle,V(.195f*s,0,1),.336f);
            Link(l?ThighL:ThighR,socket,knee);
            Link(l?ShinL:ShinR,knee,ankle);
            Put(l?FootL:FootR,ankle,Q(0,s*12,0));
            var shoulder=V(s*.233f,.027f,0);
            var relaxed=V(s*(Type==2?.342f:.293f),-.462f,.124f);
            var target=Type switch{
                0=>l?V(-.296f,-.406f,.206f):V(.004f,.006f,.261f),
                1=>l?V(-.196f,.224f,.041f):V(.256f,-.368f,.265f),
                2=>V(s*.037f,-.106f,.277f),
                _=>l?V(-.016f,-.123f,.321f):V(.114f,-.068f,.312f)
            };
            var hand=Vector3.Lerp(Vector3.Lerp(relaxed,V(.304f*s,-.318f,.281f),lean),target,action);
            var elbow=Hinge(shoulder,hand,V(s*.77f,-1,-.65f),.263f);
            Link(l?ArmL:ArmR,chest+torso*shoulder,chest+torso*elbow,.52f);
            Link(l?ForeL:ForeR,chest+torso*elbow,chest+torso*hand,.42f);
        }
    }
}
