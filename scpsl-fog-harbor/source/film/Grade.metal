#include <metal_stdlib>
using namespace metal;
struct Uniform {
    float4x4 vp,lightVP;
    float3 eye,r,u,f,sun;
    float4 data,gate,depth,focus;
    float4 lights[32];
};
struct Vert{packed_float3 pos,norm;uint col;packed_float3 rest;};
struct Out {float4 pos [[position]];float3 p,n;float3 rgb;float mat [[flat]];float3 rest;};
vertex Out projectMesh(device const Vert *v [[buffer(0)]],constant Uniform& q [[buffer(1)]],uint j [[vertex_id]]){
    Vert a=v[j];Out o;o.rest=float3(a.rest);o.p=float3(a.pos);o.n=float3(a.norm);o.pos=q.vp*float4(o.p,1.);
    o.rgb=float3(as_type<uchar4>(a.col).xyz)/255.;o.mat=float(a.col>>24);return o;
}
vertex float4 shadowMesh(device const Vert *v [[buffer(0)]],constant Uniform& q [[buffer(1)]],uint j [[vertex_id]]){
    return q.lightVP*float4(float3(v[j].pos),1);
}
vertex float4 fullscreen(uint i [[vertex_id]]){
    return float4(i==1?3.:-1.,i==2?3.:-1.,1.,1.);
}
float sq(float a){return a*a;}
float hash(float2 p){
    float3 v=fract(float3(p.xyx)*float3(.1031,.11369,.13787));
    v+=dot(v,v.yzx+19.19);return fract((v.x+v.y)*v.z);
}
float h3(float3 p){
    p=fract(p*float3(.1031,.11369,.13787));p+=dot(p,p.yzx+19.19);return fract((p.x+p.y)*p.z);
}
float n3(float3 p){
    float3 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
    float4 v=fract(dot(i,float3(.1031,.35913,.7147))+float4(.0,.1031,.35913,.46223));
    float4 a=fract((v*41.13+2.1)*v*(v+1.));
    v=fract(v+.7147);float4 b=fract((v*41.13+2.1)*v*(v+1.));
    float4 c=mix(a,b,f.z);float2 d=mix(c.xz,c.yw,f.x);return mix(d.x,d.y,f.y);
}
float fb(float3 p){
    float sum=0,amp=.53;for(int i=0;i<5;i++){sum+=amp*n3(p);p=p.zxy*2.07+float3(4.2,7.4,6.2);amp*=.49;}return sum;
}
float3 skyCol(float3 ray,float3 sun,float t){
    float a=saturate(ray.y*1.7+.08),d=saturate(dot(ray,sun));
    float3 c=mix(float3(1.6,1.87,2.04),float3(.087,.285,.6),pow(a,.56));
    return c+float3(1,.66,.33)*(.7*powr(d,17.)+4.*powr(d,150.)+28.*powr(d,1400.));
}
fragment half4 atmosphere(float4 loc [[position]],constant Uniform& q [[buffer(1)]]){
    float2 uv=loc.xy/q.data.xy;float t=q.data.z;
    float2 xy=(uv*2.-1.)*float2(q.data.x/q.data.y,-1.)*q.depth.x;
    float3 ray=normalize(q.f+xy.x*q.r+xy.y*q.u);
    float3 sun=normalize(float3(-.16,.245,-1.));
    if(q.data.w==2)sun=q.sun;
    if(q.data.w==1)sun=normalize(float3(.04,.23,1.));
    float3 bg=skyCol(ray,sun,t);
    if(q.data.w<2){
        // Two moving layers of raymarched cloud. Density decreases around the flight path.
        float3 eye=float3(.6,-.4,-t*1.6);
        float3 col=0;float trans=1.;
        float offset=hash(loc.xy);
        float ds=.43;
        for(int i=0;i<27;i++){
            float s=1.8+(i+offset)*ds;
            float3 p=eye+ray*s;
            float h=p.y+.59;
            float a=fb(p*float3(.72,1.36,.66));
            float den=saturate((a-.55-h*.195+.079*smoothstep(2.,9.,s))*6.);
            if(h>1.45)den=saturate((a-.67+.08*(h-1.45))*3.);
            if(den>.001){
                float l=saturate(.66+2.3*(a-fb((p+sun*.31)*float3(.72,1.36,.66)))+.21*h);
                float3 light=mix(float3(.158,.29,.536),float3(1.94,1.95,1.91),l);
                light+=float3(1.55,.97,.58)*powr(saturate(dot(ray,sun)),16.)*(.22+l)*.63;
                float opacity=den*.56;
                col+=light*(opacity*trans);trans*=1.-opacity;
            }
            if(trans<.01)break;
        }
        bg=col+bg*trans;
        float sunGlow=saturate(dot(ray,sun));bg+=float3(1,.79,.59)*powr(sunGlow,45.)*.63;
        if(q.data.w==1)bg*=mix(2.7,.52,smoothstep(5.2,6.92,t));
        else bg*=.364;
        bg=mix(bg,float3(.078,.184,.409),smoothstep(.014,.354,ray.y)*.52*(1.-powr(sunGlow,56.)));
    }else{
        float skyCloud=fb(ray*float3(14,20,9)+float3(.12*t,0,1.72));
        bg=mix(bg,float3(2.2,2.08,1.92),smoothstep(.46,.72,skyCloud)*.73);
    }
    return half4(half3(bg),1);
}
float pcf(depth2d<float> shadow,float3 p,float3 n,constant Uniform& q){
    constexpr sampler s(coord::normalized, filter::linear, address::clamp_to_edge, compare_func::less_equal);
    float bias=q.data.w==1?.0035:.019;
    float3 sc=(q.lightVP*float4(p+n*bias,1)).xyz;
    float2 uv=sc.xy*float2(.5,-.5)+.5;
    if(any(uv<0.)||any(uv>1.)||sc.z<0||sc.z>1)return 1.;
    float st=.82/float(shadow.get_width());float v=0;
    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)v+=shadow.sample_compare(s,uv+float2(i,j)*st,sc.z-.00017);
    return v/9.;
}
float3 beam(float3 n,float3 v,float3 l,float3 tint,float gloss,float polish,float3 a){
    float3 h=normalize(v+l);
    float nh=saturate(dot(n,h)),nl=saturate(dot(n,l)),vh=saturate(dot(h,v));
    float fres=.05+.64*powr(1.-vh,5.);
    float spe=polish*fres*(gloss+2.)*.114*powr(nh,gloss);
    return tint*(nl*a+spe*nl);
}
fragment half4 shade(Out in [[stage_in]],constant Uniform& q [[buffer(1)]],depth2d<float> shadow [[texture(0)]],texture2d<half> decal [[texture(1)]]){
    float3 p=in.p,v=normalize(q.eye-p),n=normalize(in.n);
    if(dot(v,n)<0.)n=-n;
    float3 c=in.rgb;int m=int(in.mat+.5);float t=q.data.z,mode=q.data.w;
    float dep=distance(q.eye,p);
    if(mode==2&&dep>350.){
        float3 base=powr(c,1.95);
        float h=hash(floor(p.xz*.09));
        float3 l=base*(float3(.53,.685,.85)*(.81+.19*n.y)+float3(2.2,1.53,.92)*saturate(dot(q.sun,n)));
        if(m==8&&abs(n.y)<.65){
            float2 w=float2(p.x+p.z,p.y)/float2(3.55,3.7);
            float a=step(.19,fract(w.x))*step(.31,fract(w.y));
            l*=1.-a*.47;
            if(hash(floor(w))>.91)l+=float3(.68,.365,.122)*a;
        }else if(m==9){
            float se=fb(p*float3(.051,.02,.1)+t*.3);
            float sp=abs(dot(normalize(float2(v.x,v.z)),normalize(-q.sun.xz)));
            l=base*(.64+se*.83)+float3(.18,.33,.46)*(.52+se)*.36;
            l+=float3(1.86,1.25,.91)*powr(sp,32.)*smoothstep(.33,.77,se);
        }else l*=.945+.12*h;
        float fog=1.-exp(-dep*.000141);
        return half4(half3(mix(l,float3(.75,1.12,1.53),min(.96,fog))),1);
    }
    bool print=m>=16;
    if(print){
        float2 uv=(float2(32.,16.)+saturate(in.rest.xy)*float2(1984.,224.)+float2(0,(m-16)*256))/float2(2048.,4096.);
        constexpr sampler clothS(coord::normalized, filter::linear, mip_filter::linear,address::clamp_to_edge, max_anisotropy(8));
        float ink=smoothstep(.18,.78,float(decal.sample(clothS,uv,bias(-.55)).r));
        c=mix(float3(.053,.073,.097),c,ink);
        m=5;
    }
    bool uniform=m==10;
    if(uniform)m=5;
    float3 a=c*c;
    float rough=m==5?.8:m==4?.7:m==0?.48:m==6?.42:m==1?.27:.19;
    float gloss=m==5?24.:m==1?145.:m==2?330.:m==4?39.:68.;
    float polish=m==5?.21:m==4?.4:m==1?1.38:m==2?2.8:.85;
    float scale=mode==1?1.:.145;
    float3 pp=in.rest*scale;
    float grain=h3(floor(pp*780)),streak=n3(pp*float3(130.,255.,8.));
    float pat=n3(pp*42.)*.43+n3(pp*184.)*.23+grain*.34;
    float scuff=powr(streak,10.)*.4;
    a*=.786+.39*pat;
    if(m==5){
        float weave=sin(1522.*(pp.x+pp.z)+sin(867.*pp.y))*sin(pp.y*1434.);
        a*=1.+.115*weave*saturate(2.15-dep)+.39*(fb(pp*26.)-.5)+.14*(grain-.5);
        if(uniform){
            float3 stitchPos=floor(pp*103.)/103.;
            float dye=n3(stitchPos*26.)*.23+n3(stitchPos*11.)*.47+n3(stitchPos*5.)*.3;
            float3 ink=mix(float3(.57,.6,.67),float3(1.34,1.25,1.21),smoothstep(.39,.61,dye));
            a*=ink*(.72+.13*step(.51,dye));
            a*=float3(1.14,.94,.76);
            float3 dim=step(.12,fract((pp+.008)*125.));
            float stitch=dim.x*dim.y*dim.z;
            a*=.914+.135*stitch;
            polish*=.76;
        }
    }else if(m!=2){
        a+=scuff*.13+.006*grain;
    }
    if(m==6){
        float2 f=fract(float2(p.x+p.z,p.x-p.z)*20);
        a*=.69+.4*step(.5,f.x)*step(.2,f.y);
    }
    float3 r=reflect(-v,n);
    float fres=powr(1.-saturate(dot(n,v)),3.);
    float shadowing=pcf(shadow,p,n,q);
    float3 lit=0;float k=q.gate.x;
    if(mode==3){
        float inside=q.gate.x;
        bool toy=m==12;
        float3 ambient=mix(float3(.41,.54,.7),float3(.093,.13,.198),inside);
        float3 base=mix(a,c*c,float(toy));
        lit=base*ambient*(.76+.23*n.y);
        for(int i=0;i<int(q.focus.w);i++){
            float4 where=q.lights[i*2],power=q.lights[2*i+1];
            float3 diff=where.xyz-p;
            float d=length(diff);
            if(d>where.w)continue;
            float fall=saturate(1.-sq(d/where.w));
            float att=fall*fall/(.78+11.*sq(d/where.w));
            float3 emission=power.rgb*power.rgb*power.w*att;
            lit+=beam(n,v,diff/d,emission,toy?62.:gloss,toy?.19:polish,base);
        }
        if(!toy){
            lit+=beam(n,v,normalize(float3(.26,.42,-1.)),float3(.22,.48,.83),gloss,polish,base);
            lit+=fres*float3(.025,.052,.094);
            if(m==11)lit+=c*c*1.36+float3(.18,.5,.77)*smoothstep(.35,.4,r.y)*smoothstep(.43,.38,r.y);
            if(print)lit+=base*.53;
            if(m==3)lit=c*c*3.25;
        }
        if(!bool(inside))lit+=beam(n,v,q.sun,float3(1.36,1.1,.8),55.,.43,base)*(.35+.65*shadowing);
        float fog=smoothstep(8.,55.,dep);
        return half4(half3(mix(lit,float3(.5,.69,.89),fog*.38)),1);
    }
    if(mode==1&&dep<60){
        float go=q.gate.y;
        float3 sign=mix(float3(1,.041,.009),float3(.013,1.,.516),go);
        float reach=k*smoothstep(-9.,2.2,p.z);
        float pulse=.8+.2*sin(5.65*t);
        float3 fill=float3(.044,.074,.117)*(.60+.4*n.y)+float3(.18,.276,.45)*reach;
        lit=a*fill;
        for(int i=0;i<2;i++){
            float d=i==0?-1.:1.;
            float3 L=float3(d*1.644,2.45,round((p.z+.5)/1.47)*1.47-.5)-p;
            float3 lightColor=sign*(2.26-1.21*go)*pulse+.016;
            lit+=beam(n,v,normalize(L),lightColor,gloss,polish,a)/(1.+dot(L,L)*.61);
        }
        float3 cold=normalize(float3(.8,.39,.72));
        float deckLight=smoothstep(-4.,.52,p.z)*(1.-smoothstep(1.81,3.25,p.y));
        lit+=beam(n,v,normalize(float3(-.88,.51,.5)),float3(1.05,.82,.64)*deckLight,gloss,polish,a);
        lit+=beam(n,v,normalize(float3(.33,.61,-1.)),float3(.37,.81,1.18)*(.32+.58*go),gloss,polish,a);
        if(p.z<0.&&t>7.92){
            float kick=1.-smoothstep(.22,1.1,p.y);
            lit+=a*float3(.16,.225,.346);
            lit+=beam(n,v,normalize(float3(-.48,.11,.82)),float3(.17,.53,1.1)*(.44+.77*kick),gloss,polish,a);
            lit+=beam(n,v,normalize(float3(.41,.13,-1.)),float3(2.3,.25,.052)*kick,gloss,polish,a);
            if(print)lit+=a*.37;
        }
        lit+=beam(n,v,cold,float3(.33,.56,.85)*(.27+reach*.65),gloss,polish,a);
        lit+=beam(n,v,q.sun,float3(3.04,2.49,1.96)*reach*(.034+.966*shadowing),gloss,polish,a);
        lit+=beam(n,v,normalize(float3(.11,.35,-1.)),float3(.33,.58,.81)*(.35+go*.46),gloss,polish,a);
        lit+=fres*(float3(.21,.3,.43)*(.13+reach*.37)+sign*.051);
        if(uniform)lit*=mix(.88,.43,smoothstep(-4.,1.25,p.z));
        if(m==5&&!print&&!uniform)lit*=.76;
        if(m==2){
            float area=smoothstep(.16,.83,r.z);
            float band=smoothstep(.37,.42,r.y)*smoothstep(.57,.5,r.y);
            float horizon=smoothstep(.00,.15,r.y);
            lit=lit*.25+a*(.16+area*.89+horizon*.53)+float3(.39,.625,.86)*reach*(horizon*.51+band*1.25)*area;
            lit+=sign*(1.-smoothstep(.012,.074,abs(abs(r.x)-.77)))*(.37+horizon)*.72;
            lit+=fres*float3(.51,.71,.91);
        }
        if(m==11){
            float2 proj=r.xy/max(.19,r.z);
            float edge=1.-smoothstep(.015,.05,abs(abs(proj.x)-.6));
            float line=1.-smoothstep(.003,.026,abs(proj.y-.42));
            float floorLine=1.-smoothstep(.006,.032,abs(proj.y+.24));
            float mask=smoothstep(.55,.63,r.z);
            float3 cool=float3(.42,.82,1.);
            float alt=smoothstep(-.4,.56,r.y);
            lit=.075*lit+a*(.38+.61*alt)+cool*(.013+.11*alt+.08*fres);
            lit+=cool*(.09+.24*reach)*mask*(alt+.54*line+.65*edge+.25*floorLine);
            lit+=sign*(1.-smoothstep(.011,.044,abs(abs(r.x)-.715)))*(.12+alt)*.81;
            lit+=cool*powr(saturate(dot(r,normalize(float3(-.5,.2,1.)))),210.)*(.085+reach*.89);
        }
        if(m==3)lit=powr(c,2.)*5.2;
        float fog=saturate((dep-.5f)*.018);
        lit=mix(lit,float3(.024,.040,.061)+sign*.045,fog);
    }else{
        lit=a*(float3(.338,.513,.702)*(.74+.23*n.y)+.112);
        lit+=beam(n,v,q.sun,float3(2.9,2.18,1.46),gloss,polish,a)*(.18+.82*shadowing);
        lit+=beam(n,v,normalize(float3(.82,.54,.63)),float3(.45,.58,.72),gloss,polish,a);
        lit+=float3(.55,.83,1.)*fres*(.16+.31*saturate(n.y));
        if(m==2)lit=lit*.51+skyCol(r,q.sun,t)*(.08+.22*fres)*(.6+.41*r.y);
        if(m==3)lit=c*c*7.;
        float fog=saturate((dep-8.)*(mode==1?.00107:.00076));
        lit=mix(lit,float3(1.1,1.35,1.52),fog);
    }
    return half4(half3(max(lit,0.)),1);
}
constexpr sampler linearS(coord::normalized, address::clamp_to_edge, filter::linear, mip_filter::linear);
constexpr sampler nearestS(coord::normalized, address::clamp_to_edge, filter::nearest);
float textMask(texture2d<half> atlas,float2 px,int slot,float2 center,float2 size){
    float2 x=(px-center)/size+.5;
    if(any(x<-.015)||any(x>1.015))return 0;
    float2 sp=(float2(32.,16.)+x*float2(1984,224)+float2(0,slot*256))/float2(2048,4096);
    return float(atlas.sample(linearS,sp,level(max(0.,log2(224./size.y)-.24))).r);
}
float block(float2 uv,float2 p,float2 size){
    float2 d=abs(uv-p)-size*.5;
    return 1.-smoothstep(-.45,.7,max(d.x,d.y));
}
float3 curve(float3 c){c=max(c,0.);return saturate((c*(2.51*c+.03))/(c*(2.43*c+.59)+.14));}
float3 beautyAt(texture2d<half> tex,float2 uv,float l=0.){return float3(tex.sample(linearS,uv,level(l)).rgb);}
float getZ(depth2d<float> z,float2 uv,constant Uniform& q){
    return q.depth.z/max(.000001,q.depth.y-z.sample(nearestS,uv));
}
kernel void finish(constant Uniform& q [[buffer(0)]], device uchar4 *out [[buffer(1)]],
    texture2d<half> beauty [[texture(0)]],depth2d<float> depth [[texture(1)]],texture2d<half> atlas [[texture(2)]],
    texture2d<half,access::read_write> accum [[texture(3)]],uint2 id [[thread_position_in_grid]]){
    float2 res=q.data.xy,uv=(float2(id)+.5)/res,dc=uv-.5;
    float t=q.data.z,mode=q.data.w;
    float2 xy=dc*float2(1.777,1);
    float lens=dot(xy,xy);
    float2 coord=dc*(.981+.021*lens)+.5;
    if(mode==3)coord=uv;
    float dep=getZ(depth,coord,q);
    float coc=clamp(abs(1.-q.focus.x/dep)*q.focus.y*2.65,0.,2.55);
    float2 ca=dc*.0038*lens;
    float3 c=beautyAt(beauty,coord,coc);c.r=beautyAt(beauty,coord+ca,coc).r;c.b=beautyAt(beauty,coord-ca,coc).b;
    if(mode==3)c=beautyAt(beauty,coord);
    float grain=hash(float2(id)+floor(t*30.)*float2(35.1,277.7));
    if(dep<120){
        float size=clamp(.112/dep,.0021,.025);
        float occult=0.,scale=mode==1?.18:1.31;
        float2 dir=float2(sin(grain*6.283),cos(grain*6.283));
        for(int j=0;j<12;j++){
            float2 ofs=dir*size*float2(.5625,1.)*(.18+float(j)*.068);
            float a=getZ(depth,coord+ofs,q),b=getZ(depth,coord-ofs,q);
            float wt=1.-smoothstep(.52,1.8,max(abs(a-dep),abs(b-dep))/scale);
            occult+=saturate((2.*dep-a-b)/scale*8.-.009)*wt;
            dir=float2(.362*dir.x-.932*dir.y,.932*dir.x+.362*dir.y);
        }
        c*=1.-.59*occult/12.;
    }
    float lod=log2(res.x/1920.);
    float3 h1=beautyAt(beauty,coord,3.3+lod),h2=beautyAt(beauty,coord,5.5+lod),h3=beautyAt(beauty,coord,7.+lod);
    c+=max(h1-.74,0.)*.079+max(h2-.68,0.)*.064+max(h3-.68,0.)*.044;
    float3 flare=0.;
    for(int i=-5;i<=5;i++){
        float2 x=coord+float2(i*.025,.0);
        flare+=max(beautyAt(beauty,x,4.35+lod)-1.03,0.)*(.12-.019*abs(float(i)));
    }
    c+=flare*float3(.066,.121,.236);
    if(mode==0){
        float3 d=normalize(float3(-.16,.245,-1.));
        float2 sun=.5+float2(dot(q.r,d),-dot(q.u,d))/(dot(q.f,d)*q.depth.x*float2(3.55556,2.));
        float speed=q.focus.z;
        float2 dir=dc*(.014*speed+.002*abs(q.focus.w));
        float3 trails=0.;
        for(int i=1;i<=6;i++)trails+=beautyAt(beauty,coord-dir*(i/6.),.2);
        c=mix(c,trails/6.,.42*saturate(speed));
        float2 delta=(uv-sun)*float2(1.777,1);
        float l=length(delta);
        float strength=(1.-smoothstep(1.86,2.7,t))*.55;
        c+=strength*float3(1.1,.71,.32)*(.24*exp(-8.*l)+.16*exp(-abs(delta.y)*128.)*exp(-abs(delta.x)*3.1));
        c+=strength*float3(.09,.175,.26)*exp(-abs(l-.527)*37.);
    }
    float pull=mode==3?0.:smoothstep(17.78,18.35,t)*(1.-smoothstep(18.37,18.67,t));
    if(pull>0.001){
        for(int j=1;j<=6;j++)c+=beautyAt(beauty,coord+dc*float(j)*.027*pull,1.)*(.15*pull);
        c+=float3(.81,.922,1.)*powr(pull,4.)*6.4;
    }
    // Fine motes carried towards the open ramp catch the warning lights.
    if(mode==1&&t>4.65&&t<18.12){
        float draft=smoothstep(4.65,6.29,t);
        for(int j=0;j<3;j++){
            float d=.58+.46*float(j);
            float2 flow=float2((t-5.)*(.046+.02*j),.083*t);
            float2 pt=xy*d*(14.-3.*j)+flow;
            float2 cell=floor(pt);
            float2 off=float2(hash(cell+float2(j,6)),hash(cell+float2(127,j)));
            float2 diff=fract(pt)-(.13+.74*off+.044*sin(float2(t*3.2,t*2.5)+off*8.));
            float br=powr(hash(cell+float2(33.,j)),4.)*.19;
            float spot=exp(-dot(diff,diff)*float(3250-1040*j));
            c+=br*spot*draft*float3(1.,.89,.72)*smoothstep(.47,2.,dep);
        }
    }
    float fadeIn=smoothstep(2.996,3.36,t);
    float exposure=mode==1?(mix(.40,.65,q.gate.x)*mix(.11,1.,fadeIn)):.75;
    if(mode==1&&t>=7.92)exposure*=mix(.89,1.1,smoothstep(7.92,9.13,t));
    if(mode==0)exposure*=1.-.965*smoothstep(2.845,3.,t);
    c*=exposure*(1.-.49*smoothstep(.016,1.13,lens));
    if(mode==1){
        c*=mix(.82,1.,smoothstep(9.,12.,t));
        c*=1.-.38*smoothstep(.12,.81,lens);
    }
    if(mode==2)c*=.85;
    c=curve(c);
    c=mix(float3(dot(c,float3(.235,.677,.088))),c,.9);
    c=powr(max(c,0.),float3(.47,.458,.45));
    c=max(0.,c*1.055-.047)+float3(.007,.012,.019);
    float2 px=uv*float2(1920.,1080.);
    float3 paper=float3(.983,.957,.876),ink=float3(.024,.064,.103);
    if(mode==2&&t>18.45&&dep>280){
        float a=smoothstep(18.49,18.87,t)*(1.-smoothstep(21.09,21.48,t));
        float s=.79+.232*smoothstep(18.48,19.68,t)+.067*(t-19.68);
        float2 pos=float2(960,318.-(1.-a)*38.);
        float2 p=(px-pos)/s;
        p.x+=p.y*.104;
        float tx=textMask(atlas,p,0,float2(0,0),float2(710,310));
        float3 shade=mix(c,ink,.26*a*smoothstep(650.,143.,length(p*float2(.72,1))));
        float shadow=textMask(atlas,p-float2(2,4),0,float2(0,0),float2(710,310));
        c=mix(shade,ink,shadow*.38*a);
        c=mix(c,paper,a*tx);
        float seal=block(p,float2(386,-49),float2(49,61));
        c=mix(c,float3(.89,.213,.10),seal*a);
        c=mix(c,paper,textMask(atlas,p,14,float2(386,-49),float2(32,31))*a);
        float2 fp=px-float2(960,784);
        c=mix(c,ink,.23*a*smoothstep(445.,60.,abs(fp.x))*smoothstep(112.,6.,abs(fp.y)));
        c=mix(c,paper,a*textMask(atlas,fp,1,float2(0),float2(357,27)));
    }
    c+=(grain-.5)*.029;
    if(mode!=3)c*=1.-smoothstep(21.16,21.5,t);
    float sample=q.gate.z,total=q.gate.w;
    if(sample>0)c+=float3(accum.read(id).rgb);
    if(sample<total-1){accum.write(half4(half3(c),1),id);return;}
    out[id.x+id.y*uint(res.x)]=uchar4(uchar3(saturate(c/total)*255.+.5),255);
}
