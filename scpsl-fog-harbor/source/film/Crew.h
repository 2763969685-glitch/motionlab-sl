#pragma once
#include "Tailor.h"
// All figures face down the loading deck (+Z). Dimensions in metres.
namespace crew {
const V rubber=C(0x191e24), charcoal=C(0x252f38),gun=C(0x505962),al=C(0xa3aeb3),web=C(0x323a40),boneWhite=C(0xe3d9bd);
struct Style {V jacket,plate,paint,trim,lens,lamp;};
const Style styles[]={
 {C(0x1c4165),C(0x2b4152),C(0x293b4e),C(0x7cbfc6),C(0x10547a),C(0x76edff)},
 {C(0x234e75),C(0x2d465f),C(0x263746),C(0xeec378),C(0x185475),C(0x91e3ff)},
 {C(0x284861),C(0x314756),C(0x354651),C(0xa1bdce),C(0x20536a),C(0xa1dbff)},
 {C(0x254461),C(0x203749),C(0x283946),C(0x86c2dd),C(0x165278),C(0x75d6ff)},
 {C(0x234e75),C(0x2d465f),C(0x263746),C(0xeec378),C(0x185475),C(0x91e3ff)}};
void pouch(M m,float w,float h,float d,V col,bool clasp=true){
    box(m,V{0,0,0},V{w,h,d},col,5,.009);
    box(m,V{0,h*.23f,d*.44f},V{w+.004f,h*.44f,.018f},col*1.16f,5,.006);
    if(clasp){
        box(m,V{0,.004f,d*.56f},V{w*.29f,h*.72f,.009f},rubber,5);
        box(m,V{0,0,d*.64f},V{w*.42f,.024f,.012f},gun,1,.003);
        box(m,V{0,.002f,d*.72f},V{w*.28f,.010f,.006f},rubber,4);
    }
    for(float s:{-1.f,1.f})box(m,V{s*w*.43f,-h*.23f,d*.51f},V{.0025f,h*.36f,.0015f},col*.64f,5);
}
// A cloth hood, moulded brow and two separately coated oculars are distinct surfaces.
void helmet(M frame0,Style s,int ix){
    M m=frame0*S(.876f,.939f,.916f);
    tailor::Surface skin(m);
    loft(m,{{-.181,.057,.071,0,.022},{-.154,.08,.091,0,.03},{-.113,.103,.11,0,.024},{-.062,.115,.127,0,.015},{.012,.123,.127},{.063,.113,.114},{.091,.075,.085}},C(0x19232d),5,.8,26);
    loft(m,{{-.022,.128,.14,0,-.013},{.029,.14,.151,0,-.014},{.087,.131,.144,0,-.016},{.117,.113,.131,0,-.019},{.14,.081,.102,0,-.021},{.154,.048,.058,0,-.016},{.157,.01,.013}},s.paint,0,.83,32);
    loft(m,{{-.033,.131,.14,0,-.01},{-.022,.135,.146,0,-.011},{-.014,.135,.147,0,-.011}},rubber,4,.84,32);
    loft(m,{{-.009,.136,.148,0,-.011},{.003,.136,.149,0,-.011}},web,4,.85,32);
    for(float d:{-1.f,1.f}){
        M side=m*T(.125f*d,.006f,-.01f)*RY(d*pi/2);
        box(side,V{0,.027,.013},V{.166,.044,.019},charcoal,4,.008);
        for(int i=-3;i<=3;i++)box(side,V{i*.018f,.028,.025},V{.009,.025,.006},gun,1);
        box(side,V{0,-.054,.014},V{.099,.116,.032},rubber,4,.015);
        box(side,V{0,-.049,.032},V{.081,.093,.023},s.plate,0,.011);
        rod(side,V{0,-.049,.041},V{0,-.049,.048},.032,gun,1);
        rod(side,V{0,-.049,.049},V{0,-.049,.051},.028,charcoal,4);
        tailor::patch(side*T(0,-.049,.052),15,.038,.013,boneWhite);
        for(float x:{-.071f,.071f})rod(side,V{x,.024,.026},V{x,.024,.031},.006,al,1);
        cable(m,{V{.109f*d,-.04f,.071f},V{.105f*d,-.094f,.091f},V{.071f*d,-.136f,.116f},V{.028f*d,-.151f,.129f}},.012,charcoal);
        cable(m,{V{.081f*d,.053f,.133f},V{.08f*d,.098f,.101f},V{.066f*d,.138f,.029f},V{.064f*d,.132f,-.073f},V{.061f*d,.093f,-.127f}},.0065,s.plate,0);
        cable(m,{V{.117f*d,.048f,-.081f},V{.144f*d,.039f,-.037f},V{.167f*d,-.002f,-.019f},V{.169f*d,-.048f,-.034f}},.003,al,1);
        M eye=m*T(.061f*d,-.028f,.128f)*RY(.358f*d)*RX(-.068f);
        tailor::shield(eye,V{.069,.049,.032},C(0x121820),4,.13*d);
        tailor::shield(eye*T(0,0,.018),V{.061,.040,.018},C(0x505d66),1,.13*d);
        tailor::shield(eye*T(0,0,.023),V{.057,.037,.017},C(0x111821),4,.13*d);
        tailor::shield(eye*T(0,0,.029),V{.052,.032,.016},s.lens,11,.135*d);
        for(float y:{-.02f,.018f})rod(eye,V{d*.059f,y+.009f,.011f},V{d*.059f,y+.009f,.017f},.0029,al,1);
    }
    M peak=m*T(0,.023,.136)*RX(-.23f);
    box(peak,V{0,0,0},V{.203,.019,.065},charcoal,4,.008);
    box(peak,V{0,.012,.007},V{.172,.015,.044},s.paint,0,.006);
    M badge=m*T(0,.067,.132)*RX(-.316f);
    box(badge,V{0,0,0},V{.094,.055,.024},charcoal,4,.007);
    box(badge,V{0,.001,.012},V{.081,.042,.006},gun,1,.002);
    tailor::patch(badge*T(0,.001,.016),12,.064,.026,C(0xe3f3fc));
    for(float d:{-1.f,1.f}){
        rod(badge,V{.051f*d,0,-.002f},V{.051f*d,0,.008f},.006,gun,1);
        for(int j=0;j<3;j++)box(m*T(.087f*d,.047f+.013f*j,.112f-.005f*j)*RY(.478f*d)*RZ(-.05f*d),V{0,0,0},V{.042,.005,.008},j==1?s.trim:al,0);
    }
    // The bridge runs under the lenses. Ribbed lower half and faceted chin.
    loft(m,{{-.174,.025,.025,0,.096},{-.149,.055,.039,0,.107},{-.113,.068,.034,0,.119},{-.082,.053,.028,0,.129},{-.057,.022,.023,0,.144},{-.036,.012,.015,0,.14}},C(0x253442),4,.61,16);
    for(float d:{-1.f,1.f}){
        M q=m*T(.066f*d,-.114f,.124f)*RY(.7f*d)*RZ(.16*d);
        tailor::shield(q,V{.034,.033,.022},rubber,4);
        for(int i=-2;i<=2;i++)
            box(q,V{0,i*.008f,.018f-.0013f*abs(i)},V{.033f-.003f*abs(i),.0028,.003},gun,1);
        cable(m,{V{.025f*d,-.154f,.141f},V{.04f*d,-.139f,.148f},V{.048f*d,-.112f,.153f},V{.032f*d,-.082f,.162f},V{.008f*d,-.057f,.164f}},.0039,web);
    }
    M lip=m*T(0,-.108f,.153f)*RX(.18f);
    for(int j=-2;j<=2;j++)box(lip,V{0,j*.009f,.002f},V{.054f-.005f*abs(j),.004,.006},rubber,4);
    cable(m,{V{.161,-.051,.012},V{.178,-.084,.082},V{.147,-.117,.148},V{.113,-.134,.169},V{.057,-.135,.176}},.0037,gun,1);
    box(m*RY(.13f),V{.019,-.135,.181},V{.046,.017,.017},rubber,4,.007);
    if(ix==0||ix==1||ix==4){
        M cam=m*T(-.133f,.028f,.071f)*RX(-.14f);
        box(cam,V{0,0,0},V{.037,.037,.084},rubber,4,.008);
        rod(cam,V{0,0,.031},V{0,0,.046},.015,gun,1);
        rod(cam,V{0,0,.046},V{0,0,.047},.010,s.lamp,3);
    }
}

void jacket(M m,Style s,int ix,float t){
    tailor::Surface surface(m);
    loft(m,{{-.115,.174,.116},{.04,.188,.136},{.17,.196,.143},{.28,.216,.156},{.38,.244,.139},{.44,.18,.113},{.483,.115,.112}},s.jacket,10,.76);
    loft(m,{{.404,.127,.123},{.456,.137,.135},{.498,.12,.108},{.537,.095,.092}},s.plate,5,.9);
    // Rucksack, harness, webbing and individually latched front pockets.
    box(m,V{0,.216,-.197},V{.428,.491,.182},web,5,.059);
    box(m,V{0,.258,-.274},V{.346,.35,.104},s.jacket,5,.036);
    box(m,V{0,.023,-.26},V{.344,.112,.101},s.plate,5,.018);
    for(float d:{-1.f,1.f}){
        box(m,V{d*.153f,.223,-.307},V{.043,.408,.026},rubber,5,.01);
        box(m,V{d*.174f,.418,-.165},V{.052,.072,.107},s.trim,5,.012);
        box(m,V{d*.208f,.298,-.192},V{.067,.175,.111},s.plate,5,.022);
        cable(m,{V{d*.124f,.194,.146},V{d*.154f,.365,.133},V{d*.168f,.441,.069},V{d*.165f,.46,-.035},V{d*.156f,.416,-.197}},.035,web,5);
        box(m*T(d*.142f,.354,.143)*RZ(-d*.16),V{0,0,0},V{.077,.143,.025},s.plate,5,.01);
        box(m*T(d*.142f,.365,.16)*RZ(-d*.16),V{0,0,0},V{.053,.037,.014},al,1,.004);
        box(m*T(d*.142f,.365,.168)*RZ(-d*.16),V{0,0,0},V{.038,.023,.004},rubber,4);
    }
    box(m,V{0,.212,.138},V{.36,.306,.066},charcoal,5,.023);
    box(m,V{0,.222,.166},V{.302,.25,.04},s.plate,0,.019);
    for(int i=0;i<4;i++){
        box(m,V{0,.117f+.041f*i,.19},V{.31,.024,.012},s.jacket*.8f,5,.004);
        for(int j=-3;j<=3;j++)box(m,V{j*.044f,.117f+.041f*i,.198},V{.003,.024,.004},rubber,4);
    }
    M label=m*T(.003,.302,.196)*RX(-.035f);
    box(label,V{0,0,0},V{.216,.074,.016},web,5,.006);
    box(label,V{0,0,.008},V{.209,.067,.003},rubber,5);
    for(float y:{-.030f,.030f})tailor::stitch(label*T(0,y,.011),.198f,.006f,al*.6f);
    {
        tailor::patch(label*T(.014,0,.011),13,.14,.034,boneWhite);
        for(float d:{-1.f,1.f})for(int j=0;j<2;j++)
            box(label*T(-.079+d*.009,.007-j*.013,.0115)*RZ(-.51f*d),V{0,0,0},V{.023,.005,.002},s.trim,5);
        tailor::patch(m*T(.043,.244,.203),15,.059,.015,al);
        tailor::patch(m*T(-.039,.244,.203),12,.055,.015,al);
    }
    for(int i=-1;i<=1;i++)pouch(m*T(i*.108f,.132,.218)*RY(i*.1f),.097,.132,.06,i==1?s.plate:s.jacket);
    // Individual seams and diagonal tension straps on the front of the vest.
    for(float d:{-1.f,1.f}){
        M strap=m*T(.116f*d,.349f,.164f)*RZ(-.27f*d);
        box(strap,V{0,0,0},V{.028,.105,.017},web,5,.006);
        for(float edge:{-1.f,1.f})
            box(strap,V{edge*.009f,0,.010f},V{.0017,.085,.001},al*.59f,5);
        for(int i=0;i<7;i++)box(strap,V{0,.014f*i-.04f,.009f},V{.019,.002,.002},web*.81f,5);
    }
    M radio=m*T(-.159f,.277f,.193f)*RZ(.09f);
    box(radio,V{0,0,0},V{.072,.131,.064},rubber,4,.009);
    for(int i=0;i<5;i++)box(radio,V{0,i*.008f-.048f,.032},V{.048,.003,.005},gun,1);
    rod(radio,V{-.021,.06,0},V{-.021,.158,0},.006,charcoal,4);
    box(radio,V{0,.032,.032},V{.043,.015,.004},s.lamp,3);
    rod(radio,V{.019,.062,.009},V{.019,.075,.009},.009,gun,1);
    cable(m,{V{-.134,.339,.199},V{-.086,.399,.184},V{.038,.419,.165},V{.142,.37,.174},V{.172,.266,.167},V{.19,.204,.142}},.006,rubber);
    M can=m*T(.179,.2,.16)*RZ(-.1f);
    rod(can,V{0,-.093,0},V{0,.077,0},.037,s.paint,0);
    for(float h:{-.09f,-.051f,.024f,.068f})rod(can,V{0,h,0},V{0,h+.019f,0},.039,charcoal,4);
    rod(can,V{0,.082,0},V{0,.103,0},.021,al,1);
    loft(m,{{-.056,.211,.158},{.023,.21,.158}},rubber,4,.7);
    box(m,V{0,-.012,.157},V{.103,.064,.023},gun,1,.009);
    box(m,V{0,-.012,.171},V{.071,.041,.008},charcoal,4);
    for(float d:{-1.f,1.f}){
        pouch(m*T(.173f*d,-.022,.102)*RY(d*.78f),.115,.105,.073,s.plate);
        box(m,V{d*.083f,-.014,.153},V{.024,.082,.023},s.plate,5,.006);
    }
}
void glove(M m,Style s,float curl){
    loft(m,{{-.113,.037,.036,0,.007},{-.088,.046,.051,0,.005},{-.032,.044,.052},{.015,.036,.043}},rubber,5,.78,12);
    for(int i=0;i<4;i++){
        float h=.041f-.006f*std::abs(i-1);
        M q=m*T(0,-.082f,.039f-i*.025f)*RZ(-.12f-.3f*curl);
        rod(q,V{0,0,0},V{0,-h,0},.0135,charcoal,4);
        rod(q,V{0,-h,0},V{-.034f*curl,-h-.021f,0},.012,rubber,4);
        box(q,V{.011,-.013,0},V{.013,.023,.019},s.plate,4,.004);
    }
    rod(m,V{-.02,-.033,.04},V{-.05,-.081,.052},.018,rubber,4);
    box(m,V{.037,-.043,0},V{.017,.054,.071},s.plate,4,.008);
}
void arm(M m,Style s,int ix,float d,float swing,float bend,float wave,float t){
    // Two fixed-length segments. The gloved fingertips arrive at the earcup.
    V shoulder={d*.225f,.35,0};
    M a=m*T(shoulder)*RX(-swing)*RZ((.117f+.043f*fabsf(swing)+wave*.36f)*d);
    M f=a*T(0,-.314,0)*RX(-bend)*RZ(-d*(.19f+wave*.44f));
    float call=(ix==1&&t<12.1f)||(ix==2&&t<13.f)?wave:0;
    if(call>0){
        V target={d*.217f,.524f,.114f};
        V preferred=simd_normalize(V{d*.126f,-.066f,.258f});
        V line=simd_normalize(target-shoulder);
        float len=simd_length(target-shoulder);
        float along=(sq(.314f)-sq(.267f)+sq(len))/(2*len);
        V normal=simd_normalize(preferred-line*simd_dot(line,preferred));
        V e=shoulder+line*along+normal*sqrtf(sq(.314f)-sq(along));
        auto orient=[](V start,V towards){
            V y=simd_normalize(start-towards);
            V z=simd_normalize(simd_cross(V{1,0,0},y));
            return frame(simd_cross(y,z),y,z,start);
        };
        V elbow=shoulder+.314f*simd_normalize(blend(N(a,V{0,-1,0}),simd_normalize(e-shoulder),call));
        a=m*orient(shoulder,elbow);
        V fore=simd_normalize(blend(N(f,V{0,-1,0}),N(m,target-e),call));
        V forward=N(simd_inverse(m),fore);
        f=m*orient(elbow,elbow+forward);
    }
    tailor::cloth(a,{{-.336,.063,.067},{-.299,.079,.076},{-.277,.078,.088},{-.263,.072,.079},{-.227,.082,.091},{-.168,.085,.096},{-.08,.101,.116},{0,.1,.108},{.05,.079,.088},{.074,.042,.047}},s.jacket,ix*.8f+d,20);
    M pad=a*T(.061f*d,-.062,.003)*RY(d*pi*.5f);
    box(pad,V{0,0,0},V{.18,.178,.085},s.plate,5,.03);
    box(pad,V{0,-.015,.042},V{.114,.085,.01},charcoal,4,.004);
    {
        tailor::patch(pad*T(0,-.003,.050),12,.076,.031,boneWhite);
        tailor::patch(pad*T(0,-.037,.050),15,.059,.014,s.trim);
    }
    loft(a,{{-.204,.089,.10},{-.186,.09,.103}},s.trim,5,.86,14);
    tailor::cloth(f,{{-.282,.046,.055},{-.219,.059,.062},{-.175,.072,.071},{-.147,.066,.07},{-.132,.073,.079},{-.078,.08,.082},{-.022,.077,.075},{.03,.057,.06}},s.jacket,d+ix*1.2f,18);
    M forePlate=f*T(.055f*d,-.112f,.005f)*RY(d*pi/2);
    box(forePlate,V{0,0,0},V{.107,.139,.046},s.plate,0,.019);
    for(int i=-2;i<=2;i++)
        box(forePlate,V{0,.018f*i,.023},V{.068f-.006f*abs(i),.008,.005},web,4);
    loft(f,{{-.079,.079,.082},{-.061,.08,.087}},web,5,.87,16);
    for(float h:{-.246f,-.203f})loft(f,{{h,.068,.073},{h+.025f,.069,.075}},rubber,4,.79,12);
    if(d<0) {
        box(f,V{-.068,-.218,.006},V{.031,.064,.068},gun,1,.009);
        box(f,V{-.084,-.218,.006},V{.006,.044,.049},s.lens,2);
    }
    M wrist=f*T(0,-.267,0)*RX(.83f*call)*RZ(-d*.211f*call)*S(d,1,1);
    glove(wrist,s,.72f-.56f*wave);
}
void leg(M root,Style s,float d,float phase,float walk,float hipY,float spread){
    // Contact points travel opposite to the torso on each planted half stride.
    float u=phase/(2*pi);u=u-floorf(u);
    float z=u<.5f?(.29f-u*1.16f):blend(-.29f,.29f,sm(.5,1,u));
    float lift=u<.5f?0:sinf((u-.5f)*2*pi);
    V hip={.098f*d,hipY,0},ankle={d*(.132f+spread),.115f+.135f*lift*walk,z*walk+.102f*d*(1-walk)};
    V mid=(hip+ankle)*.5f;
    V dir=simd_normalize(hip-ankle),right={.14f*d,0,1};
    V knee=mid+simd_normalize(right-dir*simd_dot(right,dir))*sqrtf(std::max(.0004f,sq(.43f)-simd_length_squared(hip-mid)));
    M upper=root*bone(hip,knee);
    tailor::cloth(upper,{{-.454,.07,.075},{-.413,.083,.083},{-.373,.085,.09},{-.341,.091,.09},{-.318,.084,.087},{-.256,.096,.106},{-.158,.101,.117},{-.07,.097,.12},{.032,.079,.099},{.08,.063,.066}},s.jacket,d+.37f,19);
    for(float h:{-.264f,-.126f})loft(upper,{{h,.106,.123},{h+.032f,.108,.123}},web,5,.85,14);
    pouch(upper*T(d*.091f,-.184,.028)*RY(1.2f*d),.132,.171,.053,s.plate);
    M lower=root*bone(knee,ankle);
    tailor::cloth(lower,{{-.422,.066,.071},{-.36,.065,.07},{-.29,.078,.083},{-.27,.07,.073},{-.235,.082,.089},{-.20,.077,.084},{-.147,.089,.096},{-.073,.085,.087},{0,.081,.079},{.056,.064,.064}},s.jacket,d+.16f,19);
    box(lower,V{0,-.027,.072},V{.15,.172,.07},rubber,4,.032);
    box(lower,V{0,-.02,.102},V{.123,.126,.052},s.plate,0,.022);
    for(float d:{-1.f,1.f}){
        for(float y:{-.058f,.017f})
            rod(lower,V{d*.043f,y,.126},V{d*.043f,y,.13},.0045,gun,1);
    }
    for(int j=-1;j<=1;j++)box(lower,V{0,-.016f+j*.025f,.129},V{.074,.007,.006},web,4);
    M boot=root*T(ankle)*RY(.10f*d)*RX(lift*.52f*walk);
    loft(boot,{{-.107,.079,.153,0,.067},{-.076,.08,.15,0,.067},{-.036,.076,.141,0,.061},{.036,.074,.089},{.15,.079,.082}},rubber,4,.71);
    box(boot,V{0,-.095,.064},V{.17,.04,.321},charcoal,4,.014);
    for(int j=0;j<5;j++)for(float sign:{-1.f,1.f}){
        float y=.017f+j*.024f;
        rod(boot,V{sign*.042f,y,.079f},V{-sign*.042f,y+.022f,.082f},.0037,web,5);
        rod(boot,V{sign*.045f,y,.065f},V{sign*.045f,y,.083f},.0057,gun,1);
        box(boot,V{sign*.082f,-.102f,j*.057f-.052f},V{.015,.022,.039},rubber,4,.003);
    }
    loft(boot,{{-.077,.08,.092,0,.128},{-.046,.078,.091,0,.127},{-.011,.061,.075,0,.117},{.015,.045,.049,0,.096}},charcoal,4,.74,18);
}
float travel(float t) {
    // One stride is 1.16 metres. Brake smoothly before the edge.
    float u=t-14.42f;
    return u<0?u*1.27f:1.27f*(std::min(u,.98f)-.5f*sq(std::min(u,.98f))/.98f);
}
V place(int ix,float t){
    float x[]={-1.014f,-.323f,.362f,1.035f};
    float z[]={.08f,.874f,.693f,.035f};
    float spread=sm(12.52,15.2,t);
    return {blend(ix==0||ix==1?-.537f:.537f,x[ix],spread),0,z[ix]+travel(t)+((ix==0||ix==3)?-1.05f*(1-spread):0)};
}
void person(int ix,float t,M scene=matrix_identity_float4x4){
    Style s=styles[ix];
    bool guard=ix==4;
    float f=guard?0:1-sm(14.38,15.45,t),phase=t*(2*pi*1.27f/1.16f)+ix*2.07f;
    float height=guard?.97f:(ix==0?.985f:ix==1?1.025f:ix==2?1.0f:.956f);
    V loc=guard?V{-1.22f,0,-.64f}:place(ix,t);
    float turn=guard?(-2.40f-.64f*sm(5.8,7.7,t)):(ix==1?.113f:ix==2?-.262f:ix==0?.305f:-.315f)*(1-f);
    float breathe=.0045f*sinf(t*3.4f+ix*1.7f),hip=.934f-.029f*(.5f+.5f*cosf(phase*2-.4f))*f;
    M root=scene*T(loc)*RY(turn)*S(height*.906f,height,height*.97f);
    float sidestep=(.027f*sinf(phase)*f);
    float nod=ix==1?.131f*(sm(9.7,10.27,t)-sm(10.42,10.71,t))+.168f*(sm(15.2,15.58,t)-sm(15.58,16.06,t)):ix==2?.24f*(1-sm(15,16.2,t)):0;
    float look=guard?.6f*sm(6.1,7.5,t):
        ix==0?-.47f*sm(13.7,16.85,t):ix==3?.55f*sm(14.8,16.47,t):
        ix==1?.275f*(sm(9.33,9.94,t)-sm(10.15,10.66,t))+.50f*(sm(13.2,14.54,t)-sm(14.65,15.5,t))-.145f*sm(16,17,t):-.23f*(sm(11.2,11.67,t)-sm(12.08,12.5,t))-.48f*(sm(14,15.1,t)-sm(15.2,16.26,t))+.3f*sm(16.6,17.3,t);
    float wave=guard?(sm(5.74,6.52,t)-sm(7.1,7.81,t)):ix==1?(sm(9.3,10.22,t)-sm(11.13,11.78,t)):ix==2?(sm(11.36,11.91,t)-sm(12.3,12.84,t)):0;
    M torso=root*T(sidestep,hip+.039f+breathe,0)*RY(-.105f*cosf(phase)*f)*RX(.087f*f+.02f+nod*.19f)*RZ(-.034f*sinf(phase)*f);
    jacket(torso,s,ix,t);
    M head=torso*T(0,.609f+breathe,.01f)*RY(look+.064f*sinf(t*2+ix)+.1f*cosf(phase)*f)*RX(nod+.037f*cosf(phase*2)*f+.028f*sinf(t*3+ix)+.05f)*RZ(.036f*sinf(t*2+ix));
    helmet(head,s,ix);
    for(float d:{-1.f,1.f}){
        float w=(d==(ix==2?-1.f:1.f))?wave:0;
        float hold=(!guard&&((ix==0&&d==1)||(ix==3&&d==-1)))?sm(13.53f+ix*.37f,14.77f+ix*.4f,t):0;
        if(ix==2&&d==-1)hold=(sm(14.86,15.72,t)-sm(16.14,17.2,t))*.89;
        w+=hold;
        float sw=-cosf(phase)*.337f*d*f-.16f+.046f*sinf(4.7f*t+ix)*d;
        arm(torso,s,ix,d,blend(sw,guard?.89f:.5f-.21f*hold,w),blend(.42f+.115f*d*sinf(phase)*f,guard?1.59f:1.93f+.21f*hold,w),w,t);
        leg(root,s,d,phase+(d==1?0:pi),f,hip,.063f*(1-f));
    }
}
}
