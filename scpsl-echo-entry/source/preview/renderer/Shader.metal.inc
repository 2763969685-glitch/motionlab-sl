R"shader(
#include <metal_stdlib>
using namespace metal;

struct Params { uint w,h,nLight,frame;float aspect,slope,exposure,ao; };
struct Pose { float4 p,q; };
struct Vertex { float3 p,n,rgb; uint group; float polish,glow,pad; };
struct Lamp { float4 center,rgb; };
struct Interpolants {
    float4 pos [[position]];
    float3 world;
    float3 local;
    float3 n;
    float3 ink [[flat]];
    float2 mat [[flat]];
};
struct GBuffer {
    half4 color [[color(0)]];
    half4 normal [[color(1)]];
};
float3 rotateVertex(float4 r,float3 p){return p+2.f*cross(r.xyz,cross(r.xyz,p)+r.w*p);}

vertex Interpolants vertexStage(uint id [[vertex_id]],const device Vertex *vertices [[buffer(0)]],
    const device Pose *objects [[buffer(1)]],constant Params &u [[buffer(2)]]) {
    Vertex input=vertices[id];Pose obj=objects[input.group];
    Interpolants a;
    float3 p=rotateVertex(obj.q,input.p)+obj.p.xyz;
    float z=(p.z-.1f)*(130.f/129.9f);
    a.pos=obj.p.w==0.f?float4(0,0,-1,1):float4(p.x/(u.slope*u.aspect),p.y/u.slope,z,p.z);
    a.local=input.p;a.world=p;a.n=rotateVertex(obj.q,input.n);
    a.ink=pow(input.rgb,float3(2.15f));
    a.mat=float2(input.polish,input.glow);
    return a;
}
float3 direct(float3 l, float3 n,float3 v,float3 base,float3 tint,float k) {
    float ndl=saturate(dot(n,l));
    float spec=saturate(dot(n,normalize(l+v)));
    float sharp=powr(spec,52.f+100.f*k);
    float wide=powr(spec,14.f);
    float3 reflected=mix(float3(.72f),base,.22f);
    return tint*ndl*(base+reflected*(wide*.065f+sharp*k*.26f));
}
float3 keyLight(){return normalize(float3(-.67f,.89f,-.46f));}
float3 lightProjection(float3 pt, int cascade){
    float3 l=keyLight(),x=normalize(cross(l,float3(0,1,0))),y=cross(x,l);
    pt.z-=cascade==0?1.27f:6.2f;
    float extent=cascade==0?1.9f:15.2f;
    return float3(dot(pt,x)/extent,dot(pt,y)/extent,.5f-dot(pt,l)/128.f);
}
vertex float4 shadowStage(uint id [[vertex_id]],const device Vertex *vertices [[buffer(0)]],
    const device Pose *objects [[buffer(1)]],constant int &cascade [[buffer(2)]]){
    Vertex a=vertices[id]; Pose obj=objects[a.group];
    if(obj.p.w==0.f)return float4(0,0,-1,1);
    return float4(lightProjection(rotateVertex(obj.q,a.p)+obj.p.xyz,cascade),1);
}
float softShadow(float3 p, float3 n, int cascade, depth2d<float> map){
    constexpr sampler cmp(coord::normalized,address::clamp_to_edge,filter::linear,compare_func::less_equal);
    float3 pr=lightProjection(p+n*(cascade==0?.0013f:.0104f),cascade);
    float2 uv=pr.xy*float2(.5f,-.5f)+.5f;
    float lit=0.f;
    for(int i=0;i<9;++i){
        float a=float(i)*2.39996f;
        float2 d=float2(cos(a),sin(a))*sqrt(float(i))*.00044f;
        lit+=map.sample_compare(cmp,uv+d,pr.z-.000002f);
    }
    return lit/9.f;
}
float beyondEdge(float3 p,int level){
    float2 c=abs(lightProjection(p,level).xy);
    return smoothstep(.81f,.99f,max(c.x,c.y));
}
fragment GBuffer fragmentStage(Interpolants a [[stage_in]],const device Lamp *lamps [[buffer(0)]],
    constant Params &u [[buffer(1)]],depth2d<float> nearShadow [[texture(0)]],
    depth2d<float> farShadow [[texture(1)]]) {
    GBuffer o;
    float3 n=normalize(a.n),v=normalize(-a.world);
    if(dot(n,v)<0.f)n=-n;
    float fresnel=powr(1.f-saturate(dot(n,v)),4.f);
    float3 r=reflect(-v,n);
    float3 base=a.ink;
    float edge=beyondEdge(a.world,0);
    float lit=1.f;
    if(edge>0.f)lit=mix(softShadow(a.world,n,1,farShadow),1.f,beyondEdge(a.world,1));
    if(edge<1.f)lit=mix(softShadow(a.world,n,0,nearShadow),lit,edge);
    // Fine surface variation in object space, attenuated before it aliases.
    float3 uvw=a.local*float3(130.f,360.f,137.f);
    float grain=sin(uvw.x*.37f+uvw.y*3.17f+sin(uvw.z*.315f))*cos(uvw.x+uvw.z+uvw.y*.311f);
    base*=1.f+grain*.054f*saturate(1.25f-.62f*a.world.z);
    float k=a.mat.x;
    float3 ambient=mix(float3(.14f,.15f,.19f),float3(.38f,.48f,.62f),.5f+.5f*n.y);
    float3 reflected=mix(float3(.034f,.058f,.082f),float3(.22f,.33f,.5f),saturate(.5f+.52f*r.y));
    // Cool overhead diffusion with a restrained warm edge at grazing angles.
    float fres=(.012f+.25f*fresnel)*k;
    float3 color=base*ambient+reflected*fres;
    // An oblique ceiling reflection rolls over the laminate as it tilts.
    float edgeBand=dot(r,normalize(float3(.87f,.40f,.13f)))+.025f;
    float strip=(1.f-smoothstep(.0f,.23f,abs(edgeBand)))*(1.f-smoothstep(.0f,.09f,abs(edgeBand)*.58f));
    strip*=.24f+.76f*smoothstep(.12f,.5f,r.y+.52f);
    float facing=1.f-saturate(dot(n,v));
    color+=(float3(.63f,.8f,1.f)*k*strip*(.024f+.11f*facing)+
        float3(1.f,.69f,.44f)*powr(saturate(dot(r,normalize(float3(.58f,.41f,-.85f)))),36.f)*.038f)
        *(.38f+.62f*saturate(2.f-a.world.z));
    color+=direct(keyLight(),n,v,base,float3(.48f,.54f,.61f),k)*lit;
    color+=direct(normalize(float3(.82f,.28f,.63f)),n,v,base,float3(.37f,.26f,.21f),k);
    for(uint i=0;i<u.nLight;++i){
        Lamp lamp=lamps[i];
        float3 delta=lamp.center.xyz-a.world;
        float d2=dot(delta,delta);
        float f2=d2/(lamp.center.w*lamp.center.w);
        if(f2<1.f){
            float att=1.f-f2;
            att=att*att/(.65f+11.f*f2);
            float3 radiance=pow(lamp.rgb.xyz,float3(1.75f))*(att*lamp.rgb.w);
            float3 l=delta*rsqrt(max(.00001f,d2));
            color+=direct(l,n,v,base,radiance,k)+base*radiance*.09f;
        }
    }
    color*=.66f+.34f*lit;
    color+=1.14f*base*a.mat.y;
    o.color=half4(half3(color),half(a.world.z));
    o.normal=half4(half3(n),half(a.mat.y));
    return o;
}

float hash(float2 pt){return fract(52.982f*fract(dot(pt,float2(.06711056f,.00583715f))));}
kernel void occlude(texture2d<half,access::write> hdr [[texture(0)]],texture2d<half,access::read> raw [[texture(1)]],
    texture2d<half,access::read> normals [[texture(2)]],constant Params &u [[buffer(0)]],uint2 id [[thread_position_in_grid]]) {
    const uint2 size=uint2(raw.get_width(),raw.get_height());
    const float2 xy=float2(id)+.5f;
    const float2 slope=float2(2,-2)*u.slope/size.y;
    float3 ray=float3((xy-.5f*float2(size))*slope,1);
    float3 haze=mix(float3(.34f,.43f,.54f),float3(.077f,.149f,.246f),smoothstep(-.28f,.65f,ray.y));
    float4 value=float4(raw.read(id));
    if(value.w<.0001f){hdr.write(half4(half3(haze),1),id);return;}
    float4 axis=float4(normals.read(id));
    float3 n=normalize(axis.xyz);
    float z=value.w;
    float radius=clamp(z*.075f,.048f,.98f);
    float reach=min(.07f*size.y,radius/(slope.x*z));
    float bias=.0007f*z;
    float angle=6.2831853f*hash(float2(id));
    float2 dir=float2(cos(angle),sin(angle));
    float obscurity=0.f;
    // Reconstruct each sampled position on the true perspective ray.
    for(int j=0;j<15;++j){
        float a=(float(j)+.82f)/15.f;
        float2 at=xy+dir*max(1.f,reach*a*a);
        uint2 point=uint2(clamp(floor(at),float2(0),float2(size-1)));
        float z2=float(raw.read(point).w);
        float3 delta=ray*(z2-z)+float3((float2(point)-float2(id))*slope*z2,0.f);
        float d2=dot(delta,delta);
        float cosTheta=saturate((dot(n,delta)-bias)*rsqrt(max(1.e-12f,d2))-.055f);
        obscurity+=cosTheta*saturate(1.f-d2/(radius*radius));
        dir=float2(-.737369f*dir.x-.67549f*dir.y,.67549f*dir.x-.737369f*dir.y);
    }
    float contact=clamp(1.f-.164f*obscurity*u.ao,.39f,1.f);
    float3 color=value.xyz*mix(contact,1.f,saturate(axis.w*.78f));
    float fog=1.f-exp(-powr(max(.00001f,z-.45f)*.017f,1.44f));
    color=mix(color,haze,fog*.74f);
    hdr.write(half4(half3(color),half(z)),id);
}

float3 film(float3 x){
    x=max(x,0.f);
    // Soft shoulder and a small chroma-preserving term for coloured inlays.
    float3 y=(x*(2.51f*x+.03f))/(x*(2.43f*x+.59f)+.14f);
    float high=max(max(x.r,x.g),x.b);
    y=mix(y,x/(high+.25f),.12f);
    return pow(saturate(y),float3(.454545f));
}
kernel void resolve(texture2d<half,access::sample> hdr [[texture(0)]],constant Params &u [[buffer(0)]],
    device uchar4 *rgba [[buffer(1)]],uint2 id [[thread_position_in_grid]]) {
    constexpr sampler s(coord::normalized,address::clamp_to_edge,filter::linear,mip_filter::linear);
    float2 xy=float2(id)+.5f;
    float2 uv=xy/float2(u.w,u.h);
    float4 sample=float4(hdr.sample(s,uv,level(0.f)));
    float3 c=sample.rgb;
    float mipAdjust=log2(float(hdr.get_height())/720.f);
    float defocus=smoothstep(6.f,42.f,sample.w);
    float3 misted=float3(hdr.sample(s,uv,level(max(0.f,1.32f+mipAdjust))).rgb);
    c=mix(c,misted,defocus*.81f);
    float3 soft=0.f;
    for(int i=0;i<3;++i){
        float m=2.f+float(i)*1.54f+mipAdjust;
        float3 x=float3(hdr.sample(s,uv,level(m)).rgb);
        soft+=x*smoothstep(.16f,.86f,max(max(x.r,x.g),x.b));
    }
    c=c+.075f*soft;
    float3 glow=float3(hdr.sample(s,uv,level(5.65f+mipAdjust)).rgb);
    c+=max(glow-float3(.82f,.82f,.83f),0.f)*.12f;
    c/=1.f+.062f*max(max(glow.x,glow.y),glow.z);
    float vignette=saturate(dot(uv-.5f,uv-.5f)*1.94f);
    c*=.89f-.24f*vignette*vignette;
    c=film(c*u.exposure);
    c+=(hash(xy+float(u.frame%17)*41.32f)-.5f)*.007f;
    rgba[id.y*u.w+id.x]=uchar4(uchar3(saturate(c)*255.f+.5f),255);
}
)shader"
