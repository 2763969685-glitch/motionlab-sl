using System;
using UnityEngine;

namespace Nocturne
{
    // Four independent optical axes. Positive Z points away from the eyes.
    // Dimensions are millimetres in a common pivot space.
    internal static class Housing
    {
        public static void Build(Action<PrimitiveType,Vector3,Quaternion,Vector3,Color> part,
            Action<PrimitiveType,Vector3,Quaternion,Vector3,Color> essential=null)
        {
            // The export adapter uses a single sink. The server streams the full
            // four-tube silhouette first, then the individual machined details.
            var core=essential??part;
            const int dark=0x08090B, rubber=0x121517, rubberLip=0x282A29, anodized=0x383C40,
                steel=0x66696A, brass=0x998E77, sand=0x8D795B, bevel=0xC0A579, ochre=0x605037,
                shadow=0x3D352B, seam=0x191917, paint=0xE3D7C0;
            Vector3 V(float x,float y,float z)=>new Vector3(x,y,z)*.001f;
            Color C(int k,float gain=1)=>new Color((k>>16&255)*gain/255f,(k>>8&255)*gain/255f,(k&255)*gain/255f,1);
            float cx=0,cy=0,cz=0,yaw=0,cos=1,sin=0;
            Vector3 P(float x,float y,float z)=>V(cx+x*cos+z*sin,cy+y,cz+z*cos-x*sin);
            void Box(float x,float y,float z,float w,float h,float d,int rgb,float roll=0,float pitch=0,float gain=1,bool first=false)=>
                (first?core:part)(PrimitiveType.Cube,P(x,y,z),Quaternion.Euler(pitch,yaw,roll),V(w,h,d),C(rgb,gain));
            void Disc(float x,float y,float z,float diameter,float d,int col,bool first=false)=>
                (first?core:part)(PrimitiveType.Cylinder,P(x,y,z),Quaternion.Euler(90,yaw,0),V(diameter,d*.5f,diameter),C(col));
            void Round(float x,float y,float z,float w,float h,float d,int col,float roll=0,float gain=1,bool first=false)=>
                (first?core:part)(PrimitiveType.Sphere,P(x,y,z),Quaternion.Euler(0,yaw,roll),V(w,h,d),C(col,gain));
            void Axle(float x,float y,float z,float diameter,float length,int col)=>
                part(PrimitiveType.Cylinder,P(x,y,z),Quaternion.Euler(0,yaw,90),V(diameter,length*.5f,diameter),C(col));

            // Sliding dovetail, handle and a sprung central cam.
            Box(0,183,64,50,222,30,seam,first:true);
            Box(0,184,46,43,221,7,anodized);
            Box(0,187,39,26,218,8,rubber);
            for(int i=0;i<2;i++)Box(0,140+i*20,34,26,5,5,anodized);
            Box(0,126,46,66,9,32,shadow);
            Box(0,125,27,66,4,9,steel);
            Box(0,104,46,62,33,30,ochre,first:true);
            Box(0,111,30,60,18,7,sand,0,-15);
            Box(0,114,25,58,1.8f,4,bevel,0,-15);
            Box(0,102,25,35,9,7,0x252D32);
            Axle(0,86,49,31,111,dark);
            Axle(0,86,49,36,48,sand);
            Box(0,63,36,100,37,46,shadow,first:true);
            Box(0,66,11,89,28,13,sand,first:true);
            Box(0,80,7,87,6,7,0xA69371,0,41,first:true);
            Box(0,62,3,48,17,6,0x4C5358);
            Box(0,62,-1,36,12,3,dark,first:true);
            Box(0,62,-4,8,2.6f,3,0xFF8327,0,0,2.15f,first:true);
            Box(0,49,13,62,9,19,ochre,0,-32);
            Box(0,42,16,36,8,13,anodized);
            for(int s=-1;s<=1;s+=2) {
                // Shoulders step down from the hinge to the two pairs of pods.
                Axle(s*40,86,49,32,27,ochre);
                Axle(s*31,86,49,34,4,steel);
                Box(s*57,63,48,44,35,60,ochre,-25*s,first:true);
                Box(s*63,73,39,50,7,48,sand,-25*s);
                Box(s*113,49,49,111,38,67,sand,first:true);
                Box(s*113,67,17,106,5,7,0xA69371,0,36);
                Box(s*110,60,11,74,13,8,0x252D32);
                Box(s*110,60,7,71,10,2,seam);
                Box(s*154,65,20,22,6,14,ochre,-24*s);
                Box(s*119,48,14,92,7,7,shadow);
                Disc(s*34,66,2,13,7,shadow);
                Disc(s*34,66,-2,9.2f,3,0x938875);
                Box(s*34,66,-4,6.6f,1.5f,1.4f,dark,s>0?23:68);
                // Clamping screw, hinge web and ridged tension knob.
                Disc(s*118,36,10,25,20,seam,first:true);
                Disc(s*118,36,0,21,6,0x4C5358);
                Disc(s*118,36,-4,15,3,brass);
                Disc(s*118,36,-6,6.8f,2,dark);
                Box(s*110,71,40,39,6,28,shadow);
                Box(s*110,75,40,36,6,26,anodized);
                for(int j=-1;j<=1;j++)Box(s*110+j*9,78,37,4,4,25,steel);
                // Narrow worn edges only at exposed shoulders.
                Box(s*59,77,13,23,1.5f,4,bevel,-25*s);
            }
            // Work in the local coordinates of each pod. A canted outer pair
            // gives real parallax and shows the side walls as the hinge rolls.
            for(int i=0;i<4;i++){
                bool outer=i==0 || i==3;
                int side=i<2?-1:1;
                cx=side*(outer?182:61); cy=outer?2:0; cz=outer?-6:0;
                yaw=side*(outer?28:4); sin=Mathf.Sin(yaw*Mathf.Deg2Rad);cos=Mathf.Cos(yaw*Mathf.Deg2Rad);
                float r=outer?.938f:1;
                // A stepped barrel below the bridge, with a compressed rubber boot.
                // Save the fine geometry for the side of the optic the wearer sees.
                Disc(0,0,107,90*r,68,shadow);
                Disc(0,0,136,94*r,14,rubber);
                Disc(0,0,71,101*r,57,sand,first:true);
                Disc(0,0,47,106*r,14,seam);
                Disc(0,0,34,111*r,21,ochre);
                Disc(0,0,24,114*r,9,sand);
                Round(0,0,12,121*r,122*r,39,rubberLip);
                Round(0,0,4,119*r,119*r,35,rubber,first:true);
                Round(0,0,-1,112*r,113*r,28,0x0D1012);
                // The narrow lands sit on different planes so the glancing edge
                // of the eyepiece catches the light during rotation.
                Disc(0,0,-9,104*r,7,0x4C5358);
                Disc(0,0,-11,101*r,5,0x252D32);
                Disc(0,0,-12,96*r,5,dark,first:true);
                Disc(0,0,-14,82*r,3,brass,first:true);
                Disc(0,0,-15,80*r,3,0x252D32);
                for(int j=-2;j<=2;j++){
                    float k=side*(19+j*8),a=k*Mathf.Deg2Rad;
                    Box(44.4f*r*Mathf.Sin(a),44.4f*Mathf.Cos(a)*r,-15.1f,j==0?2.3f:1.05f,j==0?5.2f:2.6f,1.7f,
                        j==0?0xEE9040:paint,-k);
                }
                for(int s=-1;s<=1;s+=2){
                    float k=76*s+11*side,a=k*Mathf.Deg2Rad;
                    Box(48.5f*r*Mathf.Sin(a),48.5f*r*Mathf.Cos(a),-14.7f,4,4.7f,2,dark,-k);
                }
                // The coating is seen edge-on as a pair of off-centre crescents.
                // The dark internal stop floats behind a weakly convex cover.
                Round(0,0,-16.4f,77*r,77*r,4,outer?0x505186:0x247378);
                Round(-.35f,-.8f,-17,75*r,73*r,5,outer?0x1C2448:0x0E383F);
                Round(.45f,-1.9f,-17.7f,71.8f*r,69*r,5.5f,outer?0x274778:0x145359,first:true);
                Round(.7f,1.4f,-18.25f,70*r,65.4f*r,6.4f,outer?0x0E1426:0x081921,first:true);
                Round(side*1.4f,.6f,-18.8f,60*r,60*r,6.7f,outer?0x060D19:0x050F15);
                core(PrimitiveType.Sphere,P(0,0,-18.5f),Quaternion.Euler(0,yaw,0),
                    V(75.4f*r,75.4f*r,10.3f),new Color(.038f,.096f,.132f,.24f));
                // Reflections of a rectangular overhead luminaire and its ghost.
                // Offset with the optical axis instead of mirroring left/right.
                float dx=side*(outer?6:2), gx=-12+dx, gy=outer?21:24, angle=20-dx;
                Round(gx,gy,-22.55f,23*r,5.8f,.86f,outer?0x34486F:0x23545F,angle);
                Round(gx-2,gy+.15f,-22.9f,15*r,1.95f,.82f,outer?0x94AFDC:0x91CBC9,angle,first:true);
                Round(gx+7,gy+3,-22.88f,3.8f,1.7f,.85f,0xE4F5FE,angle);
                Round(gx+2,gy-4,-22.83f,10,1.12f,.85f,outer?0x73679A:0x427B87,angle);
                Round(10-dx,-21,-22.8f,13,2.6f,.8f,outer?0x5D4D8C:0x126C74,angle);
                Round(7-dx,-17,-23,3.7f,3.5f,.9f,outer?0x36416E:0x215058,angle);
            }
        }
    }
}
