using UnityEngine;
public sealed partial class GocLive {
    // All markings are non-colliding. The original Gate A mesh remains the landing surface.
    void LandingMarks(){
        void Stripe(float x,float z,float w,float d,int col,float y=.022f,float a=0) =>
            Make(deck+P(x,y,z),P(w,.016f,d),col,Quaternion.Euler(0,a,0));
        const int edge=0x163444, paint=0xe8f9fc;
        for(int s=-1;s<=1;s+=2){
            Stripe(s*2.13f,0,.24f,9.20f,edge);
            Stripe(s*1.98f,0,.055f,9.2f,paint);
            for(int n=-3;n<=3;n++){
                float z=n*1.37f;
                Stripe(s*2.13f,z,.095f,.68f,ice,.039f);
                Stripe(s*1.81f,z,.145f,.053f,edge);
            }
            for(int n=-1;n<=1;n+=2){
                Stripe(s*1.49f,n*1.8f,.126f,.89f,amber);
                Stripe(s*1.085f,n*2.19f,.82f,.12f,amber);
                Stripe(s*1.2f,n*2.49f,.59f,.048f,edge);
                for(int j=0;j<4;j++)Stripe(s*(1.6f-j*.189f),n*4.41f,.087f,.38f,edge,.021f,28*s*n);
            }
            for(int j=0;j<2;j++)Stripe(s*.284f,2.96f+j*.58f,.126f,.82f,paint,.028f,-s*44f);
            Stripe(s*.325f,-.05f,.18f,1.74f,paint,.027f,-21*s);
            Stripe(s*.325f,-.05f,.30f,1.79f,edge,.01f,-21*s);
        }
        Stripe(0,-.234f,.86f,.158f,paint,.045f);
        Stripe(0,-.234f,.86f,.286f,edge,.015f);
    }
}