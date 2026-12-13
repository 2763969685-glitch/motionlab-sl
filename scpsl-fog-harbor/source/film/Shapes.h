#pragma once
#include <simd/simd.h>
#include <cmath>
#include <algorithm>
#include <vector>
#include <cstdio>
using V=simd_float3;
using F=simd_float4;
using M=simd_float4x4;
constexpr float pi=3.14159265f;
inline M operator*(M a,M b){return simd_mul(a,b);}
inline F operator*(M a,F b){return simd_mul(a,b);}
struct Packed{float x,y,z;};
M I=matrix_identity_float4x4;
float sq(float a){return a*a;}
float sat(float v){return std::clamp(v,0.f,1.f);}
float sm(float a,float b,float t){float s=sat((t-a)/(b-a));return s*s*(3-2*s);}
float blend(float a,float b,float s){return a+(b-a)*s;}
V blend(V a,V b,float s){return a+(b-a)*s;}
V C(int c){return V{float(c>>16&255),float(c>>8&255),float(c&255)}*(1/255.f);}
M T(float x,float y,float z){M m=I;m.columns[3]={x,y,z,1};return m;}
M T(V v){return T(v.x,v.y,v.z);}
M S(float x,float y,float z){M m=I;m.columns[0].x=x;m.columns[1].y=y;m.columns[2].z=z;return m;}
M RX(float a){float c=cosf(a),s=sinf(a);M m=I;m.columns[1]={0,c,s,0};m.columns[2]={0,-s,c,0};return m;}
M RY(float a){float c=cosf(a),s=sinf(a);M m=I;m.columns[0]={c,0,-s,0};m.columns[2]={s,0,c,0};return m;}
M RZ(float a){float c=cosf(a),s=sinf(a);M m=I;m.columns[0]={c,s,0,0};m.columns[1]={-s,c,0,0};return m;}
V P(M m,V p){return (m*simd_make_float4(p,1.f)).xyz;}
V N(M m,V p){return simd_normalize((m*simd_make_float4(p,0.f)).xyz);}
struct Vert {Packed pos,norm;unsigned col;Packed rest;};
std::vector<Vert> verts;
unsigned cv(V co,int mat){
    auto k=[](float x){return unsigned(sat(x)*255+0.5f);};
    return (mat<<24)|(k(co.z)<<16)|(k(co.y)<<8)|k(co.x);
}
Vert vt(V a,V n,unsigned c){return {{a.x,a.y,a.z},{n.x,n.y,n.z},c,{a.x,a.y,a.z}};}
void face(M m,V a,V b,V c,V an,V bn,V cn,V col,int mat=0){
    auto cc=cv(col,mat);verts.push_back(vt(P(m,a),N(m,an),cc));verts.push_back(vt(P(m,b),N(m,bn),cc));verts.push_back(vt(P(m,c),N(m,cn),cc));
}
void tri(M m,V a,V b,V c,V col,int mat=0){
    V n=simd_cross(b-a,c-a);if(simd_length_squared(n)<1e-18f)return;
    face(m,a,b,c,n,n,n,col,mat);
}
void quad(M m,V a,V b,V c,V d,V col,int mat=0){
    tri(m,a,b,c,col,mat);tri(m,c,d,a,col,mat);
}
void box(M m,V o,V size,V col,int mat=0,float bev=0){
    size=simd_abs(size)*.5f;bev=std::min(simd_reduce_min(size)*.96f,bev);
    for(int i=0;i<3;i++){
        int j=(i+1)%3,k=(i+2)%3;
        V a={},b={},c={};a[i]=size[i];b[j]=size[j]-bev;c[k]=size[k]-bev;
        for(float s:{-1.f,1.f}){
            V p=o+a*s;
            quad(m,p-b-c,p+b-c,p+b+c,p-b+c,col,mat);
            if(bev<=0)continue;
            V u={},v={},w={};u[i]=s*bev;v[j]=bev;w[k]=bev;
            for(float q:{-1.f,1.f}){
                V h=p+b*q;
                quad(m,h+c,h-c,h-c-u+v*q,h+c-u+v*q,col,mat);
                if(i==0)for(float l:{-1.f,1.f}){V r=h+c*l;tri(m,r,r-u+v*q,r-u+w*l,col,mat);}
            }
        }
    }
}
V circlePoint(float ang){return {cosf(ang),0,sinf(ang)};}
void rod(M m,V a,V b,float r,V col,int mat=0){
    V axis=b-a;if(simd_length_squared(axis)<1e-14f)return;
    V d=simd_normalize(axis),v=simd_normalize(simd_cross(d,fabsf(d.y)>.94f?V{1,0,0}:V{0,1,0})),w=simd_cross(d,v);
    int n=(r>.04f?14:r>.012f?9:6);
    V f=v;
    for(int i=1;i<=n;i++){
        float angle=i*2*pi/n;
        V g=v*cosf(angle)+w*sinf(angle);
        face(m,a+r*f,b+r*f,b+r*g,f,f,g,col,mat);
        face(m,b+r*g,a+r*g,a+r*f,g,g,f,col,mat);
        tri(m,a,a+r*g,a+r*f,col,mat);tri(m,b,b+r*g,b+r*f,col,mat);f=g;
    }
}
void ball(M m,V o,V r,V col,int mat=0){
    int n=simd_reduce_max(r)>.095f?16:10,h=n/2;
    V line[18],ns[18];
    for(int j=0;j<=h;j++){
        float lat=pi*(float(j)/h-.5f);
        V last={},prev={};
        for(int i=0;i<=n;i++){
            float a=i*2*pi/n;V f={cosf(a)*cosf(lat),sinf(lat),sinf(a)*cosf(lat)};
            V p=o+r*f,nn=f/r;
            if(j>0&&i>0){
                if(j<h)face(m,last,p,line[i],prev,nn,ns[i],col,mat);
                if(j>1)face(m,line[i],line[i-1],last,ns[i],ns[i-1],prev,col,mat);
            }
            if(i>0){line[i-1]=last;ns[i-1]=prev;}
            last=p;prev=nn;
        }
        line[n]=last;ns[n]=prev;
    }
}
struct Ring{float y,x,z,dx=0,dz=0;};
float spow(float x,float p){return copysignf(powf(fabsf(x),p),x);}
void loft(M m,std::initializer_list<Ring> list,V col,int mat=5,float power=.8f,int n=16){
    V a[48],b[48],na[48],nb[48];int k=0;
    for(auto &q:list){
        auto &before=(&q==list.begin()?q:*(&q-1));
        auto &after=(&q==list.end()-1?q:*(&q+1));
        for(int i=0;i<n;i++){
            float theta=i*2*pi/n,ct=cosf(theta),st=sinf(theta),x=spow(ct,power),z=spow(st,power);
            b[i]={q.dx+q.x*x,q.y,q.dz+q.z*z};
            V deriv={(after.x-before.x)*x+after.dx-before.dx,after.y-before.y,(after.z-before.z)*z+after.dz-before.dz};
            V nr={spow(ct,2-power)/q.x,0,spow(st,2-power)/q.z};
            nr.y=-simd_dot(deriv,nr)/std::max(.00001f,deriv.y);
            nb[i]=simd_normalize(nr);
        }
        for(int i=0;i<n;i++){
            int j=(i+1)%n;
            if(k>0){face(m,a[i],a[j],b[j],na[i],na[j],nb[j],col,mat);face(m,b[i],a[i],b[j],nb[i],na[i],nb[j],col,mat);}
            if(!k||&q==list.end()-1)tri(m,b[i],b[j],V{q.dx,q.y,q.dz},col,mat);
             
        }for(int i=0;i<n;i++){a[i]=b[i];na[i]=nb[i];}k++;
    }
}
void cable(M m,std::initializer_list<V> path,float r,V col,int mat=4){
    V old=*path.begin();for(auto p:path){if(simd_length_squared(p-old)>0)rod(m,old,p,r,col,mat);old=p;}
}
float randf(unsigned n){n^=n>>16;n*=0x7feb352du;n^=n>>15;n*=0x846ca68bu;n^=n>>16;return (n&0xffffff)/16777216.f;}
M frame(V x,V y,V z,V p){return M{{simd_make_float4(x,0),simd_make_float4(y,0),simd_make_float4(z,0),simd_make_float4(p,1)}};}
M bone(V p,V q){
    V y=simd_normalize(p-q),x=simd_normalize(simd_cross(y,V{0,0,1}));return frame(x,y,simd_cross(x,y),p);
}
void belt(M m,V a,V b,float w,float thickness,V col,int mat=5){
    box(m*bone(a,b),V{0,-simd_length(a-b)*.5f,0},V{w,simd_length(a-b),thickness},col,mat);
}

