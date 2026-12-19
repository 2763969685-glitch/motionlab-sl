// Geometry inspection pass. Draw exactly the three primitive types from the
// game data, with the display colour gain used by Stage.Part. No textures,
// post-processing, camera exposure trick, scene replacement or shadow maps.
#ifdef VERTEX
in vec3 vertex, normal, size;
in mat4 part;
in float groupId;
in vec4 tint;
uniform mat4 pose[GROUPS];
uniform vec2 lens;
out vec3 point, direction;
flat out vec3 paint;
void main() {
    mat4 model=pose[int(groupId)]*part;
    point=(model*vec4(vertex*size*.5,1.)).xyz;
    direction=mat3(model)*(normal/size);
    paint=tint.rgb*(1.+.5*tint.a);
    gl_Position=vec4(point.xy*lens,-1.00035*point.z-.1400245,-point.z);
}
#else
in vec3 point, direction;
flat in vec3 paint;
uniform vec4 location[LIGHTS], energy[LIGHTS];
out vec4 fragment;
void main(){
    // Approximate a neutral client light probe with a cool upper hemisphere.
    // The illumination of the installed map is unavailable offline.
    vec3 n=normalize(direction);
    vec3 light=mix(vec3(.23,.248,.29),vec3(.75,.834,.91),.5+.5*n.y);
    vec3 sun=normalize(vec3(-.34,.87,.27));
    light+=.27*max(0.,dot(n,sun));
    vec3 glossy=vec3(0.);
    for(int i=0;i<LIGHTS;i++){
        vec3 v=location[i].xyz-point;
        float d=length(v);
        float radius=max(.01,location[i].w);
        if(d>=radius || d<.001) continue;
        vec3 L=v/d;
        vec3 H=normalize(L-normalize(point));
        float a=1.-d/radius;
        vec3 incident=energy[i].rgb*energy[i].w*a*a/(1.+.12*d*d);
        float incidence=max(0.,dot(n,L));
        light+=incident*incidence;
        glossy+=.073*incident*pow(max(0.,dot(n,H)),32.)*incidence;
    }
    vec3 col=pow(max(vec3(0.),paint),vec3(2.2))*light + glossy;
    fragment=vec4(pow(clamp(col,0.,1.),vec3(1./2.2)),1.);
}
#endif
