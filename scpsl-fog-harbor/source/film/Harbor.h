#pragma once
#include <cmath>

// The bay is expressed in metres above the waterline. The entire skyline is
// static; the forward flight and the depth between successive ridges create parallax.
inline void harbor(){
    const M sea=T(0,-600,0);
    const V water=C(0x386886), shallows=C(0x477d90),sand=C(0x9c9e8f),foam=C(0xcddbd3),
        seaShade=C(0x1f4256),wall=C(0x7a8586),asphalt=C(0x515e65),amber=C(0xe58b41),
        offwhite=C(0xdedcc9),glass=C(0x476d80),blue=C(0x34556b),steel=C(0x485762),
        rust=C(0xb45035),slate=C(0x374550),shade=C(0x333f47),lamp=C(0xffca69);
    constexpr float turn=6.28318531f;
    unsigned rng=12071;
    auto R=[&](){rng=rng*1664525u+1013904223u;return float(rng>>8)/16777216.f;};
    auto gauss=[](float x){return expf(-x*x);};
    auto shore=[&](float x) {
        return 1285.f+445.f*gauss((x-25.f)/526.f)-137.f*gauss((x+635)/243.f)
                +57.f*sinf(.0091f*x)+33.f*cosf(.0138f*x)+12.f*sinf(.0382f*x);
    };
    auto strip=[&](M m,V a,V b,float width,V c,int mat=0) {
        V d=(b-a);
        V r=simd_normalize(V{d.z,0,-d.x})*(width*.5f);
        quad(m,a-r,b-r,b+r,a+r,c,mat);
    };
    auto beam=[&](M m,V a,V b,float w,V color) {
        V seed=(fabsf(b.x-a.x)+fabsf(b.y-a.y)<.0001f)?V{0,1,0}:V{0,0,1};
        V s=simd_normalize(simd_cross(b-a,seed))*w*.5f;
        V r=simd_normalize(simd_cross(b-a,s))*w*.5f;
        quad(m,a+s+r,b+s+r,b+s-r,a+s-r,color);
        quad(m,a-s+r,b-s+r,b-s-r,a-s-r,color);
        quad(m,a+s+r,b+s+r,b-s+r,a-s+r,color);
        quad(m,a+s-r,b+s-r,b-s-r,a-s-r,color);
    };
    auto ribbon=[&](M m,V a,V b,float w,V color) {
        V v=simd_normalize(simd_cross(b-a,V{0,-.39f,1}))*w*.5f;
        quad(m,a+v,b+v,b-v,a-v,color);
    };
    auto plane=[&](M m,float x,float y,float z,float w,float l,V c,int mat=0) {
        V p={x,y,z},u={.5f*w,0,0},v={0,0,.5f*l};
        quad(m,p-u-v,p-u+v,p+u+v,p+u-v,c,mat);
    };
    auto prism=[&](M m,float x,float y,float z,float w,float h,float l,V c,V roof,int material=8) {
        V p={x,y,z},u={w*.5f,0,0},v={0,0,l*.5f},r={0,h,0};
        V a=p-u-v,b=p-u+v,d=p+u-v,e=p+u+v;
        quad(m,a,b,b+r,a+r,c,material);quad(m,b,e,e+r,b+r,c,material);
        quad(m,e,d,d+r,e+r,c,material);quad(m,d,a,a+r,d+r,c,material);
        quad(m,a+r,b+r,e+r,d+r,roof);
    };
    auto vesselShadow=[&](float x,float z,float extent,float h,float height,V color,int mat=0) {
        V a={x,height,z},b=a+V{1.365f*h,0,-1.342f*h};
        strip(sea,a,b,extent,color,mat);
    };
    plane(sea,0,0,11300,45000,21800,water,9);
    // Sandy shoals, broken seawalls and a terraced highway around the bay.
    for(int i=-320;i<320;i++) {
        float x=i*13.f,u=x+13.f,z=shore(x),v=shore(u);
        V a={x,0,z},b={u,0,v},lift={0,6,0};
        for(int j=0;j<3;j++){
            float y=.14f+j*.035f;
            V lower={0,y,-(3-j)*23.f},upper={0,y,-(2-j)*23.f};
            quad(sea,a+lower,a+upper,b+upper,b+lower,water+(shallows-water)*((j+1)/3.f),9);
        }
        quad(sea,a,a+lift,b+lift,b,wall);
        V rear={0,0,3750},q={0,0,26},lip={0,.07f,4};
        quad(sea,a+lift,a+lift+rear,b+lift+rear,b+lift,asphalt);
        quad(sea,a+lift+lip,a+lift+q+lip,b+lift+q+lip,b+lift+lip,sand*.84f);
        strip(sea,a+lift+lip,b+lift+lip,4.f,offwhite);
        strip(sea,a+V{0,6.13f,16},b+V{0,6.13f,16},12.f,steel);
        if(i%2==0)strip(sea,a+V{0,6.19f,16},b+V{0,6.19f,16},1.15f,offwhite);
        if(R()>.36f)strip(sea,a+V{0,.32f,-4},b+V{0,.32f,-4},1+R()*2,foam);
    }
    // A narrow old town gives way to two high-rise clusters. The skyline is
    // deliberately asymmetrical, leaving the centre of the bay open to the title.
    const V facades[]={C(0x9ca9a9),C(0xb6b4a9),C(0x8d9da4),C(0x82939a),C(0xcabdb0),
        C(0x627d8c),C(0x98a9b3),C(0x858d91),C(0x748c95),C(0xd0cec1)};
    const V roofs[]={C(0x838986),C(0x6e808b),C(0xa2a7a1),C(0xbcc2b8),C(0x9b6b5d)};
    for(int iz=0;iz<44;iz++)for(int ix=-53;ix<=53;ix++){
        float x=ix*43.f+(R()-.5f)*6, z=1178.f+iz*47.f+(R()-.5f)*7;
        if(z<shore(x)+58.f||fabsf(x)>.772f*z+140|| (iz%9==3) || ix%12==3 || R()<.047f)continue;
        if(fabsf(x+474)<58 && fabsf(z-1680)<60)continue;
        if(x>375 && x<824 && z<1610)continue;
        float density=.91f*gauss((x+482)/277)*gauss((z-1750)/305)
                  +.64f*gauss((x-592)/332)*gauss((z-1990)/272)
                  +.35f*gauss((x+99)/346)*gauss((z-2300)/271);
        float w=19+R()*17,h=12+R()*33+density*(49+R()*152),l=22+R()*16;
        V color=facades[int(R()*10)],roof=roofs[int(R()*5)];
        if(h>82.f){color=R()>.45f?glass:C(0x708b9a);roof=C(0x9ba5a7);}
        float maxHeight=h;
        for(int test=0;test<4;test++){
            float dx=x+maxHeight*1.365f;
            float limit=(z-26-shore(dx))/1.342f;
            maxHeight=fmaxf(5.f,fminf(maxHeight,limit));
        }
        vesselShadow(x,z,(w+l)*.657f,maxHeight,6.37f+R()*.39f,shade*(.90f+R()*.16f));
        prism(sea,x,6,z,w,h,l,color,roof);
        // Fine, warm edging on the nearest parapets.
        if(z<2290.f && (ix+iz)%3==0){
            plane(sea,x,h+6.27f,z-l*.5f,w,1.8f,offwhite);
            plane(sea,x-w*.5f,h+6.27f,z,1.8f,l,offwhite);
        }
        if(h>68 || (z<2050 && R()>.43f)){
            prism(sea,x+w*.12f,h+6,z-l*.08f,w*.55f,h>92?10:4,l*.49f,steel,wall,0);
            if(h>119){
                prism(sea,x,6+h*.73f,z,w+1.2f,2.2f,l+1.2f,offwhite,offwhite,0);
                ribbon(sea,V{x,h+12,z},V{x,h+38,z},1.8f,steel);
            }
        }
        if(h<67 && R()<.12f && z<2200)plane(sea,x,6+h+.26f,z,w*.66f,l*.64f,C(0x577387));
    }
    // Staggered rectangular crown and paired white fins of the harbour beacon.
    for(int i=0;i<4;i++) {
        float h=287.f-39*i,x=-501.f+18*i,z=1672.f+4*i;
        prism(sea,x,6,z,20,h,51,blue,offwhite);
        for(float d:{-1.f,1.f})
            box(sea,V{x+d*8.9f,6+h*.5f,z-26},V{2.7f,h+7,3},offwhite);
        for(int r=1;r<=6;r++)
            box(sea,V{x,6+h*r/7,z-26},V{19,1.8f,2},wall);
    }
    vesselShadow(-474,1670,78,70,7,shade);
    rod(sea,V{-501,290,1670},V{-501,344,1670},1.49f,offwhite);
    box(sea,V{-501,345,1670},V{3,3,3},C(0xff5c29),3);
    // Distant districts recede towards the mountains.
    for(int i=0;i<1190;i++){
        float z=3200+R()*2160,x=(R()-.5f)*z*1.48f,h=26+R()*82;
        prism(sea,x,0,z,42+R()*47,h,43+R()*58,facades[int(R()*10)],wall);
    }
    // Container port with four lattice booms, a grain silo and stepped jetties.
    const V cargo[]={C(0xb54c34),C(0xbb703d),C(0xcfab62),C(0x497279),C(0x385687),C(0xccd1c3)};
    auto crane=[&](float x,float z,float scale,float yaw) {
        M m=sea*T(x,9,z)*RY(yaw)*S(scale,scale,scale);
        for(float s:{-1.f,1.f}){
            for(float p:{-1.f,1.f}){
                box(m,V{s*11,1,p*13},V{4,4,8},steel);
                beam(m,V{s*11,2,p*13},V{s*7,32,p*10},3.1f,amber);
                beam(m,V{s*7,32,p*10},V{s*4,65,0},1.9f,amber);
            }
            beam(m,V{s*8,31,24},V{s*8,31,-65},2.1f,amber);
            beam(m,V{s*8,36,24},V{s*8,36,-65},1.5f,rust);
            for(int i=0;i<15;i++){
                float lag=i%2==0?0:5;
                beam(m,V{s*8,31+lag,24.f-6*i},V{s*8,36-lag,18.f-6*i},.91f,amber);
            }
            for(float reach:{-65.f,-39.f,23.f})
                ribbon(m,V{s*4,65,0},V{s*8,36,reach},1.1f,steel);
        }
        box(m,V{0,33,0},V{18,5,30},rust);
        box(m,V{0,32,20},V{17,8,13},offwhite);
        box(m,V{0,65,0},V{11,2,4},amber);
        box(m,V{0,34,-47},V{16,5,8},offwhite);
        ribbon(m,V{0,32,-47},V{0,20,-47},1.4f,steel);
        box(m,V{0,20,-47},V{6,2,5},rust);
        vesselShadow(x,z,14,63*scale,.48f,seaShade,9);
    };
    for(int dock=0;dock<6;dock++){
        const float x=-299+118.f*dock,z=shore(x)-(dock==1||dock==4?158.f:73.f);
        float length=shore(x)+123-z,w=dock==5?90:73;
        prism(sea,x,0,z+.5f*length,w,9,length,steel,wall,0);
        plane(sea,x,9.19f,z+6,w-4,2,offwhite);
        plane(sea,x,9.17f,z+length*.5f,8,length,asphalt);
        if(dock!=1&&dock!=4)crane(x+9,z+15,.86f+.23f*R(),-.15f+.29f*R());
        for(int i=0;i<7;i++)for(int j=0;j<6;j++){
            if(R()<.17f)continue;
            float side=j<3?-1.f:1.f;
            prism(sea,x+side*(9.f+(j%3)*8),9,z+42+i*15,7,(R()>.37f?5:10),13,cargo[int(R()*6)],wall,0);
        }
        for(int j=-1;j<=1;j+=2)
            for(float p=9;p<length;p+=23)box(sea,V{x+j*w*.5f,5,z+p},V{2.2f,10,4},slate);
    }
    for(int i=0;i<7;i++){
        float x=505.f+29.f*i,z=shore(x)-53;
        prism(sea,x,0,z+102,29.4f,10,204,wall,wall,0);
        for(int k=0;k<2;k++){
            V p={x,10,z+22+34*k};
            float h=42+R()*16;
            rod(sea,p,p+V{0,h,0},13,offwhite);
            rod(sea,p+V{0,h-9,0},p+V{0,h-5,0},13.18f,rust);
            rod(sea,p+V{0,h,0},p+V{0,h+5,0},7.5f,wall);
        }
        prism(sea,x,10,z+115,25,24,72,wall,C(0x707e87),0);
    }
    for(float x:{-980.f,-805.f,855.f,1030.f}) {
        float z=shore(x)-62;
        prism(sea,x,0,z+80,72,8,160,wall,sand,0);
        crane(x-16,z+9,1,-.18f);crane(x+17,z+13,1.11f,.15f);
    }
    // Small cargo vessels. Two narrowing wakes are cut into the sea plane.
    auto ship=[&](float x,float z,float yaw,float size,int type) {
        M m=sea*T(x,0,z)*RY(yaw)*S(size,size,size);
        V paint=type==0?rust:blue;
        V outline[]={V{-9,0,-44},V{9,0,-44},V{10,0,-34},V{10,0,25},V{7.6f,0,35},V{0,0,49},V{-7.6f,0,35},V{-10,0,25},V{-10,0,-34}};
        for(int i=0;i<9;i++){
            V a=outline[i],b=outline[(i+1)%9],u={0,8,0},v={0,1.9f,0};
            quad(m,a,b,b+u,a+u,paint);quad(m,a+v,b+v,b+u,a+u,slate);
            tri(m,a+u,b+u,u,wall);
            strip(m,a+u,b+u,1,offwhite);
        }
        prism(m,0,8,-29,16,9,13,offwhite,offwhite,0);
        prism(m,0,17,-29,18,3.8f,10,blue,offwhite,0);
        box(m,V{0,21,-29},V{19,1,12},offwhite);
        box(m,V{4,20,-36},V{5,10,4},rust);
        box(m,V{4,24,-36},V{5.2f,2.8f,4.2f},slate);
        beam(m,V{0,21,-29},V{0,31,-29},.92f,offwhite);
        beam(m,V{-4,28,-29},V{4,28,-29},1,offwhite);
        for(int j=0;j<4;j++)for(int k=-1;k<=1;k++){
            V c=cargo[int(R()*6)];
            prism(m,k*5.87f,8,-15+12.f*j,5.5f,R()>.35f?6:3.5f,11,c,c*1.2f,0);
        }
        if(type!=0)for(float s:{-1.f,1.f}){
            tri(m,V{s*6,.85f,37},V{s*41,.85f,-171},V{s*23,.85f,-109},C(0x7198a8),9);
            for(int j=0;j<30;j++){
                float d=R()*160,x=s*(7+.169f*d+R()*2);
                strip(m,V{x,.97f,32-d},V{x+s*2,.97f,22-d},.52f+R()*2,foam);
            }
        }
        vesselShadow(x,z,19*size,13*size,.74f,seaShade,9);
    };
    ship(-92,1128,-1.19f,1.04f,1);ship(155,1362,2.40f,.66f,1);
    ship(-248,1450,.06f,.71f,0);ship(-641,1090,-.65f,.47f,1);
    ship(-352,932,.92f,.39f,1);ship(397,1123,1.04f,.51f,1);
    // An angled, twin-pylon suspension bridge, with a cambered span and
    // individually hung deck sections. Projections lie just above the water.
    V start={-45,0,643},end={963,0,1500};
    float span=simd_length(end-start);
    V axis=(end-start)/span,across={axis.z,0,-axis.x};
    auto bridge=[&](float f,float x,float h)->V{
        return start+axis*(span*f)+across*x+V{0,24.f+24.f*sinf(f*3.14159f)+h,0};
    };
    auto droop=[&](float f){
        float d=(f-.5f)/.193f;
        return (fabsf(d)<1?8+115*d*d:123*powf(fmaxf(0.f,1-(fabsf(d)-1)*.62866f),1.8f));
    };
    auto onSea=[&](V p)->V{return {p.x+p.y*1.365f,.67f,p.z-p.y*1.342f};};
    for(int i=0;i<84;i++){
        float a=float(i)/84,b=float(i+1)/84;
        V p=bridge(a,0,0),q=bridge(b,0,0);
        strip(sea,onSea(p),onSea(q),30,seaShade,9);
        strip(sea,p,q,30,asphalt);
        for(float s:{-1.f,1.f}) {
            V z0=bridge(a,15*s,2),z1=bridge(b,15*s,2);
            quad(sea,z0,z1,z1-V{0,7,0},z0-V{0,7,0},wall);
            strip(sea,z0,z1,1.65f,offwhite);
            V a0=bridge(a,15*s,droop(a)),b0=bridge(b,15*s,droop(b));
            ribbon(sea,a0,b0,2.9f,offwhite);
            if(i%2==0 && droop(a)>2.9f)ribbon(sea,z0,a0,1.22f,offwhite);
        }
        strip(sea,p+V{0,.29f,0},q+V{0,.29f,0},1.75f,amber);
        if(R()>.59f)box(sea,p+across*(R()>.5f?7:-7)+V{0,1.9f,0},V{3.8f,3.6f,5.5f},R()>.6f?rust:offwhite);
        if((i<25||i>59)&&i%7==0)
            beam(sea,V{p.x,0,p.z},p,7,wall);
    }
    for(float f:{.307f,.693f}){
        V p=bridge(f,0,0);
        prism(sea,p.x,0,p.z,42,9,46,steel,wall,0);
        for(float s:{-1.f,1.f}){
            V top=bridge(f,s*15,133),bottom=bridge(f,s*21,0);bottom.y=4;
            beam(sea,bottom,top,9,offwhite);
            beam(sea,top-V{0,18,0},top,9.7f,rust);
            box(sea,top,V{4,3,4},lamp,3);
            strip(sea,bottom-V{0,3.3f,0},onSea(top),10,seaShade,9);
        }
        for(float h:{-6.f,57.f,114.f})beam(sea,bridge(f,-16,h),bridge(f,16,h),7,offwhite);
    }
    // A little breakwater and a striped lighthouse frame the near right edge.
    M rock=sea*T(-473,0,1017)*RY(.38f);
    for(int i=0;i<54;i++) {
        auto coast=[&](int n,float r,float h)->V{
            float a=turn*(n%54)/54,amp=1+.13f*sinf(7*a)+.082f*sinf(13*a)+.132f*cosf(3*a);
            return {r*amp*73*cosf(a),h,r*amp*42*sinf(a)};
        };
        for(int j=0;j<3;j++){
            V a=coast(i,1-.16f*j,6.f*j),b=coast(i+1,1-.16f*j,6.f*j);
            V c=coast(i+1,.84f-.16f*j,6.f*(j+1)),d=coast(i,.84f-.16f*j,6.f*(j+1));
            quad(rock,a,b,c,d,(j==2?C(0x686f5a):C(0x555a57))*(.72f+.61f*R()));
            if(j==2)tri(rock,d,c,V{0,18,0},C(0x747d67));
            if(j==0){
                strip(rock,coast(i,1.039f,.72f),coast(i+1,1.039f,.72f),R()*3.4f,foam);
                quad(rock,coast(i,1,.52f),coast(i+1,1,.52f),coast(i+1,1.32f,.52f),coast(i,1.32f,.52f),shallows,9);
            }
        }
    }
    auto tower=[&](float y0,float y1,float r0,float r1,V c,int mat=0){
        for(int i=0;i<18;i++) {
            auto polar=[&](int j,float y,float r)->V{float a=turn*j/18.f;return {r*cosf(a),y,r*sinf(a)};};
            V a=polar(i,y0,r0),b=polar(i+1,y0,r0),d=polar(i,y1,r1),e=polar(i+1,y1,r1);
            quad(rock,a,b,e,d,c,mat);
            tri(rock,d,e,V{0,y1,0},c,mat);
        }
    };
    tower(18,23,11,11,wall);
    tower(23,36,9.2f,8,offwhite);
    tower(36,48,8,6.8f,rust);
    tower(48,61,6.8f,5.6f,offwhite);
    tower(61,64,8.5f,8.5f,slate);
    tower(64,72,4.8f,4.8f,lamp,3);
    tower(72,78,7,1.1f,rust);
    for(int i=0;i<9;i++){
        float a=turn*i/9;
        V p={4.81f*cosf(a),64,4.81f*sinf(a)};
        ribbon(rock,p,p+V{0,8,0},.68f,slate);
    }
    prism(rock,-19,18,3,16,9,25,offwhite,rust);
    vesselShadow(-473,1017,14,68,.97f,seaShade,9);
    // A belt of trees and scattered lights separates the hard edge of the
    // waterfront from the square grids further up the valley.
    auto pine=[&](float x,float y,float z,float h,float w) {
        V p={x,y,z},top=p+V{w*.26f,h,0},q=p+V{0,h*.33f,0};
        V tint=R()<.16f?C(0x697458):R()<.62f?C(0x395752):C(0x4d6156);
        for(int k=0;k<4;k++){
            float a=k*turn*.25f,b=(k+1)*turn*.25f;
            V u=q+V{cosf(a)*w,0,sinf(a)*w},v=q+V{cosf(b)*w,0,sinf(b)*w};
            tri(sea,u,v,top,tint*(.8f+.35f*R()));
            tri(sea,u,v,p,tint*.71f);
        }
        vesselShadow(x,z,w*1.23f,h*.75f,y+.26f,C(0x364545));
    };
    for(int i=-164;i<=164;i++) {
        float x=8.4f*i,z=shore(x);
        if(fabsf(x)<346 || (x>472 && x<727) || (x>795 && x<1065) || (x<-770 && x>-1035))continue;
        pine(x,6.23f,z+30+R()*5,12+R()*12,6+R()*5);
        if(i%2==0)pine(x+R()*8,6.23f,z+41,9+R()*18,7+R()*5);
        if(i%3==0) {
            V p={x,6.34f,z+6};
            ribbon(sea,p,p+V{0,10,0},.76f,steel);
            box(sea,p+V{0,10,0},V{1.9f,1.4f,1.9f},lamp,3);
        }
    }
    for(int row=0;row<5;row++){
        float z=1178+47.f*(3+9*row);
        for(int i=-151;i<151;i++){
            float x=13.f*i;
            if(z<shore(x)+80 || (x>375 && x<824 && z<1610))continue;
            if(fabsf(x)>.735f*z)continue;
            plane(sea,x,6.091f,z,13.1f,27,steel);
            plane(sea,x,6.21f,z,7,.94f,offwhite);
            if(i%17==0)plane(sea,x,6.32f,z+6,5.74f,3.32f,lamp,3);
            if(i%5==0)continue;
            pine(x,6.2f,z+18,10+R()*15,5+R()*4);
            pine(x,6.2f,z-18,10+R()*15,5+R()*4);
        }
    }
    // Low terraced warehouses give the skyline a varied base below the towers.
    for(int j=0;j<8;j++)for(int i=0;i<16;i++){
        float x=392+i*27.f,z=1330.f+j*34;
        if(shore(x)>z-27 || (x>490&&x<716&&z<shore(x)+174)) continue;
        float h=12+R()*17;
        V r=R()<.54f?C(0x7c8c95):C(0x9e5943);
        prism(sea,x,6,z,23,h,29,wall,steel);
        V a={x,h+6,z-14.5f},b={x,h+6,z+14.5f},y={0,6,0},u={11.5f,0,0};
        quad(sea,a-u,b-u,b+y,a+y,r);
        quad(sea,a+u,b+u,b+y,a+y,r);
        tri(sea,a-u,a+u,a+y,offwhite);
        tri(sea,b-u,b+u,b+y,offwhite);
        vesselShadow(x,z,19,h*.6f,6.66f,shade);
    }
    // Tugboats riding the chop, with a pale vee at the stern.
    for(int j=0;j<10;j++){
        float x=-406+R()*779,z=871+R()*463;
        if(fabsf(x+92)<64 || fabsf(x-155)<46 || (z>=shore(x)-186))continue;
        M tug=sea*T(x,0,z)*RY(R()*turn);
        prism(tug,0,0,0,4,1.88f,12,offwhite,wall,0);
        prism(tug,0,1.88f,1,3.7f,2.1f,5.5f,slate,offwhite,0);
        for(float side:{-1.f,1.f}){
            tri(tug,V{0,.59f,6},V{side*7,.59f,-31},V{side*9,.59f,-30},C(0x94b3be),9);
            strip(tug,V{0,.65f,6},V{side*6,.65f,-21},.68f,foam);
        }
    }
    // Three interlocking mountain belts. Low frequency ridges determine the
    // silhouette; rock facets, snow line and shadowed gullies vary at smaller scales.
    auto hash=[](unsigned p){
        p^=p>>16;p*=0x7feb352du;p^=p>>15;p*=0x846ca68bu;p^=p>>16;
        return float(p&65535)/32767.5f-1;
    };
    auto noise=[&](float x,float z){
        int i=int(floorf(x)),j=int(floorf(z));float a=x-i,b=z-j;
        unsigned h=unsigned(i)*21723u+unsigned(j)*66887u;
        return (1-b)*((1-a)*hash(h)+a*hash(h+21723u))+b*((1-a)*hash(h+66887u)+a*hash(h+88610u));
    };
    for(int layer=0;layer<3;layer++){
        const float horizon[]={5350,9380,16500},rise[]={382,810,1300},depth[]={2150,3900,5540};
        const int nx=300,nz=40;
        V prev[nx+1],curr[nx+1];
        auto summit=[&](int i,int j)->V{
            float u=(i+.27f*hash(8817u*i+37u*j))/nx-.5f;
            float v=(j+.27f*hash(4417u*i+673u*j))/nz;
            float x=2.12f*horizon[layer]*u;
            float k=u*22+layer*13.46f;
            float z=horizon[layer]+depth[layer]*(v*1.75f-1);
            float crease=(v-.56f)*3.13f+.28f*sinf(3.3f*k)+.34f*noise(k*1.5f,v*2);
            float a=1-.636f*fabsf(crease);
            float knoll=.26f*sinf(2.21f*k+.87f)+.1f*cosf(4.9f*k)+.24f*noise(k*1.44f,7*v)
                       +.13f*noise(k*4.1f,14*v)+.086f*noise(k*8.39f,22*v);
            float h=rise[layer]*fmaxf(.005f,a+knoll);
            if(j==0)h=-4;
            return {x,h,z};
        };
        auto facet=[&](V a,V b,V c,int i,int j){
            V n=simd_normalize(simd_cross(b-a,c-a));if(n.y<0)n=-n;
            float h=(a.y+b.y+c.y)/3,alt=h/rise[layer],r=hash(i*471u+j*233u);
            float rockiness=.10f*r+.18f*noise(a.x*.0028f,a.z*.002f);
            float snow=(layer==2?.58f:layer==1?.74f:1.38f)+.36f*(1-n.y)+rockiness;
            V col=layer==0?C(0x314d50):layer==1?C(0x5a707f):C(0x78909e);
            if(alt>snow)col=layer==1?C(0xdce6e3):C(0xeff2ec);
            else if(alt>snow-.119f)col=C(0x96acb4);
            else if(alt>.49f+rockiness)col=layer==0?C(0x455c5d):C(0x607386);
            col*=.96f+.078f*r;
            face(sea,a,b,c,n,n,n,col,0);
        };
        for(int j=0;j<=nz;j++){
            for(int i=0;i<=nx;i++)curr[i]=summit(i,j);
            if(j)for(int i=0;i<nx;i++){
                if((j+i)%2==0){facet(prev[i],curr[i],curr[i+1],i,j);facet(prev[i],curr[i+1],prev[i+1],i+671,j);}
                else{facet(prev[i],curr[i],prev[i+1],i,j);facet(prev[i+1],curr[i],curr[i+1],i+883,j);}
            }
            for(int i=0;i<=nx;i++)prev[i]=curr[i];
        }
    }
}
