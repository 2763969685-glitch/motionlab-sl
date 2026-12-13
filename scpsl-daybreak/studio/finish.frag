#version 330
in vec2 uv;
out vec4 frag;
uniform sampler2D image,depthMap,titles;
uniform vec2 size;
uniform vec3 sun;
uniform float t,caption;
uniform int rain;
float hash(vec2 p){vec3 r=fract(p.xyx*.1031);r+=dot(r,r.yzx+33.33);return fract((r.x+r.y)*r.z);}
float sq(float x){return x*x;}
vec3 blur(vec2 p,float lod){
    vec2 d=exp2(lod)/size*.71;
    return .25*(textureLod(image,p+d,lod).rgb+textureLod(image,p-d,lod).rgb+textureLod(image,p+vec2(-d.x,d.y),lod).rgb+textureLod(image,p+vec2(d.x,-d.y),lod).rgb);
}
float depth(vec2 p){
    return .035/(1.000175-texture(depthMap,p).r);
}
float wet(vec2 uv,float k){
    vec2 p=uv*vec2(180,5.)*k;
    p.x+=p.y*6.35;
    p.y+=t*(3.79+k*1.34);
    vec2 f=fract(p)-.5;
    float r=hash(floor(p)+.5);
    return smoothstep(.88,1.,r)*exp(-sq(f.x*11.)-sq(f.y*6.));
}
void main(){
    vec2 p=uv-.5;
    vec2 aspect=vec2(size.x/size.y,1.);
    vec3 col=textureLod(image,uv,0).rgb;
    col.r=mix(col.r,textureLod(image,uv+p*.00154,0).r,.7);
    col.b=mix(col.b,textureLod(image,uv-p*.00154,0).b,.7);
    float z=depth(uv);
    float occ=0.;
    for(int i=0;i<12;i++){
        float a=2.39996*float(i);
        float radius=(2.+float(i)*1.64)*size.y/900.;
        float h=z-depth(uv+vec2(cos(a),sin(a))*radius/size);
        occ+=smoothstep(z*.007,z*.032,h)*(1.-smoothstep(.04*z,.28*z,h));
    }
    col*=1.-.058*occ;
    vec3 bright=blur(uv,2.5)*.114+blur(uv,4.25)*.13+blur(uv,5.9)*.21+blur(uv,7.)*.13;
    col+=max(vec3(0),bright-.044);
    vec2 delta=(uv-sun.xy)*aspect;
    float d=length(delta);
    float flare=sun.z;
    col+=flare*vec3(1.,.52,.21)*(.028/(.026+d*d*7.5)+.40*exp(-abs(delta.y)*280.)*exp(-2.85*abs(delta.x)));
    col+=flare*vec3(.046,.085,.135)*exp(-sq(length((p+(sun.xy-.5)*.7)*aspect)*16.));
    if(rain==1){
        float v=wet(uv,1.)+wet(uv,1.91)*.8+wet(uv,2.97)*.66;
        col+=v*vec3(.29,.352,.42);
    }
    col*=1.-.64*dot(p,p);
    col*=.92;
    col=(col*(2.51*col+.03))/(col*(2.43*col+.59)+.14);
    col=pow(clamp(col,0.,1.),vec3(.465));
    col=clamp((col-.38)*1.087+.356,0.,1.);
    col+=.015*(hash(gl_FragCoord.xy+fract(t)*802.)-.5);
    col*=smoothstep(.01,.37,t)*(1.-smoothstep(17.44,17.91,t));
    vec4 label=texture(titles,vec2(uv.x,1.-uv.y));
    if(t>15.78){
        float band=exp(-sq(p.y*5.2)-sq(p.x*1.9));
        col=mix(col,col*vec3(.34,.38,.45)+vec3(.02,.04,.07),caption*.62*band);
    }
    else {
        float shield=exp(-dot((uv-vec2(.15,.165))*vec2(4.6,5.8),(uv-vec2(.15,.165))*vec2(4.6,5.8)));
        float strength=t>11.2 ? .82 : .70;
        col=mix(col,col*.24+vec3(.01,.03,.05),caption*strength*shield);
    }
    col=mix(col,label.rgb,label.a*caption);
    frag=vec4(col,1.);
}