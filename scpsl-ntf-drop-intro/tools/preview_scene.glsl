// #version and VERTEX / SHADOW / GROUPS / LIGHTS defines come from preview_render.py.
// Right-handed view space. Each atlas row stores six 90-degree faces of one point light.
const float shadowNear = 0.025;
const float faceScale = 0.965; // Leave a border for the soft shadow kernel.

vec3 faceSpace(vec3 v, int i) {
    if (i == 0) return vec3(-v.z,  v.y,  v.x);
    if (i == 1) return vec3( v.z,  v.y, -v.x);
    if (i == 2) return vec3( v.x, -v.z,  v.y);
    if (i == 3) return vec3( v.x,  v.z, -v.y);
    if (i == 4) return v;
    return vec3(-v.x, v.y, -v.z);
}

#ifdef VERTEX
in vec3 vertex, normal, size;
in mat4 part;
in vec4 tint;
in float groupId;
uniform mat4 pose[GROUPS];
#ifdef SHADOW
uniform vec3 light;
uniform int face;
#else
uniform vec2 lens;
out vec3 p, local, n;
flat out mat3 basis;
flat out vec3 extent;
flat out float partX;
flat out int instanceIndex;
flat out vec4 color;
#endif

void main() {
    mat4 model = pose[int(groupId)] * part;
    vec3 pos = vertex * 0.5 * size;
    vec3 view = (model * vec4(pos, 1.)).xyz;
#ifdef SHADOW
    // Luminous lamp covers must not shadow their own bulbs.
    vec3 q = faceSpace(view - light, face);
    gl_Position = tint.a > 0.6 ? vec4(0., 0., -2., 1.) :
                  vec4(q.xy * faceScale, q.z - 2. * shadowNear, q.z);
#else
    p = view;
    local = pos;
    n = normal / size;
    basis = mat3(model);
    extent = 0.5 * size;
    partX = part[3].x;
    instanceIndex = int(groupId);
    color = tint;
    // Perspective projection at vertical FOV 60 degrees, near/far = 0.07/400 m.
    gl_Position = vec4(view.xy * lens, -1.00035006 * view.z - .14002450, -view.z);
#endif
}

#elif defined(SHADOW)
void main() {}

#else
in vec3 p, local, n;
flat in mat3 basis;
flat in vec3 extent;
flat in float partX;
flat in int instanceIndex;
flat in vec4 color;
uniform int kind;
uniform float airborne;
uniform vec4 lightPosRange[LIGHTS], lightRgbIntensity[LIGHTS];
uniform sampler2DShadow shadowMap;
uniform sampler2D grainMap;
layout(location=0) out vec4 hdr;
layout(location=1) out vec4 surface;

float shadow(vec3 toLight, vec3 normal, int lamp) {
    vec3 d = -toLight + normal * (.0018 + .003 * length(toLight));
    vec3 a = abs(d);
    int i = a.x >= max(a.y, a.z) ? (d.x > 0. ? 0 : 1) :
            a.y >= a.z ? (d.y > 0. ? 2 : 3) : (d.z > 0. ? 4 : 5);
    vec3 q = faceSpace(d, i);
    if (q.z < shadowNear + .01) return 1.;
    vec2 uv = (.5 + .5 * faceScale * q.xy / q.z + vec2(i, lamp)) / vec2(6, LIGHTS);
    vec2 delta = 1.24 / vec2(textureSize(shadowMap, 0));
    float z = 1. - shadowNear / (q.z * .997 - .001);
    float vis = 0.;
    for (int y = -1; y <= 1; ++y)
        for (int x = -1; x <= 1; ++x)
            vis += texture(shadowMap, vec3(uv + vec2(x,y) * delta, z));
    // Retain some fill from each source. The live LightSourceToys have shadows disabled.
    return .165 + .835 * vis / 9.;
}

#include "preview_cabin.glsl"

void main() {
    // A neutral metering plate replaces the coarse stage sky during the opening.
    // Zero depth identifies its MSAA samples. The finish pass substitutes the
    // actual sky per ray whilst the bloom pyramid can still wrap the silhouette.
    if (airborne > .5 && color.a > .6 && max(extent.x,extent.y) > 5.) {
        hdr = vec4(.625, .75, .875, 1.);
        surface = vec4(0.);
        return;
    }
    vec3 V = normalize(-p);
    vec3 N = normalize(n);
    // Fine rolled edges on painted boxes, without moving silhouettes, pivots or joints.
    float width = min(.018, .30 * min(extent.x, min(extent.y, extent.z)));
    if (kind == 0) {
        vec3 edge = sign(local) * max(vec3(0.), abs(local) - extent + width);
        N = normalize(mix(N, normalize(edge), .86));
    }
    float glow = color.a;
    vec3 base = pow(color.rgb, vec3(2.1)) * (1. + .5 * glow); // Stage.Part gain
    // Object-space grain stays attached to the paint as the stage moves. The mip chain
    // suppresses subpixel detail on distant panels. Smooth optics retain a clean finish.
    vec2 uv = local.xy + vec2(.67, .82) * local.z;
    vec3 grain = texture(grainMap, uv * .72).rgb - .5;
    vec3 mottling = texture(grainMap, uv * .065).rgb - .5;
    float matte = 1. - smoothstep(.1, .65, glow);
    float blue = smoothstep(.01, .16, color.b - color.r);
    float cloth = kind == 2 ? smoothstep(1.2, 2.1, extent.y/extent.x) : 0.;
    float rough = clamp(.46 - .10 * blue + .17 * cloth + .053 * grain.r + .064 * mottling.g, .34, .72);
    float nylon = kind == 0 && extent.z < .115 && extent.y < .36 ? 1. : 0.;
    rough += nylon * .094;
    base *= 1. + matte * (.22 * grain.b + .17 * mottling.r);
    // Rolled aluminium skins, flush fasteners and a matte composite radome.
    // All marks live in part coordinates, with derivative-based filtering.
    float canopy = 0.;
    float radome = 0.;
    float stripe = 0.;
    float access = 0.;
    float edgePaint = 0.;
    float bevel = 0.;
    if (airborne > .5 && glow < .55) {
        bool hull = kind==2 && extent.z>1.67 && extent.x<3.;
        bool nose = kind==2 && extent.x>.59 && extent.x<.73 && extent.y>.51 && color.r<.09;
        bool sheet = kind==0 && extent.x>1.90 && extent.y<.5;
        bool turbine = kind==1 && extent.z>.35 && extent.z<.54;
        if (hull || sheet || turbine || nose) {
            vec2 panel = vec2(local.x*.81, (local.z + local.y)*1.8);
            if (hull) panel=vec2(atan(local.x,local.y)*2.865, local.z*1.76+.7);
            if (turbine) panel=vec2(atan(local.x,local.z)*1.911, local.y*1.36+.54);
            if (nose) {
                radome = 1.;
                panel = vec2(atan(local.x,local.z)*1.91+.5, local.y*1.41+.46);
            }
            vec2 footprint=max(vec2(.002),fwidth(panel));
            vec2 line=abs(fract(panel+.5)-.5);
            vec2 seam = (1.-smoothstep(vec2(0.),footprint+.007,line))
                * min(vec2(1.),.012/footprint);
            vec2 rivets=abs(fract(vec2(panel.x+.03,panel.y*8.)+.5)-.5);
            float rivet=1.-smoothstep(.002,.009+footprint.x,length(rivets*vec2(1.,.125)));
            rivet*=clamp(.012/footprint.x,0.,1.);
            vec3 stain = texture(grainMap, panel*vec2(.016,.038)).rgb-.5;
            float wear = .66*stain.b + .61*mottling.b + .55*grain.r;
            float cut = max(seam.x,seam.y);
            base *= (1. + .29*wear-.74*cut) * (nose?.54:.83);
            rough = clamp((nose?.68:.49)+.13*wear+.17*cut,.32,.78);
            N = normalize(N+vec3(.025,.021,.013)*cut + .026*stain);
            if (!nose) base+=vec3(.125,.124,.121)*rivet;
            if (hull && extent.y>1.24 && extent.z<2.45) {
                // Inspection covers, quarter-turn fasteners and small white
                // witness marks follow the lower curve of the forward shell.
                float radius = length(local.xy);
                vec2 h = vec2(atan(local.x,-local.y)*2.10, (radius-.748)*2.33);
                vec2 zone = floor(h+.5);
                vec2 dist = abs(fract(h+.5)-.5);
                float aa = clamp(fwidth(h.x)+fwidth(h.y),.009,.10);
                float mask = smoothstep(.49,.65,radius)*(1.-smoothstep(1.21,1.41,radius))
                           * smoothstep(.02,.38,-local.y);
                mask *= step(.5,abs(zone.x)) * (1.-step(2.5,abs(zone.x)+zone.y));
                float hatch = max(dist.x-.27,dist.y-.23);
                float latch = length(dist-vec2(.215,.15));
                float tick = max(abs(dist.x-.39)-.013,dist.y-.105);
                access = mask*(.006*(1.-smoothstep(-aa,aa,hatch))
                        +.035*(1.-smoothstep(.003,.026+aa,latch))
                        +.023*(1.-smoothstep(-aa,aa,tick)));
                base *= 1.-.46*(1.-smoothstep(.004,.02+aa,abs(hatch)))*mask;
                // Tangent arc around the pressure bulkhead. Paired panel laps,
                // recessed fasteners and scuffed paint follow the radome in 3D.
                vec2 q = vec2(local.x,local.y+.09)*vec2(1.,1.10);
                float distR=length(q);
                float turn=atan(q.y,q.x);
                float pitch=turn*9.549297;
                float aaR=clamp(fwidth(distR),.002,.045);
                float lap=abs(distR-.753);
                float bead=(1.-smoothstep(.003,.007+aaR,abs(lap-.016)));
                float bezel=(1.-smoothstep(.006,.022+aaR,abs(distR-.568)));
                float screw=length(vec2((fract(pitch+.5)-.5)*.079,distR-.709));
                float tension=1.-smoothstep(.002,.007+aaR,screw);
                float seamWidth=max(fwidth(pitch),.012);
                float breakLine=1.-smoothstep(.002,.047+seamWidth,abs(fract(pitch*.25+.5)-.5));
                float raised=step(.0,cos(15.*turn))*(1.-smoothstep(.58,.732,distR));
                bevel=clamp(.61*bead+.74*bezel+.57*tension+.5*breakLine*
                     (1.-smoothstep(.12,.14,lap)),0.,1.);
                float tooth=1.-smoothstep(.01,.04+aaR,abs(distR-.885));
                edgePaint=.006*raised+.016*tension+.007*bead+.010*bezel
                     +.012*tooth*step(.81,cos(18.*turn))*step(q.y,.13);
                base*=(1.-bevel*.47)*(1.+.21*raised);
                N=normalize(N+normalize(vec3(q,.04))*(.12*bead-.13*bezel));
                rough=clamp(rough+.13*bevel-.16*raised,.34,.77);
            }
            if (sheet && extent.z > .92) {
                // Paint the inspection marks around the leading edge.
                float x = abs(local.x);
                float margin = .06 + .007*wear;
                float gap = extent.x>3.15 ? abs(local.x+sign(partX)*.26)
                                          : min(abs(x-2.36),abs(x-1.53));
                stripe = 1.-smoothstep(margin,margin+max(.001,fwidth(local.x)),gap);
                base = mix(base, vec3(.38,.213,.029)*(1.+.55*wear-.5*cut), stripe);
            }
        }
        if (kind==0 && color.r<.045 && color.b>.17 && extent.y>.17) {
            canopy=1.;
            rough=.18;
        }
    }
    if(airborne<.5 && glow<.51)
        interiorFinish(base,rough,N,grain,mottling);
    vec3 Ng = normalize(basis * normalize(n));
    N = normalize(basis * (N + matte * (.035 * grain + .017 * mottling)));

    float nv = max(dot(N,V), .001);
    float rim = pow(1. - nv, 3.);
    vec3 sky = mix(vec3(.042,.055,.077), vec3(.25,.34,.45), .5 + .5 * N.y);
    vec3 lit = base * sky + (.0015 + .103 * rim) * sky;
    vec3 reflection = reflect(-V, N);
    float polar = smoothstep(.10, .92, reflection.y);
    lit += sky * (1. - .58 * cloth) * (.04 + .15 * rim) * polar;
    // GGX specular with a broad lobe for cloth and a tighter one for painted armour.
    float a = rough * rough;
    float a2 = a * a;
    float k = .125 * (1. + rough) * (1. + rough);
    float f0 = mix(.034 + .012 * blue, .018, max(cloth, .55 * nylon));
    for (int i=0; i<LIGHTS; ++i) {
        vec3 dir = lightPosRange[i].xyz - p;
        float d = length(dir);
        float range = lightPosRange[i].w;
        float power = lightRgbIntensity[i].w;
        if (d >= range || d < .001 || power <= .001) continue;
        vec3 L = dir / d;
        vec3 H = normalize(V + L);
        float nl = max(0., dot(N, L));
        float nh = max(0., dot(N, H));
        float vh = max(0., dot(V, H));
        float den = nh * nh * (a2 - 1.) + 1.;
        float D = a2 / (3.141593 * den * den);
        float F = f0 + (1. - f0) * pow(1. - vh, 5.);
        float spec = .25 * F * D / (mix(nl, 1., k) * mix(nv, 1., k));
        float att = pow(1. - d/range, 1.45) / (1. + .042 * d * d);
        float visibility = nl > 0. ? shadow(dir, Ng, i) : 1.;
        vec3 radiance = lightRgbIntensity[i].rgb * (power * att);
        vec3 reflected = (base + spec) * nl + (.022 + .068*rim) * rim * max(dot(N,L) + .3, 0.);
        lit += radiance * (base * .038 + reflected * visibility);
    }
    if (airborne > .5 && glow < .55) {
        // Overcast sky fill, warm solar rim and pale bounce from the cloud deck.
        float paint = 1.-.88*radome;
        float sunlight = max(0., dot(N, normalize(vec3(.0,.31,-1.))));
        float edge = pow(max(0.,1.-nv),4.);
        float fleck = .96+.13*mottling.b+.22*grain.g;
        lit *= vec3(.87,.71,.61) * fleck;
        lit += vec3(.78,.86,.96) * (edge*.21 + .008*max(0.,-N.y)) * paint * fleck;
        lit += vec3(1.,.78,.48)*(.5*sunlight + .104*edge)*max(0.,N.y)*paint;
        lit += vec3(.025,.016,.004)*stripe;
        if (kind==2 && extent.y>1.24 && extent.z<2.45) {
            float rim = smoothstep(.72,1.42,length(local.xy));
            lit *= mix(vec3(.47,.39,.31),vec3(1.,.92,.85),rim);
            lit += vec3(.009,.005,.002)*max(0.,-N.y);
        }
        lit *= 1.-.65*radome;
        lit *= 1.-.48*bevel;
        lit += vec3(.96,.88,.74)*access*fleck;
        lit += vec3(.68,.76,.92)*edgePaint*fleck;
        // A coating on the radar cover reflects a thin, broken strip of sky.
        // The grazing reflection stays in object space during the lens jumps.
        if(radome>.5) {
            vec2 q=local.xy/extent.xy;
            float ring=length(q);
            float lip=smoothstep(.44,.68,ring);
            float streak=exp(-13.*abs(q.y-.32+q.x*q.x*.41));
            float chip=smoothstep(.3,.49,texture(grainMap,local.xy*vec2(.045,.76)).r);
            float flecks=texture(grainMap,local.xy*vec2(.36,.89)).b;
            lit=lit*vec3(.64,.87,1.22)+vec3(.48,.64,.83)*
               (.004*lip+.005*streak*(.19+.84*chip)+.0038*flecks*flecks);
        }
        if(kind==1 && extent.y<.035 && extent.x>.47 && extent.x<.49) {
            float turn=atan(local.x,local.z);
            float ring=length(local.xz/extent.xz);
            float bolt=pow(max(0.,cos(18.*turn)),42.)*exp(-335.*(ring-.904)*(ring-.904));
            float polish=(.006+.103*max(0.,-local.z/extent.z))*smoothstep(.969,1.,ring);
            lit=lit*.36+vec3(.60,.70,.88)*(.001+.023*bolt+polish)*fleck;
        }
        // Dark intake throats sit behind the spinner and a slim polished rim.
        if (kind==1 && extent.y<.10 && extent.x>.27 && extent.x<.37) {
            vec2 u = local.xz/extent.xz;
            float rim = smoothstep(.86,.94,length(u));
            float blades = .5+.5*cos(atan(u.x,u.y)*24.);
            lit = mix(vec3(.002)+.010*blades,lit+.054,rim);
        }
        if (kind==2 && extent.x>.18 && extent.x<.23 && extent.y<.15) {
            float lip = smoothstep(.76,.9,length(local.xy/extent.xy));
            lit = mix(.11*lit,lit+.06*max(N.y,0.),lip);
        }
        // Escort undersides pass within a few metres of the camera. Break
        // up each nacelle by station, adding heat bands and a recessed door.
        if (kind==1 && extent.y>1.01 && extent.y<1.09 && extent.x<.36) {
            vec2 q=local.xz/extent.xz;
            float tau=atan(q.x,q.y);
            float joint=periodic(local.y*2.71,.031);
            float pipe=pow(abs(cos(tau*10.)),22.)*smoothstep(.24,.89,local.y);
            float band=inset(local.y-.54,.051)+inset(local.y-.39,.016);
            float hatch=inset(local.y+.28,.17)*inset(abs(q.x)-.35,.19);
            lit*=.89-.64*joint-.32*pipe-.45*hatch;
            lit+=vec3(.131,.085,.046)*band*(.64+grain.r*.41)+vec3(.029)*pipe;
        }
        if(kind==0 && extent.x>3.8 && extent.z<.5) {
            float a=abs(local.x);
            float edges=inset(a-3.39,.11)+inset(a-3.09,.03);
            float mark=inset(local.z+.26,.053)*inset(a-1.88,1.09);
            lit*=1.-.54*periodic(a*1.91,.027)-.52*periodic(local.z*4.,.044);
            lit+=vec3(.22,.225,.21)*(edges+.36*mark)*(.81+.56*mottling.b);
        }
        if (kind==2 && extent.z>2.69 && extent.z<2.75) {
            vec2 q=local.xz;
            float hinges=periodic(q.y*3.8,.041)*inset(abs(q.x)-.238,.04);
            float plate=inset(abs(q.x)-.20,.132)*inset(q.y-.088,.78);
            float breakLine=periodic(q.y*2.28,.025)+periodic(q.x*3.55,.03);
            lit*=max(.23,1.-.39*plate-.34*breakLine);
            lit+=vec3(.128,.111,.097)*hinges;
        }
        if (canopy > .5) {
            vec2 dist = extent.xy - abs(local.xy);
            float frame = 1.-smoothstep(.003,.017,min(dist.x,dist.y));
            float haze = texture(grainMap, uv*vec2(.026,.005)).b;
            float fresnel = smoothstep(.09,.912,reflection.y);
            lit = mix(.23*lit+vec3(.008,.010,.011)*haze*fresnel,
                      vec3(.125,.108,.097)*fleck, frame);
            float edgeLight=1.-smoothstep(.004,.016,abs(dist.y-.014));
            float gloss=pow(clamp(.52+.48*sin(local.x*16.+.43),.0,1.),8.);
            lit+=vec3(.24,.232,.208)*(edgeLight*(.32+.64*gloss)+.055*gloss*fleck);
        }
    }
    if (airborne>1.5 && glow<.55) {
        // Aft perspective: break up the tail and nacelles at long range.
        if (kind==1 && extent.y>1.01 && extent.y<1.09 && extent.x<.36) {
            float r=length(local.xz/extent.xz);
            float exitPlane=step(.98,local.y/extent.y);
            float ring=exp(-55.*pow(r-.73,2.));
            vec3 core=mix(vec3(.05,.14,.35),vec3(1.02,.37,.05),ring);
            core+=vec3(.73,.63,1.21)*2.55*exp(-6.02*r*r);
            lit=mix(lit,core,exitPlane*(1.-smoothstep(.78,.96,r)));
            lit*=.81+.19*periodic(local.y/.17,.29);
        }
        if(kind==0 && extent.x<.05 && extent.y>.51) {
            lit+=inset(local.y-.33,.07)*vec3(.31,.13,.04)
                +inset(local.y-.12,.053)*vec3(.38,.39,.42);
        }
        
        if(kind==1 && extent.y>1.8 && extent.x<.54) {
            vec2 xy=local.xz/extent.xz;
            float r=length(xy);
            float vent=1.-smoothstep(.71,.88,r);
            float ribs=pow(.5+.5*sin(atan(xy.x,xy.y)*17.),4.);
            lit=mix(lit,vec3(.009,.013,.015)+.023*ribs,vent*step(.97,abs(local.y/extent.y)));
        }
        if(kind==0 && extent.y>.49 && extent.x>.68 && extent.z<.19) {
            vec2 margin=extent.xy-abs(local.xy);
            float border=inset(min(margin.x,margin.y)-.105,.046);
            float join=periodic(local.y*3.8,.061);
            lit*=1.-.64*border-.29*join;
            lit+=vec3(.21,.23,.25)*inset(local.y-.187,.039)*inset(abs(local.x)-.229,.103);
        }
        if (kind==0 && extent.y>1.8 && extent.x<.15) {
            float band=inset(local.y-1.77,.115)+inset(local.y-1.41,.115);
            lit+=band*vec3(.44,.50,.53);
        }
        if (kind==0 && extent.x>2.9 && extent.z>1.) {
            float c=periodic(local.x*1.55,.011);
            float flaps=inset(local.z+extent.z-.25,.026);
            lit*=1.-.34*c-.55*flaps;
        }
        if(kind==2 && extent.y>.65 && extent.z>4.) {
            float line=periodic(local.z*1.48,.026);
            float stepPaint=inset(local.z+3.21,.21)+inset(local.z+2.59,.21);
            lit*=1.-.43*line;
            lit+=stepPaint*vec3(.47,.51,.54);
        }
        if(kind==0 && extent.x>2.93 && extent.y>.11){
            float stripes=step(.67,color.r);
            lit+=vec3(1.24,1.21,1.14)*stripes;
            lit*=1.-.59*inset(abs(local.x)-1.43,.085);
        }
        lit*=vec3(.87,.92,.96);
    }
    lit += base * glow * .50;
    hdr = vec4(lit, 1.);
    surface = vec4(Ng, -p.z);
}
#endif
