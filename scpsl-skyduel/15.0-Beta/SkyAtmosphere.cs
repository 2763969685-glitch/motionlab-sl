using UnityEngine;

namespace SkyDuel;

internal sealed partial class Sky
{
    private void BuildDawn(Kit room)
    {
        Vector3 Far(float x,float y,float z)=>Pt(x,y,z)*Horizon;
        room.Box(Far(0,99,0),Far(202,1,202),"619FDD");
        room.Box(Far(0,-96,0),Far(202,1,202),"C1E0F1");
        // Recess each colour behind the next. Overlap at the seams keeps
        // the neighbouring seat hidden, even on the room diagonals.
        for(int i=0;i<4;i++)
        {
            var rot=Pt(0,90*i,0);
            var yaw=Quaternion.Euler(rot);
            void Band(float z,float y,float height,string tint)
                =>room.Box(yaw*Far(0,y,z),Far(200,height,1),tint,rot);
            Band(99,32,135,"80BFF3");
            Band(98,-52,108,"ACD6F0");
            Band(97,5,20,"A5D4F5");
            Band(96,-1,10,"D1E8F6");
            Band(95,-6.8f,6.4f,"FFE6CE");
            Band(94,-5.1f,.58f,"FFAD69");
        }
        // Shallow solar disc, apricot rim and one bright ribbon of cirrus.
        var sun=Pt(0,-29,0);
        var light=Quaternion.Euler(sun);
        room.Ball(light*Far(0,.8f,90),Far(14,14,1),"FFDCAB",sun);
        room.Ball(light*Far(0,.8f,88),Far(11,11,1),"FFF8DB",sun);
        room.Ball(light*Far(-6,-1.9f,86),Far(17,.62f,1),"FFE4BE",sun);

        // Tangent ellipsoids keep even wide banks behind the flight volume.
        // In unscaled units the innermost surface is beyond 73. Subtract
        // at most 9 of parallax and 1/Horizon of camera motion. The rival
        // fits within 56 + 4, including the model and its bracket.
        cloud=Add();
        void Bank(float angle,float radius,float y,float width,float height,float depth,string tint)
        {
            var rot=Pt(0,angle,0);
            cloud.Ball(Quaternion.Euler(rot)*Pt(0,y,radius),Pt(width,height,depth),tint,rot);
        }
        for(int i=0;i<10;i++)
        {
            float a=36*i-9+(i*7)%11;
            float y=-19-(i*5)%8;
            Bank(a,82,y,55+i%3*4,14+i%4,15,"DEEAF9");
            Bank(a+(i%2==0?-7:6),80,y+6,24+i%4*6,9+i%5,12,
                i==0 || i>=8?"FFF3DC":"F6FBFF");
        }
        for(int i=0;i<8;i++)
            Bank(45*i+15,72,-44-i%3*6,58+i%3*5,21,14,i%2==0?"D7EBF8":"EAF5FF");
        for(int i=0;i<4;i++)
            Bank(90*i+23,79,35+i%3*9,32+i*5,1.4f+i*.3f,9,"C3E2FB");
        cloud.Scale(Vector3.one*Horizon);
    }
}
