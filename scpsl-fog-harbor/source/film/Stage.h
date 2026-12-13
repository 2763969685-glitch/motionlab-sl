#pragma once
#include <cstdlib>

// StudioExport writes one record for each visible toy, light and dummy.
// Right-handed render coordinates differ from Unity only in the sign of Z.
namespace replay {
struct Record {
    int type;
    Packed at, axis[3];
    float r,g,b,alpha,amount,heading;
};
static_assert(sizeof(Record)==76);
static V xyz(Packed p){return {p.x,p.y,-p.z};}
using Tape=std::vector<std::vector<Record>>;
Tape read(const char *path){
    auto *file=fopen(path,"rb");
    if(!file){perror(path);exit(12);}
    auto block=[&](void *dst,size_t n){if(fread(dst,1,n,file)!=n){fprintf(stderr,"Incomplete staging data\n");exit(13);}};
    int n=0;block(&n,4);if(n!=645)exit(14);
    Tape footage(n);
    for(auto &frame:footage){
        int count;block(&count,4);if(count<1||count>2000)exit(15);
        frame.resize(count);
        block(frame.data(),count*sizeof(Record));
    }
    fclose(file);return footage;
}
void standIn(const Record& r,float t){
    int ix=r.type-4;
    auto s=crew::styles[ix]; V p=xyz(r.at);
    int order=ix==1?0:ix==2?1:ix==0?2:3;
    float start=7.91f+order*.32f,last=13.65f+order*.23f;
    float walking=sm(start,start+.52f,t)*(1-sm(last-.51f,last,t));
    float phase=(t-start)*(5.25f+.1f*ix)+ix*1.47f;
    float pitch=r.amount*pi/180;
    M root=T(p)*RY((180.-r.heading)*pi/180)*S(.942,1.045,.993);
    M torso=root*RY(-.076f*cosf(phase)*walking)*RX(.039f+.06f*walking);
    crew::jacket(torso,s,ix,t);
    M head=torso*T(0,.609f,.01f)*RX(pitch-.032f-.048f*walking);
    crew::helmet(head,s,ix);
    for(float d:{-1.f,1.f}){
        crew::arm(torso,s,ix,d,-cosf(phase)*.34f*d*walking-.12f,.47f,0,t);
        crew::leg(root*T(0,-.933f,0),s,d,phase+(d==1?0:pi),walking,.933f,.047f*(1-walking));
    }
}
static void project(const Tape &shots,Uniform& q,float t,int w,int h){
    int idx=std::clamp(int(t*30),0,int(shots.size())-1);
    q.data={float(w),float(h),t,3};
    bool interior=t>=3&&t<18.3665f;
    q.gate={interior?1.f:0.f,t>=12.68f?1.f:0.f,0,0};
    view(q,V{0,0,0},V{0,0,-1},62,0,.038f,125);
    ortho(q,V{0,0,-4},V{-.36f,.61f,.48f},interior?8.f:18.f);
    q.focus={3.2f,0,0,0};
    int li=0;
    for(auto &r:shots[idx]){
        auto p=xyz(r.at);
        V col={r.r,r.g,r.b};
        if(r.type==3){
            if(li>=16)exit(16);
            q.lights[li*2]=simd_make_float4(p,r.heading);
            q.lights[li*2+1]=simd_make_float4(col,r.amount);li++;
        }else if(r.type>=4)standIn(r,t);
        else{
            if(r.alpha<.20f)continue; // Translucent propeller discs have no opaque depth in the replay.
            V right=xyz(r.axis[0]),up=xyz(r.axis[1]),forward=xyz(r.axis[2]);
            V size={simd_length(right),simd_length(up),simd_length(forward)};
            M m=frame(right/size.x,up/size.y,forward/size.z,p);
            int mat=12;
            if(r.type==0)box(m,V{0,0,0},size,col,mat);
            if(r.type==1)ball(m,V{0,0,0},.5f*size,col,mat);
            if(r.type==2)rod(m,V{0,-size.y,0},V{0,size.y,0},size.x*.5f,col,mat);
        }
    }
    q.focus.w=li;
}
}
