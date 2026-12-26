using System;
using UnityEngine;

namespace Nocturne
{
    // VX-04. The local optical axes point along +Z. Distances below are mm.
    // The bridge is horizontal, but the four square prism stacks rotate 45°
    // about their own axes. All parts move together on the helmet hinge.
    internal static class Housing
    {
        public static void Build(Action<PrimitiveType,Vector3,Quaternion,Vector3,Color> part,
            Action<PrimitiveType,Vector3,Quaternion,Vector3,Color> essential=null)
        {
            var core=essential??part;
            const int rubber=0x10121A, boot=0x191B24, gun=0x282C36, alloy=0x444653,
                edge=0x818494, plate=0x181B22, cold=0x77FFDF, brass=0xAD9270;
            float cx=0, cy=0, cz=0, yaw=0, ca=1, sa=0;
            Vector3 V(float x,float y,float z)=>new Vector3(x,y,z)*.001f;
            Vector3 At(float x,float y,float z)=>V(cx+x*ca+z*sa,cy+y,cz+z*ca-x*sa);
            Color C(int rgb,float alpha=1)=>new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,alpha);
            void B(float x,float y,float z,float w,float h,float d,int rgb,float roll=0,bool main=false,float alpha=1)=>
                (main?core:part)(PrimitiveType.Cube,At(x,y,z),Quaternion.Euler(0,yaw,roll),V(w,h,d),C(rgb,alpha));
            void Axle(float x,float y,float z,float diam,float length,int rgb,bool cross=false)=>
                part(PrimitiveType.Cylinder,At(x,y,z),Quaternion.Euler(cross?0:90,yaw,cross?90:0),V(diam,length*.5f,diam),C(rgb));

            // Double rail, cam lock and recessed ready light in a milled socket.
            B(0,183,58,48,217,33,boot,main:true);
            B(0,178,38,29,202,9,gun);
            B(0,122,42,65,11,40,alloy);
            B(0,104,43,68,32,37,gun,main:true);
            B(0,106,21,52,20,10,boot);
            for(int i=-1;i<=1;i++) B(0,106+i*5,15,37,2,4,alloy);
            Axle(0,87,49,28,116,rubber,true);
            Axle(0,87,49,32,52,alloy,true);
            B(0,65,41,103,40,57,alloy,main:true);
            B(0,65,10,82,27,13,gun);
            B(0,66,2,46,18,5,boot);
            B(0,66,-1,30,10,2,0x23414A);
            B(0,66,-3,18,4,3,cold,main:true);
            B(0,66,-4.7f,10,1.7f,1,0xE2FFFC);
            B(0,47,25,65,14,31,boot);
            B(0,40,23,25,8,15,alloy);
            for(int s=-1;s<=1;s+=2) {
                B(s*20,184,38,5,200,12,alloy);
                Axle(s*31,87,49,33,5,edge,true);
                Axle(s*43,87,49,33,14,gun,true);
                B(s*55,65,43,46,34,55,gun,-s*22,true);
                B(s*55,81,32,43,4,36,edge,-s*22);
                B(s*110,52,47,119,38,62,alloy,main:true);
                B(s*110,70,16,99,3,5,edge);
                B(s*109,60,12,79,15,9,plate);
                B(s*150,60,10,3,11,4,brass);
                B(s*162,49,42,33,28,58,gun,-s*28);
                B(s*113,40,13,105,8,8,gun);
                B(s*124,76,44,39,10,32,rubber);
                for(int i=-1;i<=1;i++) B(s*124+9*i,81,42,5,5,28,alloy);
                Axle(s*32,65,3,12,8,rubber);
                Axle(s*32,65,-1,8.7f,4,edge);
                B(s*32,65,-3.5f,6,1.5f,1.5f,boot,s*34);
                Axle(s*121,32,14,20,16,rubber);
                Axle(s*121,32,5,14,6,alloy);
                Axle(s*121,32,1,7,3,brass);
                B(s*121,32,-1,5,1.4f,1.6f,rubber,s*55);
            }
            for(int i=0;i<4;i++){
                int side=i<2?-1:1;
                bool outer=i==0 || i==3;
                cx=side*(outer?183:61);cy=outer?2:0;cz=outer?-4:0;
                yaw=side*(outer?17:3);
                ca=Mathf.Cos(yaw*Mathf.Deg2Rad);sa=Mathf.Sin(yaw*Mathf.Deg2Rad);
                float r=outer?.94f:1;
                // Opposite bevels, focusing collar and serrations on the long
                // walls are visible in silhouette when the visor pivots up.
                void D(float z,float width,float depth,int color,bool main=false,float alpha=1)=>
                    B(0,0,z,width*r,width*r,depth,color,45,main,alpha);
                D(110,68,54,gun);
                D(133,72,12,boot);
                D(140,60,3,outer?0x716B98:0x978EBE);
                D(70,76,67,gun,true);
                D(80,78,9,boot);
                D(57,80,13,alloy);
                D(43,81,13,rubber);
                D(30,82,18,alloy,true);
                D(26,84,4,edge);
                D(16,85,14,boot);
                D(7,88,9,gun);
                D(0,87,10,rubber,true);
                D(-5,84,5,alloy);
                D(-8,80,4,edge,true);
                D(-11,77,5,boot,true);
                D(-13,72,3,outer?0x635B8A:0x79779B);
                D(-15,69,3,outer?0x8F8BC1:0xADA7E1,true);
                D(-16.8f,65,1.8f,outer?0xA69FDC:0xC8C6EF,true);
                // u,v are local coordinates on a square lens. Edge reflections
                // are clipped to its four faces and sit under a protective pane.
                void Face(float u,float v,float z,float w,float h,int color,bool main=false,float alpha=1)=>
                    B((u-v)*.70710678f*r,(u+v)*.70710678f*r,z,w*r,h*r,.72f,color,45,main,alpha);
                Face(-26,0,-18.25f,10,63,outer?0x827BB9:0xA5A1D7);
                Face(0,-29,-18.68f,62,4,outer?0x6A659E:0x908FC7);
                Face(22,0,-18.3f,15,62,0xE3E5FF,alpha:.38f);
                Face(5,24,-18.96f,50,10,0xEEEFFF,alpha:.28f);
                Face(10,28,-19.42f,39,1.7f,0xEDF9FF,true);
                Face(27.5f,16,-19.53f,1.6f,23,0xF1FEFF);
                Face(-17,25,-19.33f,5,1.6f,0xF3EAFF);
                D(-20.5f,67,1.1f,outer?0x606DAD:0xA6C6F2,true,.19f);
                Face(-6,-37,-15.1f,14,1.6f,brass);
                for(int j=-1;j<=1;j++)Face(9+j*4,-37,-15.1f,1.3f,2,edge);
                for(int s=-1;s<=1;s+=2) {
                    Axle(44*s*r,0,-8.8f,4.6f,7,rubber);
                    B(44*s*r,0,-12.6f,3,1,1,edge,side*35);
                }
            }
        }
    }
}
