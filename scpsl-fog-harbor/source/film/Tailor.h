#pragma once
// Garment panels keep local coordinates as their owners move. The weave must
// follow the limb through a stride, even when the camera is inches away.
namespace tailor {
struct Surface {
    size_t start; M inverseBody;
    Surface(M body):start(verts.size()),inverseBody(simd_inverse(body)){}
    ~Surface(){
        for(size_t i=start;i<verts.size();i++){
            auto &a=verts[i]; if(a.col>>24>=16)continue;
            V p=P(inverseBody,V{a.pos.x,a.pos.y,a.pos.z});
            a.rest={p.x,p.y,p.z};
        }
    }
};
// Local UVs, with only the ink area printed onto a woven label.
void patch(M m,int slot,float width,float height,V dye){
    size_t j=verts.size();
    float w=.5f*width,h=.5f*height;
    quad(m,V{-w,-h,0},V{w,-h,0},V{w,h,0},V{-w,h,0},dye,16+slot);
    static const int uv[]={0,1,2,2,3,0};
    for(int i=0;i<6;i++){int k=uv[i];verts[j+i].rest={k==1||k==2?1.f:0.f,k<2?1.f:0.f,0.f};}
}
void stitch(M m,float width,float gap,V color){
    int n=std::max(1,int(width/gap));
    for(int k=0;k<n;k++)box(m,V{(k+.5f)*gap-.5f*width,0,0},V{gap*.61f,.0012,.00075},color,5);
}
// A few low-amplitude helical compression folds, with a change in bias across the inner seam.
void cloth(M m,std::initializer_list<Ring> rings,V col,float phase,int resolution=18){
    Surface surface(m);
    const int n=resolution,rows=28;
    V v[31][32],norm[31][32];
    float y0=rings.begin()->y,y1=(rings.end()-1)->y;
    for(int j=0;j<=rows;j++){
        float h=float(j)/rows,y=blend(y0,y1,h);
        auto b=rings.begin()+1;while(b+1!=rings.end()&&b->y<y)b++;
        auto a=b-1;
        float f=(y-a->y)/(b->y-a->y),rx=blend(a->x,b->x,f),rz=blend(a->z,b->z,f);
        for(int i=0;i<n;i++){
            float angle=2*pi*i/n,c=cosf(angle),s=sinf(angle);
            float inner=.5f+.5f*cosf(angle+phase+.46f);
            float k=sin(phase+angle*3.+2.5*h)*1.26f;
            float u=h*41.f+phase+1.21f*sinf(angle*2.1f+phase+h*4.f)+k*.56f;
            float crease=(sinf(u)+.45f*sinf(u*1.94f+.37f)+.52f*cosf(4*angle+h*13+phase));
            float amp=(.003f+.006f*inner)*(.38f+.62f*sq(cosf(3.7f*h-.9f)))*sm(0,.13,h)*sm(1,.87,h);
            float r=crease*amp+.002f*sinf(angle*7+phase+3*h);
            v[j][i]={(rx+r)*spow(c,.89f),y,(rz+r)*spow(s,.89f)};
        }
    }
    for(int j=0;j<=rows;j++)for(int i=0;i<n;i++){
        auto up=v[std::min(rows,j+1)][i]-v[std::max(j-1,0)][i],tangent=v[j][(i+1)%n]-v[j][(i+n-1)%n];
        norm[j][i]=simd_normalize(simd_cross(up,tangent));
    }
    for(int j=0;j<rows;j++)for(int i=0;i<n;i++){
        int k=(i+1)%n;
        V dye=col*(i==0||i==n/2?.942f:1.f);
        face(m,v[j][i],v[j][k],v[j+1][k],norm[j][i],norm[j][k],norm[j+1][k],dye,10);
        face(m,v[j][i],v[j+1][k],v[j+1][i],norm[j][i],norm[j+1][k],norm[j+1][i],dye,10);
        if(j==0||j==rows-1){
            int l=j?rows:0;
            tri(m,v[l][k],v[l][i],V{0,v[l][i].y,0},dye,10);
        }
        if((i==0||i==n/2)&&j%2==0){
            V off=V{i==0?.0011f:-.0011f,0,0};
            rod(m,v[j][i]+off,v[j+1][i]+off,.00088f,col*1.23f,5);
        }
    }
}
// Soft-corner molded front plate, with bevel & sealed lip.
void shield(M m,V rad,V tint,int mat,float skew=0.f){
    const int n=32;
    V p[n],q[n],pn[n],qn[n];
    for(int j=0;j<5;j++){
        float f=float(j)/4,scale=1-.16f*(f*f);
        for(int i=0;i<n;i++){
            float a=float(i)/n*pi*2;
            float x=spow(cosf(a),.55f),y=spow(sinf(a),.55f);
            p[i]={rad.x*x*scale,rad.y*(y*scale+x*skew),rad.z*(-.55f+1.22f*sinf(f*pi*.5f)-.21f*x*x)};
            pn[i]=simd_normalize(V{spow(cosf(a),1.45f)*(.8f-f*.52f),spow(sinf(a),1.45f)*(1.f-f*.66f),.03f+f*f});
        }
        for(int i=0;i<n;i++){
            int k=(i+1)%n;
            if(j){
                face(m,p[i],p[k],q[k],pn[i],pn[k],qn[k],tint,mat);face(m,p[i],q[k],q[i],pn[i],qn[k],qn[i],tint,mat);
            }
            if(j==4)face(m,p[i],p[k],V{0,0,rad.z*.88f},pn[i],pn[k],V{0,0,1},tint,mat);
        }
        for(int i=0;i<n;i++){q[i]=p[i];qn[i]=pn[i];}
    }
}
}
