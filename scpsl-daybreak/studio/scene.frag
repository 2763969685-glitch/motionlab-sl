#version 330
in vec3 eye, face, world, cell, part, side;
flat in vec3 color;
flat in int tag, shape;
out vec4 frag;
uniform sampler2D noiseMap;
uniform float t;
uniform vec3 lightDir;
uniform vec3 center, sun;
uniform float terrain;
float n(vec2 p){return texture(noiseMap, p/256.).r;}
float fb(vec2 p){
    float f=0.,a=.52;
    for(int i=0;i<7;i++){f+=a*n(p);p=mat2(1.69,1.18,-1.18,1.69)*p+13.4;a*=.49;}
    return f;
}
float hash(vec2 p){vec3 r=fract(p.xyx*.1031); r+=dot(r,r.yzx+33.33);return fract((r.x+r.y)*r.z);}
float sq(float d){return d*d;}
vec3 universe(vec3 d){
    vec2 p=vec2(dot(world,vec3(1,0,0)),world.y);
    float q=fb(p*.062+fb(p*.038)*2.);
    vec3 col=vec3(.002,.005,.012)+vec3(.016,.03,.065)*q*q;
    for(int i=0;i<3;i++){
        vec2 grid=p*(1.9+float(i)*1.25);
        vec2 tile=floor(grid);
        float seed=hash(tile);
        float a=length(fract(grid)-.18-.64*vec2(hash(tile+1.),hash(tile+31.)));
        col+=mix(vec3(.48,.70,1.),vec3(1,.89,.75),hash(tile+6.))*step(.983,seed)*exp(-sq(a/(.108+.034*i)))*(.21+1.5*pow(hash(tile+33.),4.));
    }
    vec3 cp=center;
    vec3 ray=d/vec3(67,67,59.5);
    vec3 c=cp/vec3(67,67,59.5);
    float edge=max(0.,length(c-normalize(ray)*dot(normalize(ray),c))-1.);
    vec3 s=normalize(sun);
    float k=length(d-s);
    col+=vec3(.02,.21,.66)*exp(-edge*30.)+vec3(.25,.7,1.25)*exp(-edge*241.);
    col+=vec3(1,.41,.13)*(.083/(.017+k*k*6.)+.63*exp(-k*5.))*exp(-edge*10.);
    return col;
}
vec3 planet(vec3 d,vec3 N){
    vec3 u=normalize(world);
    vec2 x=vec2(atan(u.x,-u.z),asin(u.y));
    vec2 p=x*13.5;
    float warp=fb(p*1.5+7.);
    float land=fb(p*1.3+.8*warp);
    float banks=fb((p+1.4*warp)*vec2(3.5,5.8));
    float clouds=smoothstep(.395,.72,banks+.38*(warp-.46));
    float light=max(0.,dot(N,normalize(vec3(.65,.48,.6))));
    float rim=pow(1.-max(0.,dot(-d,N)),2.);
    vec3 dirt=mix(vec3(.004,.048,.132),vec3(.024,.098,.112),smoothstep(.51,.58,land));
    dirt=mix(dirt,vec3(.62,.71,.78),clouds);
    float night=1.-smoothstep(.0,.28,light);
    vec3 col=dirt*(.22+1.58*light)*mix(vec3(.38,.72,1.),vec3(1.,.98,.94),light);
    float ocean=(1.-smoothstep(.50,.56,land))*(1.-clouds);
    vec3 H=normalize(normalize(sun)-d);
    col+=ocean*vec3(1.1,.78,.42)*pow(max(0.,dot(N,H)),42.)*.55;
    float towns=step(.8,n(p*106.))*smoothstep(.53,.68,land)*night;
    col+=towns*(1.-clouds)*vec3(1.38,.56,.16);
    col+=vec3(.001,.026,.085)+vec3(.024,.28,.68)*rim+vec3(.45,.94,1.38)*pow(rim,4.6);
    col+=vec3(2.1,.96,.38)*pow(max(0.,dot(d,normalize(sun))),36.)*(.016+rim);
    return col;
}
vec3 atmosphere(vec3 d){
    float h=d.y;
    float s=length(normalize(sun)-d);
    float w=fb(d.xy*vec2(4,12)+vec2(3.+.05*t,3));
    float f=fb(d.xy*vec2(11,32)+w);
    vec3 sky=mix(vec3(1.57,.66,.29),vec3(.088,.26,.47),smoothstep(-.04,.46,h));
    sky=mix(sky,vec3(.099,.167,.25)*(.73+f),smoothstep(.30,.65,f*.46+w*.54+h*.37));
    sky+=vec3(1.5,.74,.29)*.037/(.012+s*s*1.6);
    return sky;
}
vec3 lit(vec3 N,vec3 V){
    vec3 f=abs(side);
    vec3 tc=abs(cell)*2.;
    vec2 uv;
    vec2 un;
    vec2 sz;
    if(f.z>.9){uv=cell.xy*part.xy;un=cell.xy;sz=part.xy;}
    else if(f.y>.9){uv=cell.xz*part.xz;un=cell.xz;sz=part.xz;}
    else {uv=cell.zy*part.zy;un=cell.zy;sz=part.zy;}
    vec2 margin=(.5-abs(un))*sz;
    float edge=min(margin.x,margin.y);
    float grit=n(uv*200.)*.26+n(uv*32.)*.24+n(uv*.83)*.5;
    float scratches=pow(n(uv*vec2(1.2,180.)),7.);
    vec3 albedo=pow(color,vec3(2.05));
    albedo*=.71+.51*grit+.2*scratches;
    float metal=.28;
    if (shape==0 && min(sz.x,sz.y)>.27){
        float bevel=1.-smoothstep(.0,.026,edge);
        float seam=1.-smoothstep(.001,.009,abs(edge-.046));
        albedo=albedo*(1.-.68*seam)+(.1+.28*grit)*bevel;
        vec2 rivet=mod(uv+sz*.5,vec2(.46));
        float bolt=(1.-smoothstep(.008,.018,length(rivet-.071)))*step(edge,.13);
        albedo*=1.-.73*bolt;
    }
    if(tag==2){
        vec2 line=abs(fract(uv*2.02)-.5);
        albedo+=vec3(.12,.16,.25)*smoothstep(.435,.491,max(line.x,line.y));
        albedo+=vec3(.39,.21,.064)*(1.-smoothstep(.016,.05,edge));
        metal=.75;
    }
    vec3 R=reflect(-V,N);
    vec3 key=normalize(lightDir);
    float lam=max(0.,dot(N,key));
    float spec=pow(max(0.,dot(R,key)),29.);
    vec3 damp=vec3(.40,.64,1.);
    vec3 warm=vec3(1.,.57,.29);
    vec3 irradiance=damp*(.23+.35*max(0.,N.y)) + warm*lam*1.53;
    vec3 sheen=spec*(.34+.23*grit)*warm+pow(max(0.,dot(R,normalize(vec3(-1,.6,-.44)))),12.)*damp*.28;
    if(terrain<.5 && length(eye)<14.){
        float l=length(eye-vec3(-2.2,1.47,1.5));
        float r=length(eye-vec3(1.74,-1.11,1.29));
        irradiance+=vec3(.04,.7,1.35)*2.4/(1.+l*l*.44)+warm*2.2/(1.+r*r*.57);
    }
    float fres=pow(1.-clamp(dot(V,N),0.,1.),3.);
    vec3 col=albedo*irradiance+sheen*(.5+metal)+fres*.156*damp;
    if(terrain<.5 && length(eye)>4. && shape==2)col*=.57;
    if(tag==1) col=albedo*(color.r>.82&&color.b>.8?1.1:2.69);
    if(tag==8) col=vec3(.29,.43,.56);
    if(tag==6){
        vec2 q=world.xz;
        float ripple=(n(q*vec2(4,20))-.5)*.7+(n(q*vec2(1.5,4.2)+t*.34)-.5)*.56;
        // Subtle animated raindrop rings across the wet deck
        vec2 rc=q*1.35;
        vec2 ri=floor(rc), rf=fract(rc)-.5;
        float ph=fract(t*1.65+hash(ri));
        float ring=exp(-sq((length(rf)-ph*.42)*28.))*(1.-ph)*step(.45,hash(ri+17.));
        vec2 grid=abs(fract((q+vec2(1.2,0))/2.4)-.5);
        float seal=smoothstep(.489,.499,max(grid.x,grid.y));
        float road=1.-smoothstep(.02,.085,abs(abs(q.x)-2.76));
        col=mix(vec3(.022,.052,.082),vec3(.16,.24,.31),grit*.39+fres*.46);
        col+=vec3(.05,.52,.74)*exp(-sq((abs(q.x)+ripple-3.72)*1.22))*(.36+grit*2.1);
        col+=vec3(1.42,.44,.10)*exp(-sq((abs(q.x)+ripple-2.31)*2.05))*(.35+grit);
        col+=vec3(2.35,1.24,.56)*exp(-sq((q.x+1.6*ripple)*.85))*(grit+ripple*.62)*smoothstep(14.6,15.84,t);
        col+=vec3(.38,.3,.23)*road;
        col+=ring*vec3(.36,.55,.68)*(.35+fres);
        col*=1.-seal*.77;
    }
    if(terrain>.5 && shape==0 && part.y>6.8 && world.z>27.){
        vec2 tp=uv*vec2(2.6,2.2);
        vec2 fl=floor(tp);
        vec2 tile=fract(tp);
        float bseed=floor(eye.x*.2);
        float floorBand=step(.28,hash(vec2(fl.y,bseed+9.)));
        float litCell=step(.62,hash(fl+bseed))*floorBand*step(.44,tile.x)*step(.54,tile.y)*step(tile.x,.88)*step(tile.y,.88);
        vec3 winCol=mix(vec3(2.15,1.38,.74),vec3(.88,1.35,1.72),step(.78,hash(fl+31.)));
        float roofTrim=1.-smoothstep(.0,.06,abs(un.y-.47));
        col*=1.-.35*roofTrim;
        col+=litCell*winCol*.92;
    }
    if(terrain>.5){
        float fog=1.-exp(-.026*max(0.,length(eye)-1.8));
        vec3 mist=mix(vec3(.14,.27,.36),vec3(.93,.47,.22),pow(max(dot(-V,normalize(sun)),0.),12.));
        col=mix(col,mist,fog*fog+.14*fog);
    }
    return col;
}
void main(){
    vec3 D=normalize(eye), N=normalize(face);
    if(dot(N,D)>0.)N=-N;
    vec3 col;
    if(tag==3)col=universe(D);
    else if(tag==4)col=planet(D,N);
    else if(tag==5)col=vec3(16,9.2,4.);
    else if(tag==7)col=atmosphere(D);
    else if(tag==9)col=vec3(.0001);
    else if(tag==10)col=vec3(.73,.85,1.)*(.37+1.7*fb(D.xy*2.7+t));
    else col=lit(N,-D);
    frag=vec4(col,1.);
}