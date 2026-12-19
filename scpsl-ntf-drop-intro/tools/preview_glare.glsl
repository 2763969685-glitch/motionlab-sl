// Wide dynamic range inside the unlit cargo deck. Use the aperture, emissive
// strips and depth to form a directional glow without lifting the whole cabin.
vec3 cabinLens(vec3 c,vec3 ray, float z, float scale) {
    float t=editTime;
    float deck=float(t<5.65);
    float ramp=float(t>=5.65 && t<8.30);
    float overhead=float(t>=12.6 && t<13.55);
    float red=float(t<13.55);
    float outside=smoothstep(17.70,18.13,t);
    vec2 plane=ray.xy*lens;
    float r2=dot(plane,plane);
    float edge=smoothstep(.29,1.52,r2);
    float dusk=.075 + .081*smoothstep(3.46,5.38,t);
    float lift=mix(.325,.52,overhead);
    if(deck>0.) lift=dusk;
    if(ramp>0.) lift=.295;
    if(red<.5) lift=.772;
    // Ice in the daylight, neutral deep blacks, local warm signal lights.
    vec3 balance=mix(vec3(1.04,1.017,.994),vec3(1.28,.82,.785),red);
    vec3 exposed=max(vec3(.00035),(c-vec3(.0027,.0042,.0061)*red)*balance)*lift;
    exposed*=1.-.46*edge;
    if (t<8.30 || t>=17.62) {
        float open=smoothstep(4.42,5.13,t);
        float backdrop=smoothstep(25.1,27.0,z);
        if(t>=17.62) backdrop=smoothstep(54.,81.,z);
        float halo=smoothstep(.05,1.,textureLod(scene,uv,max(2.,5.4+log2(scale))).b);
        float distanceGlow=smoothstep(12.,25.,z);
        if(ramp>.5) backdrop=smoothstep(24.,27.,z);
        vec3 mist=vec3(.43,.76,1.20);
        vec3 sky=vec3(2.74,3.92,5.47)*(.72+.42*cloud(ray.xy*vec2(6.,17.)));
        if(ramp>.5) sky*=1.18;
        exposed=mix(exposed,sky,backdrop);
        exposed+=vec3(.198,.31,.42)*distanceGlow*(1.-backdrop);
        exposed+=mist*halo*open*(.081+.19*deck);
        if(deck>0.) exposed+=vec3(.095,.223,.52)*open*exp(-4.3*r2)*halo;
        exposed+=outside*vec3(.24,.53,1.)*smoothstep(.21,.88,z*.075)*.46;
    }
    // Overhead camera and ramp lens pick up small colored glints as they swing.
    float arc =exp(-143.*pow(length(plane*vec2(.88,.48))-.785,2.));
    float reflection=arc*smoothstep(.24,.8,plane.x)*exp(-1.3*abs(plane.y));
    float hot=.027+.12*exp(-6.*abs(t-8.66))+.11*exp(-4.*abs(t-13.51));
    float warm=1.-smoothstep(13.56,13.94,t);
    exposed+=vec3(1.,.38,.07)*reflection*hot*(.18+.82*warm);
    float flash=exp(-pow((t-5.68)/.046,2.));
    exposed+=flash*vec3(.094,.116,.154)*(.33+.67*noise(gl_FragCoord.xy));
    return exposed;
}
