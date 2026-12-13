#pragma once
#include <cmath>

// F-04 "海燕"  /  rescue transport. Local +Z is the nose, +Y is up.
// Section coordinates are in metres. Every detail shares the same moving parent.
inline void aircraft(M base,double t,int lod) {
    constexpr float pi=3.14159265358979323846f, tau=pi*2;
    const bool fine=lod==0;
    const V coat=C(0x52646a), cool=C(0x48595e), deep=C(0x354850), dark=C(0x222f35),
        soot=C(0x142127), metal=C(0x879598), edge=C(0xb4c4c5), stripe=C(0xe4e5d8),
        orange=C(0xf37431), glass=C(0x0b2432), black=C(0x11191f), warm=C(0xffefc8);
    auto norm=[](V v){return v/sqrtf(1.e-12f+v.x*v.x+v.y*v.y+v.z*v.z);};
    auto cross3=[](V a,V b)->V{return {a.y*b.z-b.y*a.z,a.z*b.x-b.z*a.x,a.x*b.y-b.x*a.y};};
    auto mix3=[](V a,V b,float k){return a+(b-a)*k;};
    auto addQuad=[&](M m,V a,V b,V c,V d,V n0,V n1,V n2,V n3,V col,int mat){
        face(m,a,b,c,n0,n1,n2,col,mat);face(m,a,c,d,n0,n2,n3,col,mat);
    };
    // Longitudinal loft with a rising tail, deep lower hull and a dropped chin.
    struct Ring {float z,h,rx,ry;};
    const Ring profile[]={
        {-15.0f,1.91f,.08f,.08f},{-14.75f,1.89f,.42f,.36f},{-13.9f,1.80f,.77f,.62f},
        {-12.7f,1.62f,1.04f,.82f},{-11.2f,1.32f,1.40f,1.06f},
        {-10.65f,1.21f,1.51f,1.16f},{-10.05f,1.08f,1.63f,1.28f},
        {-9.4f,.91f,1.76f,1.44f},{-8.71f,.73f,1.875f,1.61f},
        {-8.05f,.57f,1.98f,1.77f},{-7.3f,.40f,2.09f,1.94f},
        {-6.4f,.24f,2.18f,2.105f},{-5.f,.09f,2.27f,2.253f},
        {-3.5f,.022f,2.30f,2.32f},{-1.6f,0,2.31f,2.34f},
        {0,0,2.31f,2.34f},{1.65f,0,2.31f,2.34f},{3.3f,0,2.305f,2.34f},
        {5.f,.015f,2.30f,2.34f},{6.8f,.028f,2.29f,2.35f},{8.f,.038f,2.278f,2.36f},
        {9.6f,.069f,2.24f,2.36f},{10.5f,.075f,2.205f,2.34f},
        {11.15f,.048f,2.147f,2.303f},{11.62f,-.015f,2.06f,2.226f},
        {11.98f,-.108f,1.97f,2.13f},{12.34f,-.27f,1.85f,1.798f},
        {12.65f,-.42f,1.77f,1.589f},{12.95f,-.572f,1.67f,1.354f},
        {13.12f,-.67f,1.54f,1.148f},{13.26f,-.711f,1.39f,.982f},
        {13.49f,-.70f,1.23f,.89f},{13.71f,-.68f,1.005f,.718f},
        {13.88f,-.65f,.688f,.52f},{13.97f,-.64f,.349f,.275f},{14.f,-.635f,.000001f,.000001f}};
    constexpr int L=sizeof(profile)/sizeof(profile[0]);
    auto hull=[&](float z){
        int i=1;
        while(i<L-1 && profile[i].z<z) ++i;
        const Ring &a=profile[i-1],&b=profile[i];
        float f=(z-a.z)/(b.z-a.z);
        return Ring{z,a.h+f*(b.h-a.h),a.rx+f*(b.rx-a.rx),a.ry+f*(b.ry-a.ry)};
    };
    auto pos=[](const Ring &r,float phi,float k=0.f)->V{
        return {sinf(phi)*(r.rx+k),r.h+cosf(phi)*(r.ry+k),r.z};
    };
    auto normal=[&](int i,float phi){
        auto &r=profile[i];
        auto tail=pos(profile[i>0?i-1:0],phi),fore=pos(profile[i+1<L?i+1:L-1],phi);
        return norm(cross3(fore-tail,V{r.rx*cosf(phi),-r.ry*sinf(phi),0}));
    };
    int sides=fine?56:lod==2?40:20;
    for(int i=0;i<L-1;i++) {
        auto &a=profile[i],&b=profile[i+1];
        for(int j=0;j<sides;j++) {
            float u=tau*j/sides,v=tau*(j+1)/sides;
            if(lod==2 && i<11){
                auto cap=[&](const Ring& r){return acosf(std::clamp((.978f-.022f*(r.z+5.f)-r.h)/r.ry,-1.f,1.f));};
                float k=cap(a),l=cap(b),u0=k*(u/pi-1.f),u1=k*(v/pi-1.f),v0=l*(u/pi-1.f),v1=l*(v/pi-1.f);
                V tint=i==4||i==6||i==8?stripe:cool;
                addQuad(base,pos(a,u0),pos(a,u1),pos(b,v1),pos(b,v0),normal(i,u0),normal(i,u1),normal(i+1,v1),normal(i+1,v0),tint,0);
                if(j==0){
                    quad(base,pos(a,-k),pos(a,k),pos(b,l),pos(b,-l),dark);
                    for(float d:{-1.f,1.f})rod(base,pos(a,d*k),pos(b,d*l),.043f,i==10?orange:edge);
                }
                continue;
            }
            float yf=cosf(.5f*(u+v));
            V col=yf<-.57f?deep:(yf<.12f?cool:coat);
            if(yf>.83f)col=coat*1.06f;
            if(i==4 || i==6 || i==8)col=stripe;
            if(i==0 || i==1)col=dark;
            if(i>=30)col=dark*.84f;
            if(i==29)col=soot;
            if(fine && i<29)col*=.978f+.008f*((i*13+j*7+(j*i)%11)%6);
            addQuad(base,pos(a,u),pos(a,v),pos(b,v),pos(b,u),
                normal(i,u),normal(i,v),normal(i+1,v),normal(i+1,u),col,i>=30?4:0);
        }
    }
    // Thin lap seams and an orange ferrule where the nose fairing detaches.
    auto seam=[&](float z,float dz,float from,float to,V col,int mat,float lift) {
        Ring a=hull(z-dz*.5f),b=hull(z+dz*.5f);
        int n=1+int(sides*(to-from)/tau);
        for(int k=0;k<n;k++) {
            float u=from+(to-from)*k/n,v=from+(to-from)*(k+1)/n;
            quad(base,pos(a,u,lift),pos(a,v,lift),pos(b,v,lift),pos(b,u,lift),col,mat);
        }
    };
    if(fine) {
        for(int i=2;i<L-4;i++) {
            seam(profile[i].z,.017f,-pi,pi,soot,4,.009f);
            if(i%2==1)seam(profile[i].z-.034f,.008f,-pi,pi,metal,1,.010f);
        }
        for(int j=0;j<16;j++) {
            float a=tau*(j+.5f)/16.f;
            for(int i=1;i<L-5;i++) {
                float da=i<29?.004f:.0065f;
                V col=i<29 ? deep : black;
                quad(base,pos(profile[i],a-da,.009f),pos(profile[i],a+da,.009f),
                     pos(profile[i+1],a+da,.009f),pos(profile[i+1],a-da,.009f),col,0);
            }
        }
        for(int j=0;j<56;j++) {
            float a=tau*(j+.5f)/56;
            V p=pos(hull(13.205f),a,.009f);
            V dir=norm(V{sinf(a),cosf(a),.72f});
            rod(base,p,p+dir*.018f,.014f,metal,1);
        }
        seam(13.14f,.043f,-.85f,.85f,orange,0,.012f);
        seam(-7.98f,.106f,-pi,pi,orange,0,.012f);
    }
    // Intersect plan rays with the actual loft to seat each glazed pane and gasket.
    auto pane=[&](float az,float level,float offset)->V {
        float sn=sinf(az),cs=cosf(az);
        float y=.49f+.14f*(1-cs)+level*(1.119f-.212f*(1-cs));
        float lo=0,hi=3.99f;
        for(int i=0;i<15;i++) {
            float radius=.5f*(lo+hi);
            Ring r=hull(10.f+cs*radius);
            float x=radius*sn/r.rx, yy=(y-r.h)/r.ry;
            if(x*x+yy*yy>1.f)hi=radius;else lo=radius;
        }
        return {sn*(lo+offset),y+.34f*offset,10.f+cs*(lo+offset)};
    };
    for(int sign=-1;sign<=1;sign+=2) {
        float s=float(sign);
        const float angles[]={0,.303f,.624f,1.033f,1.543f,1.945f};
        for(int k=0;k<5;k++) {
            float a=s*angles[k],b=s*angles[k+1];
            int steps=fine?7:3, rows=fine?5:2;
            V tint=k==2?C(0x123142):k==4?C(0x091a22):glass;
            for(int j=0;j<steps;j++){
                float u=a+(b-a)*j/steps,v=a+(b-a)*(j+1)/steps;
                for(int r=0;r<rows;r++) {
                    float low=float(r)/rows,high=float(r+1)/rows;
                    quad(base,pane(u,low,.044f),pane(v,low,.044f),pane(v,high,.044f),pane(u,high,.044f),tint,2);
                }
                if(fine) {
                    rod(base,pane(u,0,.055f),pane(v,0,.055f),.04f,dark,1);
                    rod(base,pane(u,1,.054f),pane(v,1,.054f),.048f,cool,1);
                    rod(base,pane(u,1.065f,.037f),pane(v,1.065f,.037f),.018f,edge,1);
                }
            }
            if(fine) {
                for(int r=0;r<4;r++) {
                    V p=pane(b,r*.25f,.057f),q=pane(b,(r+1)*.25f,.057f);
                    rod(base,p,q,k==2?.067f:.046f,cool,0);
                    rod(base,pane(b,r*.25f,.101f),pane(b,(r+1)*.25f,.101f),.010f,edge,1);
                }
            } else rod(base,pane(b,0,.056f),pane(b,1,.056f),.055f,cool,0);
        }
        if(fine) {
            // Windshield wipers and paired forward inspection lamps.
            V foot=pane(s*.49f,-.046f,.122f),neck=pane(s*.31f,.22f,.107f);
            rod(base,foot,neck,.019f,black,4);
            rod(base,pane(s*.075f,.128f,.11f),pane(s*.61f,.265f,.11f),.022f,black,4);
            ball(base,foot,V{.051f,.046f,.043f},metal,1);
            M light=base*T(1.65f*s,-.261f,12.86f)*RY(.525f*s);
            ball(light,V{0,0,0},V{.214f,.192f,.31f},cool);
            rod(light,V{0,0,.187f},V{0,0,.312f},.146f,black,4);
            rod(light,V{0,0,.312f},V{0,0,.322f},.119f,metal,1);
            ball(light,V{0,0,.326f},V{.098f,.098f,.035f},warm,3);
            for(int j=0;j<3;j++)
                box(light,V{.175f*s,-.05f+.05f*j,.018f},V{.023f,.023f,.18f},black,4);
            // Lower sponson, overlapping gear covers and fastening straps.
            ball(base,V{s*2.09f,-1.23f,.05f},V{.72f,.8f,5.89f},cool);
            box(base,V{2.40f*s,-1.8f,.1f},V{.55f,.116f,5.26f},deep,0,.048f);
            for(int j=-3;j<=3;j++) {
                float y=-1.23f,z=j*1.085f;
                float d=sqrtf(1.f-(z-.05f)*(z-.05f)/34.69f);
                for(int p=0;p<12;p++) {
                    float a=pi*(.088f+.063f*p),b=a+.063f*pi;
                    auto cap=[&](float u)->V{return {s*(2.09f+.722f*d*sinf(u)),y+.804f*d*cosf(u),z};};
                    rod(base,cap(a),cap(b),.015f,deep);
                }
            }
            for(int i=0;i<6;i++) {
                float z=7.42f-i*1.96f;
                V p=pos(hull(z),1.43f*s,.014f);
                rod(base,p,p+V{s*.046f,0,0},.197f,dark);
                rod(base,p+V{s*.047f,0,0},p+V{s*.053f,0,0},.144f,glass,2);
                box(base,p+V{s*.029f,-.27f,0},V{.022f,.032f,.224f},i==0?orange:edge);
            }
        }
    }
    for(int i=0;i<4;i++)rod(base,pane(0,.25f*i,.06f),pane(0,.25f*(i+1),.06f),.048f,cool);
    if(fine){
        ball(base,V{0,2.37f,9.56f},V{.57f,.145f,.76f},deep);
        box(base,V{0,2.479f,9.56f},V{.23f,.106f,.43f},dark,0,.05f);
        ball(base,V{0,2.55f,9.56f},V{.079f,.064f,.097f},C(0xff3621),3);
        for(int k=0;k<2;k++){
            V low={0,2.3f,6.7f-k*9.6f},high=low+V{0,.61f,-.17f};
            rod(base,low,high,.029f,dark);
            rod(base,low,low+V{0,.22f,-.062f},.077f,cool);
        }
        box(base,V{0,-2.345f,6.84f},V{.89f,.085f,3.4f},deep,0,.040f);
        box(base,V{0,-2.398f,6.84f},V{.02f,.02f,3.25f},black);
    }
    // Profiled wing, horizontal stabilizer and dorsal fin. The leading edges are
    // round, trailing edges very thin. Indexing the livery by spans lets it wrap.
    const float wingStations[]={0,2.1f,3.12f,4.35f,5.61f,6.86f,8.14f,9.15f,10.1f,
        10.67f,11.67f,12.60f,13.60f,14.53f,15.53f,16.53f,17.73f,18.19f,18.46f,18.54f};
    const float stabStations[]={0,1.22f,2.92f,4.46f,5.67f,6.49f,6.62f};
    const float finStations[]={1.92f,2.38f,2.78f,3.17f,3.53f,4.04f,4.62f,5.39f,6.02f,6.64f,6.99f,7.29f,7.48f,7.53f};
    auto foil=[&](int which,float x,float a,float lift=0.f)->V{
        const float c=cosf(a),sn=sinf(a);
        float h,z,w,r;
        if(which==0){
            h=1.82f+.0145f*x+.029f*fmaxf(0.f,x-13.f);
            z=2.02f-.175f*x-.069f*fmaxf(0.f,x-8.f);
            w=2.971f-.095f*x-.19f*fmaxf(0.f,x-17.25f);
            r=.527f-.0216f*x;
            if(x>18.19f){float q=(x-18.19f)/.35f;r*=1.f-.89f*q*q;w*=1.f-.22f*q*q;}
        } else if(which==1) {
            h=2.12f+.108f*x;
            z=-11.94f-.349f*x;
            w=1.799f-.143f*x;
            r=.294f-.028f*x;
            if(x>6.49f)r*=.22f;
        } else {
            h=0;
            z=-10.265f-.726f*(x-1.92f)-.23f*fminf(1.f,x-1.92f);
            w=3.53f-.355f*(x-1.92f)-.52f*fminf(1.f,x-1.92f);
            r=.49f-.063f*(x-1.92f);
            if(x>7.48f)r*=.36f;
        }
        float q=h+(r+lift)*(sn*(1.f+.585f*c)+(which==0?.214f:0.f)*sn*sn);
        return which==2?V{q,x,z+(w+lift)*c}:V{x,q,z+(w+lift)*c};
    };
    auto fNormal=[&](int mode,float x,float a)->V{
        V across=foil(mode,x+.002f,a)-foil(mode,x-.002f,a);
        V along=foil(mode,x,a+.002f)-foil(mode,x,a-.002f);
        return norm(cross3(across,along))*(mode==2?-1.f:1.f);
    };
    for(int sign=-1;sign<=1;sign+=2) {
        const float s=float(sign);
        M m=base*S(s,1,1);
        for(int mode=0;mode<3;mode++){
            if(mode==2 && sign<0)continue;
            auto xs=mode==0?wingStations:mode==1?stabStations:finStations;
            int count=mode==0?int(sizeof(wingStations)/sizeof(float)):mode==1?int(sizeof(stabStations)/sizeof(float)):int(sizeof(finStations)/sizeof(float));
            int n=fine?24:10;
            for(int i=0;i<count-1;i++) {
                float x0=xs[i],x1=xs[i+1];
                for(int j=0;j<n;j++) {
                    float a=tau*j/n,b=tau*(j+1)/n,mid=.5f*(a+b);
                    V color=sinf(mid)>0.f?coat:cool;
                    if(mode==2)color=deep;
                    if(fine)color*=.979f+.007f*((i*13+j*3)%7);
                    if(cosf(mid)>.93f)color=dark;
                    if(cosf(mid)<-.65f)color*=.919f;
                    if((mode==0 && (i==9||i==11||i==13))||(mode==2 && (i==3||i==10)))color=stripe;
                    if(mode==0 && i==16)color=dark;
                    if(mode==0 && i==17)color=orange;
                    if((mode==2 && i==11)||(mode==1 && i==4))color=orange;
                    addQuad(m,foil(mode,x0,a),foil(mode,x1,a),foil(mode,x1,b),foil(mode,x0,b),
                        fNormal(mode,x0,a),fNormal(mode,x1,a),fNormal(mode,x1,b),fNormal(mode,x0,b),color,0);
                    if(fine && i>0 && i<count-2) {
                        quad(m,foil(mode,x0-.013f,a,.008f),foil(mode,x0+.013f,a,.008f),
                             foil(mode,x0+.013f,b,.008f),foil(mode,x0-.013f,b,.008f),deep,1);
                    }
                }
                if(fine){
                    for(int k=0;k<4;k++){
                        float a=k==0?.439f:k==1?2.249f:k==2?4.036f:5.84f;
                        quad(m,foil(mode,x0,a-.009f,.016f),foil(mode,x1,a-.009f,.016f),
                            foil(mode,x1,a+.009f,.016f),foil(mode,x0,a+.009f,.016f),soot,4);
                    }
                }
            }
        }
        // Wing tip fence and navigation light.
        V a=foil(0,18.315f,pi),b=foil(0,18.315f,0),
          d=a+V{.19f,.885f,-.594f},c=d+V{0,.009f,.625f},v={.068f,0,0};
        quad(m,a,b,c,d,deep);
        quad(m,a+v,b+v,c+v,d+v,deep);
        quad(m,b,b+v,c+v,c,cool);
        quad(m,a,a+v,d+v,d,cool);
        quad(m,c,d,d+v,c+v,orange);
        quad(m,mix3(a,d,.68f)-v*.1f,mix3(b,c,.68f)-v*.1f,c-v*.1f,d-v*.1f,orange);
        ball(m,b+V{.093f,.077f,.016f},V{.109f,.081f,.125f},sign>0?C(0xff2112):C(0x23ffac),3);
        if(fine) {
            for(int k=0;k<5;k++){
                float x=3.05f+k*3.46f;
                V p=foil(0,x,3.88f);
                ball(m,p+V{0,.015f,-.25f},V{.112f,.145f,.87f-.083f*k},deep);
                rod(m,p+V{0,0,-.44f},p+V{0,0,-1.31f+.073f*k},.034f,cool);
            }
            for(int j=0;j<2;j++){
                V p=foil(0,j==0?2.89f:6.84f,0);
                box(m,p,V{.607f,.243f,.169f},soot,4,.057f);
                for(int k=-1;k<=1;k+=2)
                    ball(m,p+V{k*.139f,0,.082f},V{.107f,.079f,.039f},warm,3);
            }
        }
    }
    // Stepped orange 04 stencil on each side of the fin. Its vertices project
    // onto the curved skin instead of floating on a rectangular sign.
    if(fine) for(int side=-1;side<=1;side+=2) {
        auto stencil=[&](float x,float y)->V{
            float h=4.507f+1.42f*y;
            return foil(2,h,(.316f+.353f*(side>0?x:1.f-x))*pi*side,.027f);
        };
        auto ink=[&](float x0,float y0,float x1,float y1){
            for(int i=0;i<4;i++)for(int j=0;j<3;j++) {
                float a=x0+(x1-x0)*i/4,b=a+(x1-x0)/4;
                float u=y0+(y1-y0)*j/3,v=u+(y1-y0)/3;
                quad(base,stencil(a,u),stencil(b,u),stencil(b,v),stencil(a,v),orange);
            }
        };
        ink(0,0,.102f,1);ink(.33f,0,.425f,1);ink(.101f,.825f,.33f,1);ink(.101f,0,.33f,.175f);
        ink(.535f,.278f,.631f,1);ink(.632f,.278f,1,.447f);ink(.836f,0,.935f,1);
    }
    // Tail lamps and dark inset rear cargo ramp.
    ball(base,V{0,7.518f,-14.12f},V{.075f,.073f,.087f},C(0xff3718),3);
    ball(base,V{0,1.91f,-15.028f},V{.072f,.074f,.08f},warm,3);
    if(fine) {
        for(int i=2;i<12;i++) {
            float q=.639f;
            for(int k=0;k<9;k++) {
                float a=pi-q+2*q*k/9,b=a+2*q/9;
                quad(base,pos(profile[i],a,.029f),pos(profile[i],b,.029f),pos(profile[i+1],b,.029f),pos(profile[i+1],a,.029f),
                    k==0||k==8?dark:(i<6?soot:deep));
            }
            for(int j=-1;j<=1;j+=2) {
                rod(base,pos(profile[i],pi+j*q,.043f),pos(profile[i+1],pi+j*q,.043f),.052f,dark);
                rod(base,pos(profile[i],pi+j*(q-.109f),.051f),pos(profile[i+1],pi+j*(q-.109f),.051f),.018f,i%2==0?orange:dark);
            }
        }
    }
    // Four faired nacelles. The slightly different phase and opposite handedness
    // on the two sides keep the sampled propellers from looking mechanically linked.
    for(int k=0;k<4;k++) {
        bool outer=k%2==1;
        float x=outer?9.15f:4.35f,s=k<2?-1.f:1.f;
        float z=outer?4.91f:6.86f,y=outer?1.468f:1.381f;
        M m=base*T(s*x,y,z);
        const Ring nacelle[]={
            {-8.17f,.31f,.136f,.17f},{-7.27f,.21f,.442f,.39f},
            {-5.36f,.115f,.674f,.641f},{-3.1f,.092f,.719f,.807f},
            {-1.74f,0,.721f,.843f},{-1.324f,0,.734f,.848f},
            {-.682f,0,.72f,.813f},{-.532f,0,.689f,.764f},
            {-.405f,0,.617f,.681f},{-.297f,0,.41f,.432f},
            {-.285f,0,.046f,.046f}};
        int n=fine?26:12;
        for(int i=0;i<10;i++){
            const Ring &r=nacelle[i],&p=nacelle[i+1];
            V color=i==8?dark:i==9?soot:i==6?orange:i==7?deep:i==0?dark:cool;
            for(int j=0;j<n;j++) {
                float u=tau*j/n,v=tau*(j+1)/n;
                auto radial=[&](float a){
                    return norm(cross3(pos(p,a)-pos(r,a),V{r.rx*cosf(a),-r.ry*sinf(a),0}));
                };
                V na=radial(u),nb=radial(v);
                addQuad(m,pos(r,u),pos(r,v),pos(p,v),pos(p,u),na,nb,nb,na,color,i==0?1:0);
                if(fine && (i==1 || i==4 || i==5 || i==6 || i==8)){
                    Ring p0=r,p1=r;
                    p0.z-=.014f;p1.z+=.014f;
                    quad(m,pos(p0,u,.009f),pos(p0,v,.009f),pos(p1,v,.009f),pos(p1,u,.009f),soot,4);
                }
            }
        }
        if(fine) {
            ball(m,V{0,-.568f,-1.68f},V{.585f,.455f,1.407f},deep);
            box(m,V{0,-.664f,-.63f},V{.85f,.444f,.478f},deep,0,.11f);
            box(m,V{0,-.668f,-.373f},V{.74f,.316f,.053f},black,4,.013f);
            for(int l=0;l<5;l++)
                box(m,V{0,-.787f+l*.059f,-.341f},V{.67f,.019f,.034f},metal,1);
            for(int j=-1;j<=1;j+=2){
                for(int r=0;r<5;r++)
                    box(m,V{.712f*j,-.054f,-1.918f-r*.129f},V{.052f,.297f,.069f},soot,4);
                rod(m,V{.504f*j,-.143f,-3.216f},V{.903f*j,-.336f,-4.29f},.187f,metal,1);
                rod(m,V{.903f*j,-.336f,-4.29f},V{.917f*j,-.34f,-4.33f},.157f,black,4);
            }
            rod(m,V{0,.31f,-8.12f},V{0,.31f,-8.328f},.178f,metal,1);
            rod(m,V{0,.31f,-8.326f},V{0,.31f,-8.346f},.143f,black,4);
        }
        rod(m,V{0,0,-.402f},V{0,0,.086f},.309f,metal,1);
        float phase=s*(float(t)*tau*(3.275f+k*.0543f)+k*2.059f);
        for(int j=0;j<6;j++){
            M b=m*RZ(phase+j*pi/3);
            // Swept, pitched blades with a rolled leading edge and a contrast tip.
            auto blade=[&](float r,float edge,float camber=0.f)->V{
                float q=(r-.251f)/1.721f;
                float w=.096f+.047f*sinf(pi*q)-.036f*q*q;
                return {s*(-.135f*q*q*q+.076f*sinf(pi*q)+w*edge),r,(.098f-.079f*q)*edge+camber};
            };
            float bladeR[]={.239f,.475f,.781f,1.11f,1.472f,1.699f,1.766f,1.88f,1.972f};
            if(fine) {
                for(int r=0;r<8;r++) {
                    float lo=bladeR[r],hi=bladeR[r+1];
                    V color=r==0?deep:r==5?stripe:r==7?orange:black;
                    for(int l=-1;l<=1;l+=2){
                        quad(b,blade(lo,float(l)),blade(lo,0,.026f),blade(hi,0,.026f),blade(hi,float(l)),color);
                        quad(b,blade(hi,float(l)),blade(hi,0,-.013f),blade(lo,0,-.013f),blade(lo,float(l)),color);
                    }
                    if(r>0)quad(b,blade(lo,-1),blade(hi,-1),blade(hi,-.89f,.007f),blade(lo,-.89f,.007f),edge,1);
                }
                rod(b,V{0,.215f,0},V{0,.451f,0},.115f,dark,1);
            } else {
                quad(b,blade(.25f,-1),blade(.25f,1),blade(1.81f,1),blade(1.81f,-1),black);
                quad(b,blade(1.81f,-1),blade(1.81f,1),blade(1.97f,1),blade(1.97f,-1),stripe);
            }
        }
        ball(m,V{0,0,.087f},V{.354f,.354f,.631f},deep,1);
        if(fine) {
            rod(m,V{0,0,.085f},V{0,0,.137f},.359f,orange);
            ball(m,V{0,0,.669f},V{.105f,.105f,.083f},metal,1);
        }
    }
}
