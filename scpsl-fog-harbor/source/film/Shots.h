#pragma once
#include "Shapes.h"
#include "Crew.h"
#include "Set.h"
#include "Airframe.h"
#if __has_include("Harbor.h") && !defined(OMIT_HARBOR)
#include "Harbor.h"
#else
void harbor(){}
#endif
struct Uniform {
    M vp,lightVP;
    V eye,r,u,f,sun;
    F data,gate,depth,focus;
    F lights[32];
};
M transposeCam(V eye,V x,V y,V z){
    return simd_transpose(frame(x,y,z,V{0,0,0}))*T(-eye);
}
void view(Uniform& q,V eye,V at,float fov,float roll,float near=.03f,float far=40000){
    V forward=simd_normalize(at-eye),x=simd_normalize(simd_cross(forward,V{0,1,0})),y=simd_cross(x,forward);
    q.eye=eye;q.r=x*cosf(roll)+y*sinf(roll);q.u=y*cosf(roll)-x*sinf(roll);q.f=forward;
    float s=tanf(fov*pi/360),a=far/(far-near),b=near*a;
    q.depth={s,a,b,near};
    M proj={{{1/(s*(q.data.x/q.data.y)),0,0,0},{0,1/s,0,0},{0,0,a,1},{0,0,-b,0}}};
    q.vp=proj*transposeCam(eye,q.r,q.u,q.f);
}
void ortho(Uniform& q,V pos,V sun,float extent){
    V dir=-simd_normalize(sun),x=simd_normalize(simd_cross(dir,V{0,1,0})),y=simd_cross(x,dir);
    q.sun=-dir;q.lightVP=S(1/extent,1/extent,1/(extent*3.0f))*transposeCam(pos-dir*extent*1.5f,x,y,dir);
}
static void shoot(Uniform& q,float t,int w,int h){
    float gate=sm(4.66,7.37,t),go=sm(12.64,12.83,t);
    float jit=.002f*sinf(16.3f*t)+.0019f*cosf(33.4f*t);
    q.data={float(w),float(h),t,(t<3?0.f:t<18.36f?1.f:2.f)};
    q.gate={gate,go,0,0};q.focus={20,0,0,0};
    if(t<3){
        // The fuselage settles twice. The shutter, props and cloud field stay live.
        auto step=[&](float begin,float end,float kick){
            float x=sat((t-begin)/(end-begin));
            float s=x*x*x*(x*(x*6-15)+10);
            float overshoot=t>end?expf(-(t-end)*17)*sinf((t-end)*29)*kick:0;
            return s+overshoot;
        };
        float open=sm(-.12f,.55f,t),one=step(.93,1.32,.067),two=step(1.82,2.34,.042),close=sm(2.68,3.03,t);
        auto push=[&](float a,float b){
            float k=sat((t-a)/(b-a));
            return 16*sq(k*(1-k));
        };
        float impact=push(.93,1.32)+1.25f*push(1.82,2.34)+1.9f*push(2.68,3.03);
        float travel=sm(0,.56,t);
        // Work in log distance to keep the push legible all the way to the nose.
        float range=expf(logf(111.f)-.325f*open-1.023f*one-1.299f*two-2.97f*close-.036f*t);
        float z=14+range;
        float vFov=39.4f-1.5f*open-7.5f*one-1.9f*two+8.24f*close;
        float center=1.37f-.48f*open-.72f*one-.42f*two-.34f*close;
        float x=blend(4.58f,1.82f,travel)-2.4f*one+.72f*two-.154f*close;
        float pitch=blend(-3.8f,-1.75f,open)+2.15f*one-.66f*two-.331f*close;
        float jar=0;for(float mark:{1.30f,2.313f,2.88f}){
            float dt=t-mark;
            if(dt>=0)jar+=sinf(dt*50)*expf(-dt*14);
        }
        float bank=-.128f+.109f*open+.047f*one-.043f*two+.013f*sinf(3*t)+.019f*jar;
        V target={.07f*jar,center+.084f*jar,5+6*one+2.78f*two+.21f*close};
        view(q,V{x,pitch,z},target,vFov,bank+jit*.45f,.044f);
        ortho(q,V{0,1,0},V{-.40f,.46f,-.82f},21.5f);
        float yaw=(1.f-.82f*open)*.105f-.018f*two;
        aircraft(RZ(.059f*cosf(2.88f*t)*(1-.62f*two))*RY(yaw),t,0);
        q.focus={range+.52f,.12f,impact,jar};
        if(t<.96f)for(float d:{-1.f,1.f}){
            float dist=47.f-t*66+(d>0?9.f:0);
            M m=T(d*(13.6f+10*t),d*(4.8f-1.4f*t)-2,z-dist)*RY(.32f*d)*RZ(.69f*d)*S(.65f,.65f,.65f);
            aircraft(m,t*.91,1);
        }
        return;
    }
    if(t>=18.36f){
        float p=sat((t-18.36f)/3.14f),z=p*260;
        float dist=23+14*sm(0,.4,p)+30*p;
        view(q,V{sinf(pi*p)*-4.2f,dist*(.218f+.09f*p),z-dist},V{0,1.2f,z},42-.9f*p,.026f*sinf(p*4.6f),1.1f);
        ortho(q,V{0,1,z},V{-.63f,.46f,.62f},22);
        aircraft(T(0,0,z)*RZ(.065f*sinf(p*4.2f))*RX(-.018f)*RY(-.042f*sinf(p*5)),t,0);
        for(float d:{-1.f,1.f}){
            float ix=sm(.24,.9,p);
            M m=T(d*(32+75*ix),-12-ix*16,z+24*ix-10)*RY(d*.43f)*RZ(-d*.64f)*S(.391,.391,.391);
            aircraft(m,t*.83,1);
        }
        return;
    }
    ortho(q,V{0,1,-2.44f},V{-.62,.38,1},7.75f);
    bay::cabin(t,gate,go);
    if(t>=12.68f){
        // Keep the upper tail and side fairings, leaving the cargo opening clear.
        aircraft(T(0,1.95f,-5.88f)*RY(pi)*S(1.31f,1.10f,1.08f),t,2);
        for(float d:{-1.f,1.f}){
            M body=S(d,1,1);
            box(body,V{2.036,1.255,-.19},V{.28,2.56,.51},bay::gun,0,.063);
            box(body,V{2.03,1.21,.11},V{.145,2.18,.093},bay::blk,4,.031);
            for(int l=0;l<8;l++)box(body,V{2.039f,.225f+l*.239f,.164f},V{.111,.038,.017},l<2?bay::orange:bay::gun,1);
            box(body,V{2.214,.744,-.471},V{.178,1.52,.336},bay::shell,0,.043);
        }
        for(int j=0;j<64;j++){
            float a=j*2*pi/64,b=(j+1)*2*pi/64;
            auto ring=[](float a,float k){float x=cosf(a),y=sinf(a);
                return blend(V{1.87f*spow(x,.51f),1.425f+1.468f*spow(y,.51f),.0f},
                             V{2.954f*x,2.055f+2.48f*y,-.48f},k);};
            quad(I,ring(a,0),ring(a,1),ring(b,1),ring(b,0),j%3?bay::shell*.59f:bay::gun*.56f,0);
            quad(I,ring(a,.08f)+V{0,0,.012},ring(a,.13f)+V{0,0,.012},ring(b,.13f)+V{0,0,.012},ring(b,.08f)+V{0,0,.012},bay::blk);
            rod(I,ring(a,.32f),ring(a,.32f)+V{0,0,.031},.031,bay::steel,1);
        }
    }
    if(t<7.92f){
        float p=sat((t-3)/4.92f),p1=sm(3,4.89,t),p2=sm(4.4,7.93,t);
        float pivot=sm(5.77f,7.90f,t);
        V eye={.17f-.57f*sinf(p*3.55f)-.71f*pivot,.82f-.515f*p1+1.114f*p2,-10.87f+9.24f*(1-sq(1-p*.827f))};
        V at={-.196f+.25f*sinf(p*3.68f)-.65f*pivot,2.81f-1.68f*p1+.323f*p2,1.67f-1.83f*pivot};
        view(q,eye,at,63-11*p-9*pivot,-.191f+.223f*p1+.052f*sinf(6.24f*p)+jit,.035);
        q.focus={simd_length(eye-at)-.4f,.56f,0,0};
        crew::person(4,t);
        if(t>5.6f){
            aircraft(T(11-7*(t-5.6f),1+6*sinf(t),117)*RY(pi-.125f)*RZ(.31f),t,1);
            aircraft(T(-40+12*(t-6.3f),-7,155)*RY(pi+.05f)*RZ(-.21f),t,1);
        }
        return;
    }
    for(int i=0;i<4;i++)crew::person(i,t);
    if(t<8.87f){
        // Cut on the first boot striking the deck. Run the lens along the floor.
        float x=sat((t-7.92f)/.95f),s=sm(0,1,x);
        V lead=crew::place(1,t);
        V eye={-.958f+.72f*s,.109f+.065f*x+.009f*sinf(13.8f*t),lead.z+.907f+.415f*x};
        V at={-.53f+.286f*s,.155f+.322f*sm(.39,1,x),lead.z};
        view(q,eye,at,49+10*s,.077f-.114f*s+jit*2,.021);
        q.focus={simd_length(eye-at)-.04f,.95f,0,0};
    }else if(t<10.78f){
        // A wide medium shot compresses into a reaction at the headset.
        float x=sat((t-8.87f)/1.91f),move=sm(.025f,1.f,x),tilt=sm(0.f,.63f,x);
        V lead=crew::place(1,t);
        float x0=.331f-.713f*move;
        V eye={x0,1.014f+.576f*tilt+.02f*sinf(t*6.91f),lead.z+2.92f-2.146f*move};
        V at={-.137f-.326f*move,1.13f+.397f*tilt+.036f*move,lead.z+.07f};
        view(q,eye,at,47-6.5f*move,.071f-.127f*move+jit,.02);
        q.focus={simd_length(eye-at)-.074f,1.27f,0,0};
    }else if(t<12.68f){
        // Reverse angle on the second captain as he checks the line.
        float p=(t-10.78f)/1.90f,a=sm(-.18,1.2,p);
        V lead=crew::place(2,t);
        V eye={.012f+1.112f*a,1.50f+.185f*sinf(p*3.1f),lead.z+1.1f-.51f*a};
        V at={lead.x-.062f+.10f*p,1.50f-.142f*sinf(p*3.7f)+.028f*p,lead.z+.06f};
        view(q,eye,at,42.5f+4.3f*p,-.064f-.07f*sinf(4*p)+jit,.024);
        q.focus={simd_length(eye-at)-.079f,1.26f,0,0};
    }else if(t<14.37f){
        float p=(t-12.68f)/1.69f,a=sm(-.14,1.15,p);
        V lead=crew::place(1,t);
        V eye={1.485f-2.89f*a,2.752f-.855f*sm(.42,1.13,p),lead.z+1.208f+.643f*sinf(pi*p)};
        V at={-.092f,1.143f+.172f*p,lead.z-.167f};
        view(q,eye,at,61-12*p,-.174f+.246f*a+jit);
        q.focus={simd_length(eye-at),.84f,0,0};
    }else{
        float p=sat((t-14.37f)/3.18f),a=1-powf(1-sat(p*1.71f),2.14f),pull=sat((t-17.55f)/.81f);
        float dist=.743f+1.77f*a+.065f*p+26*powf(pull,2.78f);
        V lead=crew::place(1,t);
        V eye={-.518f+.423f*a+.254f*p,1.199f-.738f*a+.159f*p+1.64f*pull,lead.z+dist};
        V at={-.217f+.196f*a+.041f*p,1.514f-.535f*a-.035f*p+.055f*pull,lead.z};
        view(q,eye,at,55-7.2f*a-1.45f*p+pull*12,.068f-.069f*a+.005f*sinf(5*t)+jit*.41f,.029);
        q.focus={dist-.095f,1.19f-.7f*a,0,0};
    }
}
