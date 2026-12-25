using UnityEngine;
internal sealed partial class Briefing {
    // The opening and the tracking pass share the entire relief, including the roads.
    void BuildMap(){
        var root=chartRoot.Transform;
        void Tile(float x,float z,float y,float w,float h,float d,int c,float yaw=0,bool round=false)
            =>Make(P(x,y,z),P(w,h,d),c,Quaternion.Euler(0,yaw,0),disk:round,parent:root);
        Tile(0,0,-.21f,135,.36f,98,0x09182a);
        for(int i=-7;i<=7;i++){
            Tile(i*3,0,0,.024f,.018f,76,i%4==0?0x4282ae:0x254461);
            if(i%2==0||Mathf.Abs(i)<4)Tile(0,i*3,.018f,100,.016f,.025f,i%4==0?0x4282ae:0x254461);
        }
        for(int s=-1;s<=1;s+=2){
            Tile(0,s*10,.039f,33,.02f,.043f,0x71b8d9);
            Tile(s*16,0,.054f,.041f,.02f,21,0x71b8d9);
            for(int i=-3;i<=3;i++)
                Tile(i*4,s*10,.057f,.073f,.02f,i==0?.68f:.34f,0x87e3fc);
        }

        // Interlocking shelves follow a diagonal inlet. The cyan lip is below
        // every adjoining cap, so it only shows along the exposed coastline.
        void Land(float x,float z,float w,float d,float yaw,float top,int c)
            =>Tile(x,z,top*.5f,w,top,d,c,yaw);
        void Bank(float x,float z,float w,float d,float yaw,int tier){
            Land(x,z,w+.14f,d+.14f,yaw,.074f+.017f*tier,0x4695bb);
            Land(x,z,w,d,yaw,.151f+.021f*tier,tier%2==0?0x214b76:0x285985);
        }
        Bank(-7.6f,1.8f,9.5f,5.4f,17,0);
        Bank(-5.34f,-1.68f,7.6f,6.9f,-17,1);
        Bank(-6.55f,-4.4f,4.9f,4.1f,-32,2);
        Bank(-3.57f,3.31f,5.31f,3.7f,-39,3);
        Bank(-10.87f,.04f,4.6f,1.9f,-24,2);
        Bank(-10.4f,4.41f,3.7f,2.52f,35,1);
        Bank(-2.02f,-2.95f,2.21f,1.99f,13,0);
        Bank(5.71f,-.29f,7.69f,9.77f,-18,0);
        Bank(7.62f,2.68f,7.13f,6.54f,8,1);
        Bank(3.57f,3.65f,5.17f,4.01f,28,2);
        Bank(1.65f,5.88f,3.72f,1.85f,-12,3);
        Bank(10.32f,-1.72f,4.85f,3.73f,33,2);
        Bank(5.52f,-4.97f,4.68f,4.1f,16,1);
        Bank(10.32f,5.09f,3.31f,1.49f,34,0);
        Bank(-9.62f,-2.47f,2.37f,2.57f,31,3);
        Bank(-7.47f,4.55f,2.49f,1.95f,-21,2);
        Bank(7.96f,-5.23f,2.2f,1.5f,-27,3);
        Bank(2.21f,-2.12f,1.36f,2.63f,31,3);
        Bank(11.63f,1.5f,1.75f,2.24f,33,3);
        Land(-1.83f,-5.75f,1.59f,.83f,-29,.16f,0x255071);
        Land(-.9f,-5.03f,.79f,.42f,13,.12f,0x357795);
        Land(12.32f,-4.66f,1.21f,.76f,17,.17f,0x23517b);
        Land(12.86f,-5.37f,.56f,.34f,53,.12f,0x357795);
        Land(-10.61f,-3.97f,.9f,.52f,-17,.155f,0x367894);
        Land(-9.98f,-4.47f,.48f,.39f,36,.16f,0x23517b);

        // Raised watersheds. Roll each crest along its length so the exposed
        // faces taper into their supporting shelves instead of ending in a wall.
        void Ridge(float x,float z,float length,float rise,float yaw,float roll,float crest,int c){
            var q=Quaternion.Euler(32,yaw,roll);
            var centre=P(x,crest,z)-q*P(0,.56f*rise,-.89f*rise);
            Make(centre,P(length,1.12f*rise,1.78f*rise),c,q,parent:root);
        }
        Land(-8.4f,3.03f,6.55f,3.43f,18,.32f,0x366f96);
        Land(-3.35f,3.65f,4.5f,2.63f,-38,.29f,0x32668f);
        Land(-6.35f,-4.94f,4.09f,1.9f,-31,.31f,0x31668a);
        Land(6.03f,-4.09f,3.53f,5.5f,19,.33f,0x377199);
        Land(9.11f,3.38f,4.1f,2.41f,-14,.31f,0x346b8d);
        Land(2.69f,4.73f,3.93f,1.97f,19,.27f,0x34668b);
        const int face=0x4687a8,high=0x65aac2,low=0x36678c;
        Ridge(-8.8f,3.68f,5.35f,1.1f,20,6,.74f,face);
        Ridge(-6.75f,2.91f,3.18f,1.02f,35,-11,.83f,high);
        Ridge(-7.64f,4.39f,2.1f,.69f,-12,-9,.74f,face);
        Ridge(-9.25f,3.07f,3.07f,.67f,12,8,.61f,low);
        Ridge(-10.81f,4.92f,2.35f,.65f,42,8,.59f,high);
        Ridge(-4.45f,2.88f,3.41f,1,-24,12,.77f,face);
        Ridge(-2.67f,4.45f,2.91f,.87f,-40,-9,.79f,high);
        Ridge(-3.21f,3.28f,2.32f,.62f,-57,9,.55f,low);
        Ridge(-6.92f,-5.31f,2.57f,.67f,-31,8,.63f,face);
        Ridge(-5.56f,-5.25f,2.25f,.64f,13,-11,.51f,high);
        Ridge(5.58f,-4.77f,4.37f,1.1f,66,-9,.82f,face);
        Ridge(4.59f,-3.92f,3.57f,.89f,73,13,.81f,high);
        Ridge(6.61f,-5.31f,2.61f,.84f,48,-10,.7f,low);
        Ridge(5.47f,-3.71f,2.73f,.85f,34,-9,.71f,high);
        Ridge(10.05f,3.38f,2.92f,.95f,-28,9,.72f,face);
        Ridge(10.53f,4.05f,2.2f,.76f,34,-12,.65f,high);
        Ridge(3.04f,4.24f,3.78f,.87f,27,-8,.71f,face);
        Ridge(1.86f,5.31f,2.81f,.72f,-5,11,.52f,high);
        Ridge(2.45f,-2.46f,1.92f,.66f,-56,-13,.51f,face);
        Ridge(1.92f,-2.32f,1.51f,.57f,-78,8,.42f,low);
        Ridge(-9.83f,-2.32f,1.96f,.62f,-55,-12,.49f,face);
        Ridge(11.48f,1.71f,1.89f,.68f,-40,-10,.47f,low);

        // Deck, abutments and graded access roads. Heights refer to the
        // wearing surface, and each centre line has its own depth layer.
        const int asphalt=0x19364f,shoulder=0x8ecbdd;
        void Road(float x,float z,float u,float v,float y,float width,int c,bool stripe=false,float drop=0){
            float dx=u-x,dz=v-z;
            float length=Mathf.Sqrt(dx*dx+dz*dz);
            float a=-Mathf.Atan2(dz,dx)*Mathf.Rad2Deg;
            var q=Quaternion.Euler(0,a,-Mathf.Atan2(drop,length)*Mathf.Rad2Deg);
            Make(P((x+u)*.5f,y-.044f+.5f*drop,(z+v)*.5f),
                 P(Mathf.Sqrt(length*length+drop*drop)+width*.36f,.088f,width),c,q,parent:root);
            if(stripe)Tile((x+u)*.5f,(z+v)*.5f,y+.032f,length+.018f,.018f,.048f,shoulder,a);
        }
        Tile(0,0,.466f,6.5f,.188f,1.04f,0x2c5171);
        Tile(0,0,.592f,6.5f,.021f,.069f,amber);
        for(int s=-1;s<=1;s+=2){
            Tile(0,.51f*s,.61f,6.6f,.088f,.075f,0x87e3fc);
            for(int k=-1;k<=1;k+=2){
                Tile(1.04f*k,s*.51f,.65f,.121f,1.3f,.124f,0xa9deff);
                Tile(1.04f*k,s*.51f,1.34f,.14f,.09f,.14f,amber);
                Make(P(2.1f*k,.966f,.51f*s),P(2.23f,.046f,.046f),shoulder,
                     Quaternion.Euler(0,0,-17.5f*k),parent:root);
                Make(P(.52f*k,1.068f,.51f*s),P(1.15f,.042f,.042f),shoulder,
                     Quaternion.Euler(0,0,24*k),parent:root);
            }
            Tile(s*2.66f,0,.273f,.43f,.514f,1.26f,0x487894);
            Land(4.12f*s,.94f*s,4.27f,2.44f,-42,.443f,0x386e91);
            Land(6.69f*s,2.51f*s,4.62f,3.92f,0,.47f,0x427f9f);
            Land(6.63f*s,2.61f*s,4.4f,3.53f,0,.492f,0x254e6d);
            Road(3.13f*s,0,5.08f*s,1.95f*s,.541f,.69f,asphalt,true);
            Road(5.08f*s,1.95f*s,8.78f*s,1.95f*s,.559f,.64f,asphalt,true);
            Road(5.09f*s,1.88f*s,5.09f*s,4.31f*s,.522f,.32f,asphalt);
            Road(7.33f*s,.89f*s,7.33f*s,4.26f*s,.525f,.32f,asphalt);
        }

        // Secondary service roads slope down from the approaches to outlying posts.
        Land(-7.12f,1.11f,6.61f,1.04f,0,.342f,0x326686);
        Land(-10.45f,1.97f,2.94f,1.47f,-23,.363f,0x2c577a);
        const int service=0x75a4b8;
        Road(-3.25f,0,-4.48f,1.1f,.398f,.17f,service,drop:.13f);
        Road(-4.48f,1.1f,-8.79f,1.1f,.412f,.17f,service);
        Road(-8.79f,1.1f,-11.53f,2.26f,.426f,.17f,service);
        Land(5.39f,-1.18f,3.38f,1.34f,0,.344f,0x31688a);
        Land(7.43f,-2.27f,3.78f,1.41f,45,.32f,0x386d91);
        Land(9.19f,-2.81f,3.48f,2.08f,0,.367f,0x315f7c);
        Road(3.25f,0,4.54f,-1.18f,.4f,.17f,service,drop:.13f);
        Road(4.54f,-1.18f,6.34f,-1.18f,.414f,.17f,service);
        Road(6.34f,-1.18f,8.08f,-2.92f,.428f,.17f,service);
        Road(8.08f,-2.92f,10.68f,-2.92f,.442f,.17f,service);

        // West logistics yard: staggered sheds, a loading apron and control tower.
        const int roof=0x99c8da,alloy=0x638fa7,white=0xc2e1eb;
        void House(float x,float z,float w,float d,float h,int c,float yaw=0,float floor=.49f)
            =>Tile(x,z,floor+h*.5f,w,h,d,c,yaw);
        House(-6.34f,-3.48f,1.42f,.85f,.54f,roof);
        House(-6.04f,-3.48f,.31f,.71f,.65f,alloy);
        House(-5.81f,-2.72f,.49f,.67f,.23f,alloy);
        House(-8.04f,-1.24f,1.03f,.52f,.24f,alloy);
        House(-6.25f,-1.18f,1.48f,.62f,.35f,white);
        House(-4.68f,-3.49f,.31f,1.14f,.31f,roof);
        for(int i=0;i<3;i++)
            House(-8.1f,-2.59f-i*.61f,1.02f,.39f,.31f,roof);
        House(-6.84f,-2.63f,.38f,.39f,.68f,alloy);
        House(-6.84f,-2.63f,.53f,.5f,.12f,white,0,1.17f);
        House(-10.04f,2.09f,.65f,.34f,.38f,roof,-23,.36f);
        House(-11.1f,1.62f,.72f,.33f,.27f,alloy,-23,.36f);

        // East process plant: grouped tanks, long turbine hall and a separate relay.
        House(6.28f,3.79f,1.51f,.83f,.46f,white);
        House(6.72f,3.24f,.57f,.72f,.31f,alloy);
        House(5.71f,2.77f,.53f,.82f,.41f,roof);
        House(6.17f,1.19f,1.47f,.46f,.29f,alloy);
        House(8.04f,2.66f,.71f,.57f,.35f,roof);
        House(7.99f,1.21f,.45f,.67f,.63f,alloy);
        for(int i=0;i<2;i++)
            Tile(7.88f+i*.61f,3.71f,.731f,.49f,.242f,.49f,white,0,true);
        House(8.49f,-2.32f,1.19f,.55f,.36f,roof,0,.36f);
        House(9.69f,-2.35f,.69f,.62f,.25f,alloy,0,.36f);
        House(9.53f,-3.41f,1.24f,.41f,.31f,roof,0,.36f);
        House(10.48f,-2.33f,.23f,.29f,.88f,white,0,.36f);
        // Quays face into the channel. Keep the bridge deck clear of both piers.
        Land(-2.81f,-2.66f,3.06f,1.37f,0,.309f,0x3d7295);
        Land(-1.68f,-2.66f,.49f,2.92f,0,.331f,0x5087a5);
        Road(-5.09f,-2.63f,-1.61f,-2.63f,.352f,.14f,service,drop:.181f);
        House(-2.86f,-2.25f,1.27f,.32f,.26f,roof,0,.305f);
        House(-2.62f,-3.08f,.95f,.31f,.19f,alloy,0,.305f);
        for(int i=0;i<3;i++)
            House(-1.09f,-1.78f-.83f*i,.89f,.18f,.096f,shoulder,0,.19f);
        Land(2.61f,2.84f,2.47f,1.31f,25,.322f,0x3d7295);
        House(2.78f,2.73f,1.39f,.58f,.35f,alloy,25,.32f);
        House(1.81f,3.16f,.32f,.42f,.63f,roof,25,.32f);
        Road(3.45f,2.45f,4.54f,1.26f,.522f,.14f,service,drop:-.1f);
        mapCount=items.Count-1;
    }
}
