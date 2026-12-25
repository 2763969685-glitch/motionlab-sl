using UnityEngine;

public sealed partial class GocLive {
    // Top elevations are relative to the map so a marking can sit just above its road.
    void Plot(Vector3 origin,float x,float z,float top,float w,float d,float h,int ink,float yaw=0){
        if(stage==4 && mapCount==0 && !planning){
            Make(P(x,top-h*.5f,z),P(w,h,d),ink,Quaternion.Euler(0,yaw,0),parent:chartRoot.Transform);
            return;
        }
        Scenery(origin+P(x,top-h*.5f,z),P(w,h,d),ink,Quaternion.Euler(0,yaw,0));
    }

    void TacticalBridge(Vector3 o,bool close){
        float edge=close?3.4f:4f, span=close?12.5f:16.5f;
        float road=close?.58f:.515f, lockTop=close?.69f:.575f;
        float rail=close?1.08f:1.03f;
        // A sunken watercourse with two concrete embankments.
        Plot(o,0,0,.102f,span*2,edge*1.12f,.14f,0x09223c);
        Plot(o,0,0,road,1.46f,edge*1.89f,.105f,0x20516e);
        for(int s=-1;s<=1;s+=2){
            Plot(o,0,s*edge*.55f,.154f,span*2+.6f,.38f,.17f,0x325877);
            Plot(o,0,s*edge*.51f,.193f,span*2+.42f,.073f,.057f,0x629baf);
            for(int k=0;k<3;k++)
                Plot(o,s*(5.1f+k*2.48f),s*(.4f-k*.66f),.137f,1.7f-.37f*k,.077f,.05f,0x316486);

            Plot(o,s*rail,0,.395f,.37f,edge*1.64f,.37f,0x16364e);
            Plot(o,s*rail,0,road+.07f,.105f,edge*1.6f,.34f,0x9ddfe8);
            Plot(o,s*.54f,0,road+.034f,.064f,edge*1.8f,.05f,0x78bfd4);
            // Two pairs of inward-pointing brackets leave the animated track clear.
            for(int r=-1;r<=1;r+=2){
                float x=s*rail,z=r*edge*.55f;
                Plot(o,x,z,.55f,.56f,.69f,.57f,0x264e66);
                Plot(o,x,z,close?1.14f:.8f,.36f,.42f,close?.65f:.31f,0x70aabe);
                Plot(o,x,z,close?1.21f:.855f,.38f,.45f,.08f,ice);
                Plot(o,s*(edge-.39f),r*edge,lockTop,1.06f,.24f,.1f,amber);
                Plot(o,s*edge,r*(edge-.55f),lockTop,.24f,.83f,.1f,amber);
                Plot(o,s*edge*.73f,r*.35f,lockTop,.18f,.75f,.125f,amber,s*r*42);
                Plot(o,s*.34f,r*edge*.79f,road+.04f,.33f,.12f,.05f,0xb9e4ed);
            }
        }
    }

    // A pale coping encloses a recessed equipment roof. Only the oblique shot
    // needs the window ribbons. The vertical shot starts from flat footprints.
    void Facility(Vector3 o,float x,float z,float w,float d,float top,int style,bool close){
        int wall=style==0?0x315778:style==1?0x407993:0x366982;
        if(close){
            Plot(o,x,z-d*.5f,top*.82f,w-.28f,.07f,top*.19f,0x113349);
            Plot(o,x-w*.5f,z,top*.82f,.07f,d-.26f,top*.19f,0x14374e);
            Plot(o,x-w*.23f,z-d*.5f-.052f,top*.79f,w*.31f,.05f,top*.074f,0x84cad9);
        }else{
            Plot(o,x,z,top,w-.29f,d-.29f,top-.15f,wall);
            Plot(o,x+w*.31f,z+d*.49f,.96f,w*.33f,d*.32f,.91f,0x356681);
            Plot(o,x+w*.31f,z+d*.49f,1.06f,w*.27f,d*.25f,.14f,0x5795a5);
        }
        Plot(o,x,z,top+.09f,w+.1f,d+.1f,.12f,0x79b5c9);
        Plot(o,x,z,top+.164f,w-.32f,d-.32f,.096f,0x224565);
        if(style==0){
            Plot(o,x-w*.22f,z,top+.47f,w*.33f,d*.72f,.34f,wall);
            Plot(o,x-w*.22f,z,top+.54f,w*.26f,d*.65f,.08f,0x648ea9);
            for(int n=-1;n<=1;n++)
                Plot(o,x+w*.19f,z+d*.21f*n,top+.32f,w*.32f,d*.116f,.2f,0x447a91);
        }else if(style==1){
            for(int s=-1;s<=1;s+=2){
                Plot(o,x+s*w*.2f,z+d*.1f,top+.43f,w*.29f,d*.46f,.31f,wall);
                Plot(o,x+s*w*.2f,z+d*.1f,top+.5f,w*.21f,d*.32f,.1f,0x172f47);
            }
            Plot(o,x,z-d*.29f,top+.285f,w*.64f,.17f,.14f,0x6babc0);
        }else{
            Plot(o,x,z+d*.16f,top+.48f,w*.76f,d*.38f,.36f,wall);
            Plot(o,x,z+d*.16f,top+.55f,w*.68f,d*.28f,.1f,0x4f829d);
            Plot(o,x-w*.24f,z-d*.22f,top+.36f,w*.23f,d*.19f,.23f,0x41748c);
            Plot(o,x+w*.31f,z-d*.24f,top+1.31f,.106f,.106f,1.2f,0x5f98b1);
            Plot(o,x+w*.31f,z-d*.24f,top+1.42f,.19f,.19f,.16f,0xaff4ff);
        }
    }

    void Lane(Vector3 o,float x,float z,float stepX,float stepZ,int count,float top){
        // At altitude a pair of short separated strokes resolves to one dash.
        // Keep both end positions and leave the extra budget for the flight ring.
        int spaced=(count+1)/2;
        float pitch=(float)(count-1)/(spaced-1);
        stepX*=pitch;stepZ*=pitch;count=spaced;
        for(int i=0;i<count;i++)
            Plot(o,x+i*stepX,z+i*stepZ,top,stepX==0?.1f:stepX*.48f,
                 stepZ==0?.1f:stepZ*.48f,.06f,0x99cede);
    }

    void Ridge(Vector3 o,float x,float z,float w,float d,float h,float angle){
        Plot(o,x,z,h*.28f,w,d,h*.28f+.15f,0x193958,angle);
        Plot(o,x,z,h*.55f,w*.91f,d*.8f,h*.3f,0x2a5070,angle);
        Plot(o,x,z,h*.83f,w*.79f,d*.63f,h*.32f,0x214663,angle);
        Plot(o,x,z,h,w*.62f,d*.4f,h*.2f,0x31597a,angle);
    }

    void ServiceYard(Vector3 o,float x,float z,float scale){
        Plot(o,x,z,.147f,6*scale,3.73f*scale,.18f,0x213e59);
        Plot(o,x-1.45f*scale,z,.82f,2.45f*scale,3.12f*scale,.72f,0x37617e);
        Plot(o,x-1.45f*scale,z,.915f,2.16f*scale,2.86f*scale,.11f,0x51849c);
        for(int i=-1;i<=1;i++){
            Plot(o,x+1.32f*scale,z+i*scale,.45f,2.38f*scale,.68f*scale,.36f,0x406e84);
            Plot(o,x+1.32f*scale,z+i*scale,.51f,2.19f*scale,.4f*scale,.07f,0x659cb0);
        }
    }

    void BriefDetails(){
        TacticalBridge(table,true);
        Facility(table,-3,9,10,4,2.7f,2,true);
        Facility(table,11,7,5,5,1.8f,1,true);
        Facility(table,-11,5,5,7,1.25f,0,true);
        Facility(table,-15,-8,5,6,2.1f,1,true);
        Facility(table,12,-11,9,5,1.7f,2,true);
        Facility(table,4,-9,4,5,2.9f,0,true);
        Facility(table,21,3,5,8,1.6f,0,true);
        // The blackout precedes this contiguous parent and its children.
        mapCount=items.Count-1;
        Plot(table,0,-18,.233f,1.96f,7.1f,.22f,0x396887);
        for(int s=-1;s<=1;s+=2){
            Plot(table,s*.885f,-12.63f,.304f,.074f,17.55f,.09f,0x68a5b8);
            Lane(table,s*.42f,-18.8f,0,1.53f,10,.32f);
        }
        Lane(table,-10.45f,-9,1.35f,0,7,.277f);
        Lane(table,1.85f,6,1.32f,0,5,.289f);
        Lane(table,16,-7.05f,0,1.61f,10,.294f);
        Lane(table,-14,-4.21f,0,1.48f,7,.294f);
        ServiceYard(table,-6.73f,-5.72f,1);
        ServiceYard(table,10.4f,-5.2f,1.05f);
        ServiceYard(table,-8.4f,-13,1.26f);
        Ridge(table,-21,6,17,7,1.5f,78);
        Ridge(table,-11,18,18,7,1.8f,-14);
        Ridge(table,11,20,24,10,2.7f,16);
        Ridge(table,27,-10,18,8,2.1f,55);
        Ridge(table,11,-20,15,6,1.5f,-12);
        Ridge(table,-19,-18,18,9,1.4f,-33);
    }

    // Keep the table's geography on approach, matching the animated 4 m reticle.
    const float AtlasScale=4f/3.4f;
    void SurveyDetails(){
        // Place additions in table coordinates, then rescale onto the same chart.
        void Line(float x,float z,float width,float depth,float y,int c)=>
            Plot(map,x*AtlasScale,z*AtlasScale,y,width*AtlasScale,depth*AtlasScale,.08f,c);
        Line(0,-18,1.96f,13.1f,.236f,0x396887);
        for(int s=-1;s<=1;s+=2){
            Line(s*.885f,-13.5f,.074f,21.5f,.304f,0x68a5b8);
            Line(s*8,-3.7f,1.2f,.075f,.245f,0x4c89a2);
            Line(s*11,2.5f,.96f,.09f,.22f,0x4c89a2);
        }
        Lane(map,0,-26,0,1.62f,12,.33f);
        Lane(map,0,-8,0,1.44f,4,.334f);
        Lane(map,-12,-9*AtlasScale,1.52f,0,8,.31f);
        Lane(map,1.9f,6*AtlasScale,1.64f,0,6,.312f);
        Lane(map,16*AtlasScale,-8,0,1.62f,10,.32f);
        Lane(map,-14*AtlasScale,-5,0,1.45f,8,.32f);
        ServiceYard(map,-7.92f,-6.72f,1.17f);
        ServiceYard(map,12.24f,-6.12f,1.23f);
        ServiceYard(map,-9.88f,-15.29f,1.48f);
        ServiceYard(map,-22.58f,6.55f,1.30f);
        Ridge(map,-29,-2,21,9,1.6f,73);
        Ridge(map,-17,20,24,10,2.7f,-23);
        Ridge(map,12,25,27,9,3.2f,7);
        Ridge(map,35,9,24,11,2.1f,59);
        Ridge(map,31,-15,21,10,2.6f,-53);
        Ridge(map,14,-30,25,11,1.8f,-12);
        Ridge(map,-19,-28,26,11,2.6f,27);
    }
}
