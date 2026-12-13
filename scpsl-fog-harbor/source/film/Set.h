#pragma once
namespace bay {
V shell=C(0x3d4d52),steel=C(0x7c8885),light=C(0xc9d2c8),gun=C(0x56646b),blk=C(0x171f25),pad=C(0x313d3c),red=C(0x8c3423),orange=C(0xe99534);
void deck(M m,int n,float step,float half){
    box(m,V{0,-.093f,n*step*.5f},V{half*2,.167f,n*step},blk);
    for(int i=0;i<n;i++){
        float z=(i+.5f)*step;
        for(int j=-2;j<=2;j++){
            float x=j*.62f;
            box(m,V{x,-.016f,z},V{.575,.031f,step-.018f},(i+j)%3==0?gun:shell,6,.008);
            if(j==0||abs(j)==2){
                box(m,V{x,-.002f,z},V{.211,.005,step*.57f},blk,4,.002);
                for(int k=-1;k<2;k++){
                    box(m,V{x,.001f,z+k*.15f},V{.148,.008,.096},gun,1,.003);
                    box(m,V{x,.005f,z+k*.15f},V{.114,.002,.04},pad);
                }
            } else for(float s:{-1.f,1.f}){
                rod(m,V{x,.001f,z+s*.235f},V{x,.004f,z+s*.235f},.057,blk);
                rod(m,V{x,.004f,z+s*.235f},V{x,.008f,z+s*.235f},.039,steel,1);
                box(m,V{x,.009f,z+s*.235f},V{.041,.005,.017},blk);
            }
        }
        for(float s:{-1.f,1.f}){
            for(int j=0;j<3;j++)box(m,V{(.31f+j*.62f)*s,.001f,z},V{.022,.009,step-.002f},steel,1);
            box(m,V{s*1.58f,.005f,z},V{.043,.011,step*.74f},orange);
            box(m,V{s*1.674f,-.008f,z},V{.105,.04,step*.98f},gun,1);
            if(i%2==0)box(m,V{s*1.674f,.014f,z},V{.049,.012,.246},C(0xff8a28),3);
        }
    }
}
void cabin(float t,float gate,float go){
    V signal=blend(C(0xff270c),C(0x2dffc4),go);
    deck(T(0,0,-16),20,.8f,2.04f);
    box(I,V{0,1.65,-15.5},V{4.4,3.6,.2},shell);
    box(I,V{0,1.33,-15.37},V{1.76,2.8,.12},blk);
    box(I,V{0,1.35,-15.29},V{1.53,2.64,.13},gun);
    box(I,V{0,2.77,-15.15},V{.64,.065,.05},C(0xffd090),3);
    box(I,V{0,3.31,-7.91},V{3.43,.12,16.1},blk);
    for(float s:{-1.f,1.f}){
        box(I,V{2.173f*s,1.62,-7.96},V{.1,3.36,16},shell);
        box(T(s*1.775f,2.946,-7.94)*RZ(s*.75),V{0,0,0},V{.16,1.04,16.05},shell);
        box(I,V{s*1.926f,.218,-7.94},V{.434,.403,15.8},pad,5,.085);
        for(int i=0;i<6;i++){
            rod(I,V{s*(.44f+.101f*i),3.135f+.038f*(i%2),-15.17},V{s*(.44f+.101f*i),3.135f+.038f*(i%2),.03},.041f,i==1?red:i%2?gun:blk,i==2?1:0);
        }
        for(int i=0;i<11;i++){
            float z=-1.47f*i;
            M m=T(0,0,z);
            box(m,V{2.018f*s,1.287,0},V{.187,2.524,.129},steel,1,.02);
            box(m,V{1.913f*s,1.46,0},V{.051,1.935,.04},gun,0,.013);
            box(m*T(1.706f*s,2.73,0)*RZ(.78f*s),V{0,0,0},V{.181,1.03,.137},gun,1,.028);
            box(m,V{.67f*s,3.064,0},V{1.397,.129,.145},gun,1,.018);
            box(m,V{1.358f*s,2.945,0},V{.284,.132,.208},blk,4,.017);
            box(m,V{1.358f*s,2.869,0},V{.204,.034,.165},signal,3);
            for(int j=0;j<5;j++){
                float yy=.5f+j*.311f;
                box(m,V{1.914f*s,yy,0},V{.054,.097,.156},blk,4,.011);
                rod(m,V{s*1.895f,yy,0},V{s*1.88f,yy,0},.022,steel,1);
            }
            for(int j=0;j<3;j++){
                M a=m*T(0,0,-.275f-j*.453f);
                box(a,V{s*2.044f,1.168,0},V{.163,1.293,.446},pad,5,.063);
                box(a,V{s*1.851f,.516,0},V{.37,.106,.429},red,5,.038);
                box(a*T(s*1.944f,1.043,0)*RZ(-s*.153),V{0,0,0},V{.063,.996,.401},red*.73f,5,.028);
                for(int k=0;k<4;k++)box(a*T(s*(1.884f+.033f*k),.711f+.208f*k,0)*RZ(-s*.15),V{0,0,0},V{.047,.047,.42},red,5);
                for(float d:{-1.f,1.f})box(a*T(s*1.897f,1.039,d*.125f)*RZ(-s*.154),V{0,0,0},V{.036,.975,.042},red*1.15f,5);
                box(a,V{2.012f*s,2.11,0},V{.17,.727,.431},shell,0,.028);
                box(a,V{1.918f*s,2.064,0},V{.029,.503,.322},gun,0,.013);
                for(int l=0;l<5;l++)box(a,V{1.897f*s,2.12f+l*.038f,0},V{.019,.017,.213},blk);
            }
            rod(m,V{1.965f*s,1.562,-1.45},V{1.965f*s,1.562,0},.035,steel,1);
            box(m,V{1.765f*s,2.517,-.73},V{.158,.145,1.24},blk);
            box(m*T(s*1.68f,2.457,-.73f)*RZ(s*.66),V{0,0,0},V{.022,.079,.891},i%3==2?C(0x8da8be):signal,3);
            box(m,V{1.861f*s,1.821,-.256},V{.11,.264,.221},blk,4,.011);
            box(m,V{1.794f*s,1.83,-.251},V{.044,.142,.131},signal,3,.02);
            if(s>0){
                box(m,V{0,3.13,-.731},V{.669,.16,1.251},gun,0,.029);
                box(m,V{0,3.03,-.731},V{.525,.052,.878},blk);
                for(int j=0;j<8;j++)box(m,V{0,2.993,-.359f-j*.106f},V{.398,.029,.051},shell,1);
            }
        }
        // Door tracks and articulated struts.
        box(I,V{1.839f*s,1.239,.075},V{.211,2.54,.274},blk,4,.039);
        box(I,V{1.783f*s,1.253,.128},V{.14,2.52,.144},steel,1,.022);
        box(I,V{1.694f*s,1.98,.189},V{.024,.46,.086},signal,3);
        box(T(1.593f*s,2.679,.067)*RZ(.726f*s),V{0,0,0},V{.205,.824,.227},shell,0,.016);
        box(I,V{.686f*s,2.947,.046},V{1.462,.23,.231},blk);
    }
    M ramp=RX(-1.567f*(1-gate));
    deck(ramp,5,.611f,1.76f);
    rod(I,V{-1.78,0,0},V{1.78,0,0},.034,blk);
    for(float d:{-1.f,1.f}){
        box(ramp,V{1.755f*d,-.038,1.524},V{.037,.112,3.048},blk,4,.014);
        box(ramp,V{1.717f*d,.018,1.524},V{.032,.018,3.048},steel,1);
    }
    box(ramp,V{0,-.054,3.03},V{3.54,.145,.12},gun,1,.023);
    for(int i=-11;i<=11;i++)box(ramp*T(i*.145f,.012,2.949f)*RY(.56f),V{0,0,0},V{.076,.01,.152},i%2?orange:blk);
    for(float s:{-1.f,1.f}){
        V a={s*1.799f,1.97f,-.23f},b=P(ramp,V{1.71f*s,.02f,2.23f}),c=blend(a,b,.58);
        rod(I,a,c,.049,gun,1);rod(I,c,b,.025,steel,1);
        ball(I,b,V{.084,.082,.078},gun,1);
    }
}
}
