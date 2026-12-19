#ifdef VERTEX
out vec2 uv;
void main() {
    uv = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
    gl_Position = vec4(uv * 2. - 1., 0., 1.);
#ifdef FINISH
    uv.y = 1. - uv.y; // return top-down scanlines to PIL / FFmpeg
#endif
}
#else
in vec2 uv;
out vec4 outputColor;

float noise(vec2 v) {
    return fract(52.982 * fract(dot(v, vec2(.06711056,.00583715))));
}

#ifdef RESOLVE
uniform sampler2DMS shaded;
uniform sampler2DMS surface;
uniform vec2 lens;

// Multi-scale contact occlusion from true view-space normals and depth. Spiral
// samples avoid regular halos along boots, plate seams, helmets and wall ribs.
float occlusion(ivec2 texel) {
    vec4 nd = texelFetch(surface, texel, 0);
    float z = nd.w;
    if (z < .07 || z > 40.) return 0.;
    ivec2 size = textureSize(surface);
    vec2 eye = (uv * 2. - 1.) / lens;
    float radius = clamp(.068 * size.y * lens.y / z, 3., .14 * size.y);
    float angle = 6.283185 * noise(gl_FragCoord.xy);
    vec2 spiral = vec2(cos(angle), sin(angle));
    float ao = 0.;
    for (int j = 0; j < 20; ++j) {
        spiral = mat2(-.737369, .675490, -.675490, -.737369) * spiral;
        float t = (float(j) + .5) * .05;
        ivec2 offset = ivec2(round(spiral * (1. + radius * t * t)));
        float depth = texelFetch(surface, clamp(texel + offset, ivec2(0), size - 1), 0).w;
        vec2 delta = vec2(offset) * (2.*depth) / (vec2(size)*lens);
        vec3 v = vec3(delta + eye * (depth - z), z - depth);
        float dist = length(v);
        float cosAngle = dot(nd.xyz, v) / max(dist, .00015);
        ao += max(cosAngle - .085, 0.) * (1. - smoothstep(.018, .24, dist));
    }
    return min(.62, ao * .129);
}

void main() {
    ivec2 px = ivec2(gl_FragCoord.xy);
    vec3 linear = vec3(0.);
    for (int i = 0; i < SAMPLES; ++i)
        linear += texelFetch(shaded, px, i).rgb;
    outputColor = vec4(linear / float(SAMPLES), occlusion(px));
}
#else
uniform sampler2D scene;
uniform sampler2DMS surface;
uniform sampler2D grainMap;
uniform float seconds, exposure;
uniform float editTime;
uniform vec2 lens;
uniform mat3 skyAxes;
uniform vec4 moon;
uniform mat4 snowBank[2];
uniform mat4 wingView;

// In-scattering is evaluated along a world-space sight line, so mist rolls
// with the horizon instead of being locked to the screen during a bank.
float cloud(vec2 x) {
    vec2 drift = seconds * vec2(.19,.03);
    float v = 0.;
    float amplitude = .55;
    for (int i = 0; i < 5; ++i) {
        v += amplitude * textureLod(grainMap, (x + drift)/512., 0.).b;
        x = mat2(1.95,.73,-.73,1.95) * x;
        drift *= 1.41;
        amplitude *= .51;
    }
    return v;
}

vec3 atmosphere(vec3 radiance, vec3 ray, float depth) {
    if (depth < 6.) return radiance;
    vec3 v = skyAxes * normalize(ray);
    float detail = cloud(v.xy * vec2(7., 21.));
    float falloff = exp(-4.4 * abs(v.y - .015 + .1 * (detail - .5)));
    float amount = smoothstep(6., 64., depth);
    float distanceFog = .45 * amount + .22 * smoothstep(78., 148., depth);
    float horizon = pow(falloff, 1.35) * (.4 + .8 * detail);
    vec3 scatter = mix(vec3(.012,.028,.057), vec3(.128,.219,.331), horizon);
    float mask = smoothstep(40., 100., depth);
    vec3 c = mix(radiance, scatter, distanceFog * (.085 + mask * (.43 + .62 * horizon)));
    c += vec3(.026,.038,.050) * amount * (.24 + detail);
    if (depth > 26.) {
        float strata = (detail - .47) * .78;
        c *= 1. + strata * smoothstep(20., 38., depth);
    }
    if (moon.w > 0. && moon.z < 0.) {
        float dist = length(cross(normalize(ray), moon.xyz)) / moon.w;
        float halo = exp(-.38 * dist * dist) + .19 * exp(-.058 * dist * dist);
        c += vec3(.42,.63,.82) * halo * amount * (.46 + detail);
    }
    return c;
}

// Two bilinear lookups reconstruct a smooth 3-D field from the existing grain.
// Offset the lattice per layer so neither the roll nor the approach reveals tiles.
float vapour(vec3 p) {
    vec3 i = floor(p);
    vec3 f = fract(p);
    f *= f*(3.-2.*f);
    vec2 slice = vec2(47.,113.);
    vec2 texel = i.xy + f.xy + slice*i.z + .5;
    float a = textureLod(grainMap,texel/512.,0.).g;
    float b = textureLod(grainMap,(texel+slice)/512.,0.).g;
    return mix(a,b,f.z);
}

float bank(vec3 p) {
    float n = .53*vapour(p);
    p = 2.06*p.yzx+16.71;
    n += .27*vapour(p);
    p = 2.08*p.zxy+22.3;
    n += .14*vapour(p);
    return n + .06*vapour(p*2.15);
}

// Angular separation gives a faint ice halo, with brighter, dispersed patches
// either side of the sun where the horizontal crystals refract the light.
vec3 parhelia(float r, float altitude) {
    vec3 d = (r - vec3(.399,.416,.433)) * 57.;
    vec3 arc = exp(-d*d);
    float height = altitude*altitude;
    float glint = exp(-630.*height);
    float band = exp(-51.*height);
    float dr = abs(r-.423);
    return arc*(.038 + .93*band + 1.77*glint)
         + vec3(.86,.94,1.)*glint*(.105 + .99*exp(-13.*dr));
}

vec3 cloudSea(vec3 v, float r, float altitude, vec3 drift) {
    float r2 = r*r;
    vec3 sun = vec3(1.,.799,.53);
    vec2 planar = v.xy / max(.4,-v.z);
    float early = 1.-smoothstep(.25,1.24,editTime);
    float veils = cloud(planar*vec2(6.,26.) + 7.6);
    float blue = smoothstep(.144,.54,v.y + .375*(veils-.43)+.131*early);
    vec3 sky = mix(vec3(.98,1.18,1.52), vec3(.046,.103,.21), blue);
    sky *= .75 + .46*veils;
    // A cool open strip above the cloud line gives the escort room to cross.
    sky*=mix(vec3(1.),vec3(.28,.39,.61),early*smoothstep(.26,.52,v.y));
    // Distant rolling cloud tops. Sample a second point towards the sun for
    // a self-shadow approximation. The sun-facing edges stay much brighter.
    if (v.y < .38) {
        vec3 p = (v*104. + drift) * vec3(.073,.106,.056);
        float curl = cloud(planar*vec2(21.,26.) + vec2(13.,-17.) + veils);
        float mass = bank(p+.55*(curl-.5));
        float fill = smoothstep(.26,.67,mass+.18-v.y*1.54);
        float shade = bank(p+vec3(0.,.45,-.49));
        float light = smoothstep(-.28,.32,mass-shade+.16*v.y+.51*(curl-.5));
        vec3 deck = mix(vec3(.37,.49,.68),vec3(1.43,1.61,1.93),light);
        sky = mix(sky,deck,fill*(1.-smoothstep(.24,.38,v.y)));
    }
    float solar = .84*exp(-5.*r2) + 1.77*exp(-19.*r2) + 3.42*exp(-316.*r2);
    float cirrus = .34*early*exp(-48.*(v.y-.163)*(v.y-.163))*(.22+1.7*veils);
    sky += sun*(solar*(1.18-.39*veils)+cirrus);
    float zoom = .15*smoothstep(.985,1.04,editTime)+.85*smoothstep(2.035,2.096,editTime);
    return sky + parhelia(r/(1.+.49*zoom),altitude)*(1.-.38*zoom);
}

// Intersect the ray with each wingtip vortex in aircraft coordinates. The
// turbulent trail widens aft of the wing, and disappears behind solid parts.
float contrail(vec3 dir, float depth) {
    mat3 inv = transpose(mat3(wingView));
    vec3 eye = -inv * wingView[3].xyz;
    vec3 d = inv * dir;
    if (abs(d.x)<.065) return 0.;
    float side = sign(d.x);
    float hit = (12.34*side-eye.x)/d.x;
    if (hit < 0. || hit > depth) return 0.;
    vec3 p = eye + d*hit;
    float wake = -p.z;
    if (wake < 0. || wake > 30.) return 0.;
    float grow = smoothstep(0.,18.,wake);
    vec2 gust = textureLod(grainMap,vec2(.13*wake-seconds*4.1, 93.*side+.43)/512.,0.).rg-.5;
    float radius = .093 + grow*.61;
    float axis = .75 + .058*wake + gust.r*grow*.91;
    float dist = (p.y-axis)/radius;
    return exp(-1.8*dist*dist)*(.77+.38*gust.g)*smoothstep(0.,3.,wake)*(1.-smoothstep(5.,29.,wake));
}

// Foreground fog is integrated to the actual opaque depth, including partial
// MSAA coverage on propellers. A fully covered nose cuts off the solar flare.
vec3 approach(ivec2 px, vec3 ray, float scale, float ao) {
    float coverage = 0., depth = 0.;
    for (int i=0; i<SAMPLES; ++i) {
        float z = texelFetch(surface,px,i).w;
        coverage += float(z > .06);
        depth += z;
    }
    float fraction = 1.-coverage/float(SAMPLES);
    depth = coverage>0. ? depth/coverage : 138.;
    vec3 dir = normalize(ray);
    vec3 v = skyAxes*dir;
    vec3 light = normalize(moon.xyz);
    float r = length(dir-light);
    vec3 drift = vec3(31.3 + 1.77*seconds, 5.4 + .48*seconds, 23.2 - 11.1*seconds);
    vec3 raw = texelFetch(scene,px,0).rgb;
    vec3 c = raw - vec3(.625,.75,.875)*fraction;
    c = max(c,vec3(0.)) * (1.-ao*.76);
    float early = 1.-smoothstep(.35,.77,editTime);
    c *= mix(vec3(1.),vec3(1.33,1.08,.83),early);
    if (fraction > 0.) {
        vec3 sky = cloudSea(v,r,v.y-(skyAxes*light).y,drift);
        float trail = contrail(dir,138.*length(ray));
        c += (sky + vec3(.94,1.10,1.22)*trail)*fraction;
    }
    // Fine foreground layers sweep past the aircraft independently of the
    // distant deck. Longer sight lines accumulate stronger extinction.
    float far = min(55.,mix(depth,55.,fraction)*length(ray));
    float optical = 0.;
    if (far > .1) {
        const int layers = 7;
        for (int i=0; i<layers; ++i) {
            float z = far*((float(i)+.5)/float(layers));
            vec3 p = (v*z + drift)*vec3(.105,.146,.088);
            float density = smoothstep(.382,.738,bank(p));
            optical += (.00051 + .00036*z) * (.18+2.42*density);
        }
        optical *= far/float(layers);
        optical *= 1.-.48*smoothstep(.52,.83,editTime)*(1.-smoothstep(.96,1.,editTime));
        optical *= 1.-.82*smoothstep(.09,.54,v.y);
        optical *= .62+.38*smoothstep(15.,31.,far);
        // Thin strands close to the camera interrupt the more even distance fog.
        vec3 curl = (v*min(far,16.)+drift)*vec3(.28,.371,.096);
        float mist = smoothstep(.47,.708,bank(curl));
        optical += .19*mist*smoothstep(4.,26.,far);
        if (early > .0) {
            // A moving tendril crosses the distant transport but passes behind
            // the escorts. The wind shears the finer features of its edge.
            vec3 w = vec3(v.xy*vec2(5.1,12.9),6.7)+vec3(4.6,.94,2.81)*editTime;
            float wisp = bank(w);
            float y = v.y+.091-.119*editTime+.086*(wisp-.5);
            float bankDepth = .61 + 2.13*smoothstep(.29,.66,wisp);
            optical += early*exp(-51.*y*y)*bankDepth*smoothstep(12.,38.,far);
        }
    }
    vec3 fog = vec3(.86,1.027,1.29) + vec3(1.,.847,.622)*.75*exp(-9.*r*r);
    fog += vec3(.159,.094,.034)*early*exp(-14.*r*r);
    c = mix(c,fog,1.-exp(-optical));
    vec2 source = light.xy / max(.1,-light.z);
    float visible = textureLod(scene,.5+.5*source*lens,4.7+log2(scale)).g;
    float transmission = smoothstep(.07,.69,visible);
    vec2 ghost = ray.xy+.71*source;
    vec2 step = ray.xy-source;
    float streak = exp(-abs(step.y)*138.-abs(step.x)*3.9);
    float focus = 1.-.59*smoothstep(2.06,2.62,editTime);
    c += transmission * vec3(1.,.815,.564) * (.055*focus*exp(-22.*r*r)+.074*streak);
    c += early * vec3(.019,.011,.006)*exp(-5.4*r*r)*transmission;
    c += transmission * vec3(.007,.012,.011) * exp(-890.*dot(ghost,ghost));
    // Only split the sharp film image towards the edge, leaving atmospheric
    // scattering and the centre of the lens neutral.
    vec2 offset = ray.xy*dot(ray.xy,ray.xy)*.00164;
    c.rb += .56*(vec2(textureLod(scene,uv+offset,0.).r,
                      textureLod(scene,uv-offset,0.).b)-raw.rb);
    float lensEdge = dot(ray.xy*lens,ray.xy*lens);
    float upper=1.-smoothstep(.45,1.35,editTime);
    float vignette=1.-(.58+.15*upper)*smoothstep(.63,2.,lensEdge);
    vignette*=1.-(.24+.17*upper)*smoothstep(.23,.59,-v.y);
    vignette*=1.-.42*upper*smoothstep(.29,.48,v.y);
    // The near cloud bank falls away on the final focal setting.
    float lensPush=smoothstep(1.97,2.12,editTime);
    float nearCloud=exp(-5.*abs(v.y+.09));
    c+=fraction * (vec3(.22,.21,.186)+vec3(.21,.23,.28)*nearCloud)*(.3+.9*lensPush);
    float throat=smoothstep(2.13,2.88,editTime);
    // Once the nose occults the sun there must be no brown light floating
    // on the radar cover. Let a narrow anamorphic glint die on the glazing.
    float occlusion=1.-smoothstep(2.43,2.93,editTime);
    float contact=mix(.23,1.,transmission)*occlusion;
    c+=contact*vec3(.16,.083,.031)*throat*exp(-64.*r*r);
    float crown=exp(-13.*abs(step.x)-78.*abs(step.y-.218));
    float catchlight=smoothstep(2.52,2.80,editTime)*(1.-smoothstep(2.87,2.943,editTime));
    c+=vec3(.55,.32,.14)*catchlight*crown;
    // Fall through the shade of the flight deck. The last two exposures
    // pick up restrained lateral dispersion at the blurred wing tips.
    float hit=smoothstep(2.81,3.01,editTime);
    c*=mix(vec3(1.),vec3(.84,.91,1.19),hit*(1.-fraction));
    vec2 spread=ray.xy*vec2(.0037,.0014);
    c.rb+=hit*.17*(vec2(textureLod(scene,uv+spread,0.).r,
                textureLod(scene,uv-spread,0.).b)-raw.rb);
    return max(vec3(0.),c)*vignette;
}

// Unresolved flecks between the large, baked snow streaks. Intersect the ray
// with planes inside the actual snow banks and depth-test against the stage.
float flurries(vec3 ray, float depth, float scale) {
    float total = 0.;
    for (int i=0; i<2; ++i) {
        mat4 m = snowBank[i];
        if (dot(m[2].xyz, m[2].xyz) < .1) continue;
        vec3 origin = -(transpose(mat3(m)) * m[3].xyz);
        vec3 dir = transpose(mat3(m)) * ray;
        if (abs(dir.z) < .05) continue;
        for (int j=0; j<3; ++j) {
            float z = -4. - 5.5 * float(j);
            float d = (z - origin.z) / dir.z;
            if (d < .3 || d > depth) continue;
            vec2 p = (origin.xy + d * dir.xy) * 1.38 + vec2(j * 17, i * 91);
            vec3 samplePoint = textureLod(grainMap, (floor(p) + .5) / 512., 0.).rgb;
            vec2 delta = fract(p) - .14 - .72 * samplePoint.xy;
            float radius = .003 + .0018 * d / scale;
            float shine = samplePoint.z * samplePoint.z;
            vec2 drift = normalize(vec2(.07, -.24) - dir.xy / dir.z);
            vec2 streak = drift * (.013 + .047 * shine);
            float distanceLine = length(delta - streak * clamp(dot(delta,drift)/length(streak),-1.,1.));
            float light = 1. - smoothstep(.0, radius, distanceLine);
            total += .151 * light * shine * smoothstep(.4,2.8,d) * (1. - smoothstep(7.,22.,d));
        }
    }
    return total;
}

vec3 glare(float level) {
    // Tent filter each octave to avoid blocky halos on long thin light strips.
    vec2 delta = .59 * exp2(level) / vec2(textureSize(scene, 0));
    vec3 light = .25 * (textureLod(scene, uv+delta, level).rgb + textureLod(scene, uv-delta, level).rgb
                 + textureLod(scene, uv+vec2(-delta.x,delta.y), level).rgb
                 + textureLod(scene, uv+vec2(delta.x,-delta.y), level).rgb);
    float intensity = max(light.r, max(light.g, light.b));
    return min(light, vec3(3.)) * smoothstep(.085, .6, intensity);
}

#include "preview_fjord.glsl"
#include "preview_glare.glsl"

void main() {
    vec2 dims = vec2(textureSize(scene, 0));
    float scale = dims.y / 1080.;
    float depth = texelFetch(surface, ivec2(uv * dims), 0).w;
    // A small circle of confusion for very close passes; keep the squad sharp.
    float defocus = (.86 * (1. - smoothstep(.15, .85, depth))
                   + .43 * smoothstep(5., 20., depth)) * scale;
    vec4 sampleColor = textureLod(scene, uv, defocus);
    float ao = mix(sampleColor.a, textureLod(scene, uv, 1.76).a, .79);
    vec3 c = sampleColor.rgb * (1. - ao);
    vec2 ndc = 2. * uv - 1.;
    vec3 ray = vec3(ndc/lens, -1.);
    if (seconds < 2.65 && moon.w > 0.) {
        c = approach(ivec2(uv*dims),ray,scale,ao);
    } else if (editTime>=18.20 && editTime<21.70) {
        c = departure(ivec2(uv*dims),ray);
    } else {
        c = atmosphere(c, ray, depth);
        if(editTime>=3.30 && editTime<18.20)
            c=cabinLens(c,ray,depth,scale);
    }
    c += vec3(.58,.78,1.) * flurries(ray,depth,scale);
    float level = log2(scale);
    vec3 bloom = glare(level+2.8) * .058 + glare(level+4.6) * .044 + glare(level+6.4) * .031;
    if(editTime>=3.30 && editTime<13.55) bloom*=.67;
    c = (c + bloom) * (1.05 - .145 * dot(ndc, ndc));
    // Soft shoulder and a shallow toe. Add light, neutral dithering after transfer.
    c = c * (1.22 + .04 * c) / (1. + 1.18 * c);
    c *= mix(vec3(.73), vec3(1.), smoothstep(vec3(0.),vec3(.14),c));
    c = pow(clamp(c, 0., 1.), vec3(1./2.2));
    c += (noise(gl_FragCoord.xy + mod(seconds * 265.42, 37.)) - .5) * .010;
    outputColor = vec4(c, exposure);
}
#endif
#endif
