// The coast extends in (-Z). Its field stores height in metres, shadowed
// direct sun, snow coverage, and rock albedo. No screen-space backplate.
uniform sampler2D terrain;
uniform mat4 escortView[2];

vec4 topo(vec2 p, float lod) {
    return textureLod(terrain, p/vec2(384.,288.)+vec2(.5,0.), lod);
}

vec3 coastline(vec3 v) {
    float t=editTime-18.20;
    vec3 dir = vec3(v.xy,-v.z)/max(.001,-v.z);
    vec3 origin=vec3(-1.7*sin(.5*t),2.93+2.47*(1.-pow(1.-min(1.,t/2.8),3.)),5.8*t);
    vec2 stepDir=dir.xz;
    float skyF=smoothstep(-.10,.46,v.y);
    vec3 horizon=vec3(1.43,1.88,2.41);
    vec3 blue=mix(horizon,vec3(.11,.43,1.13),skyF);
    float clouds=cloud(v.xy*vec2(8.,28.)+vec2(13.,21.));
    blue=mix(blue,vec3(1.55,1.96,2.44),smoothstep(.37,.76,clouds)*.83);
    blue+=vec3(1.,.83,.59)*.53*exp(-2.86*length(v.xy-vec2(-.62,.34)));
    if (dir.y>.36) return blue;
    const float sea=-22.;
    float horizonEnd=230.;
    float water=(sea-origin.y)/min(-.001,dir.y);
    float end=min(water,horizonEnd);
    float d=18.;
    float prev=d;
    bool hit=false;
    for(int i=0;i<64;++i){
        if (d>end) break;
        vec4 info=topo(origin.xz+stepDir*d,1.8);
        float above=origin.y+dir.y*d-info.r;
        if(above<.22){ hit=true;break; }
        prev=d;
        d+=clamp(.51*above,1.,4.64);
    }
    if(hit){
        float hi=d+1.;
        float lo=prev;
        for(int j=0;j<7;++j){
            float m=.5*(lo+hi);
            float h=topo(origin.xz+stepDir*m,0.).r;
            if(origin.y+dir.y*m<h) hi=m;
            else lo=m;
        }
        d=hi;
        vec3 p=origin+dir*d;
        vec4 shape=topo(p.xz,.18);
        float slope=clamp(shape.y,0.,1.);
        float frost=shape.z;
        vec2 micro=p.xz*vec2(.047,.033)+p.y*vec2(.0031,.017);
        vec3 debris=textureLod(grainMap,micro,.42+smoothstep(80.,175.,d)).rgb;
        float luma=(.76+.52*debris.x)*shape.w;
        vec3 cliff=vec3(.060,.103,.132)+vec3(.204,.162,.119)*slope;
        vec3 ice=vec3(.38,.56,.84)+vec3(1.6,1.58,1.42)*slope;
        vec3 albedo=mix(cliff*luma,ice*(.915+.227*debris.y),frost);
        albedo+=vec3(.38,.43,.45)*(1.-smoothstep(sea,sea+1.23,p.y));
        float mist=exp(-max(.0,(d-22.))*.0068);
        vec3 scatter=mix(vec3(.31,.53,.81),horizon,smoothstep(72.,254.,d)*.49);
        return mix(scatter,albedo,mist)*vec3(.86,1.03,1.12);
    }
    if(water>=horizonEnd) return blue;
    vec3 p=origin+dir*water;
    float heights=topo(p.xz,1.2).r;
    float inland=smoothstep(sea-3.,sea+.22,heights);
    float shallow=smoothstep(sea-7.5,sea+.1,heights);
    float swell=textureLod(grainMap,p.xz*vec2(.041,.15),1.5).r;
    float glint=pow(swell,8.) * exp(-.007*pow(abs(p.x+37.),2.));
    vec3 ocean = mix(vec3(.012,.095,.252),vec3(.059,.255,.394),shallow);
    ocean+=vec3(.24,.32,.4)*inland*.76+vec3(.18,.15,.091)*glint;
    ocean*=.919+.166*swell;
    return mix(ocean,vec3(.49,.74,1.09),smoothstep(5.,232.,water)*.46);
}

float trailingMist(vec3 dir) {
    // Closest approach of this viewing ray to each wake in aircraft space.
    mat3 inverseAttitude=transpose(mat3(wingView));
    vec3 ro=-inverseAttitude*wingView[3].xyz;
    vec3 rd=inverseAttitude*dir;
    float total=0.;
    for(int i=0;i<2;++i){
        float side=i==0?1.:-1.;
        vec3 origin=vec3(12.34*side,.39,.79);
        vec3 axis=normalize(vec3(.015*side,-.068,-1.));
        vec3 crossRay=cross(rd,axis);
        float denom=max(.0001,dot(crossRay,crossRay));
        float lag=dot(cross(origin-ro,rd),crossRay)/denom;
        float at=dot(cross(origin-ro,axis),crossRay)/denom;
        if(at<.0 || lag<.0 || lag>29.) continue;
        float dx=length(ro+rd*at-origin-axis*lag);
        float radius=.026+.010*lag;
        float swirl=textureLod(grainMap,vec2(.024*lag-.89*editTime,.127+.23*side),.51).r;
        total+=exp(-dx*dx/(radius*radius))*smoothstep(.12,1.27,lag)*
            (.19+.49*swirl)*(1.-smoothstep(2.,17.,lag));
    }
    return total;
}

// A pair of expanding ribbons originating at the two jet wing tips.
// Compute the closest point on the ray in the camera's 3D reference frame.
float chaseWake(vec3 rd, mat4 craft, float signX){
    float size=length(craft[0].xyz);
    float z=-craft[3].z;
    if(size<=.01 || z<7.) return 0.;
    vec3 axis=normalize(vec3(signX*.235,-.24,1.));
    vec3 n=cross(rd,axis);
    float invD=1./max(dot(n,n),.00001);
    float total=0.;
    for(int i=0;i<2;i++){
        vec3 tip=(craft*vec4(i==0?-3.84:3.84,-.12,.38,1.)).xyz;
        float trail=dot(cross(tip,rd),n)*invD;
        float viewT=dot(cross(tip,axis),n)*invD;
        if(trail<0. || viewT<.2) continue;
        float w=.021*size+.009*trail;
        float aa=.00065*viewT;
        float curl=textureLod(grainMap,vec2(trail*.055+editTime*.39,tip.x*.052),1.6).g;
        float gap=dot(tip,n)*sqrt(invD)+.67*w*(curl-.5);
        total+=exp(-gap*gap/(w*w+aa*aa))*(.14+.53*curl)*w/(w+aa)*
           smoothstep(.04,.87,trail)*(1.-smoothstep(5.,15.,trail));
    }
    return total*smoothstep(7.,14.,z);
}

vec3 departure(ivec2 px,vec3 ray) {
    vec3 dir=normalize(ray);
    vec3 v=skyAxes*dir;
    float skyPart=0.;
    for(int s=0;s<SAMPLES;++s) skyPart+=float(texelFetch(surface,px,s).w<.06);
    skyPart/=float(SAMPLES);
    vec4 inputPx=texelFetch(scene,px,0);
    vec3 c=max(vec3(0.),inputPx.rgb-vec3(.625,.75,.875)*skyPart);
    c=c*(1.-.81*inputPx.a)*vec3(1.26,1.28,1.30);
    c+=vec3(.008,.011,.017)*(1.-skyPart);
    if (skyPart>0.) {
        vec3 terrainLight=coastline(v);
        float mist=cloud(v.xy*vec2(11.,21.)+vec2(4.,16.));
        terrainLight+=vec3(.035,.063,.108)*(.3+mist);
        float wake=trailingMist(dir)+chaseWake(dir,escortView[0],1.)+chaseWake(dir,escortView[1],-1.);
        c+=(terrainLight+wake*vec3(.86,.96,1.07))*skyPart;
    }
    return c;
}
