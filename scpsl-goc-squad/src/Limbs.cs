using UnityEngine;
internal sealed partial class Shell {
    void Arm(int s){
        Bone("arm"+s);
        E(weave,0,-120,0,116,292,130,lod:PartClass.Silhouette);
        E(rubber,0,-287,0,95,111,108,lod:PartClass.Armor);
        E(pearl,0,-2,-3,139,151,163,lod:PartClass.Armor);
        // Shoulder arcs down around the deltoid, with no horizontal fins.
        B(white,s*11,39,-3,102,48,120,0,0,-29*s,PartClass.Armor);
        B(white,s*20,23,50,97,48,56,33,0,-23*s);
        B(white,s*23,20,-50,88,41,53,-35,0,-22*s);
        B(white,s*46,-10,0,52,105,137,0,0,-16*s,PartClass.Armor);
        B(white,s*14,-8,65,83,71,35,22,0,-25*s);
        B(navy,s*15,1,83,43,13,9,22,0,-25*s);
        B(blue,s*14,1,89,25,6,5,22,0,-25*s);
        B(pearl,s*22,-13,-65,74,97,34,-16,0,-12*s);
        B(navy,s*50,-55,0,47,22,135,0,0,-16*s);
        B(blue,s*57,-42,0,34,9,137,0,0,-16*s);
        B(weave,s*6,-107,0,116,33,119);
        B(pearl,s*37,-164,0,51,122,107,0,0,5*s,PartClass.Armor);
        B(white,s*12,-165,47,80,111,28,0,0,5*s,PartClass.Armor);
        B(navy,s*38,-170,61,16,61,7,0,0,5*s);
        Disc(titanium,s*53,-288,0,69,17,0,90);
        Disc(rubber,s*64,-288,0,46,8,0,90);
        // Flush cobalt identification disc on a planar inset.
        Disc(navy,s*79,2,0,68,12,0,90,PartClass.Armor);
        Disc(blue,s*86,2,0,57,4,0,90,PartClass.Armor);
        for(int k=0;k<5;k++){
            float a=k*Mathf.PI*.4f;
            B(white,s*89,2-7*Mathf.Cos(a),-7*Mathf.Sin(a),3,4.4f,42,Mathf.Rad2Deg*a);
        }
        Bone("wrist"+s);
        E(weave,0,-118,0,93,271,103,lod:PartClass.Silhouette);
        E(weave,0,-38,0,113,145,127);
        B(white,s*29,-103,-3,53,171,113,0,0,5*s,PartClass.Armor);
        B(pearl,s*6,-101,41,70,163,36,-4,lod:PartClass.Armor);
        B(pearl,s*4,-116,-44,66,151,27,5);
        B(navy,s*57,-90,-5,8,117,31,0,0,5*s);
        B(blue,s*62,-72,-6,6,73,10,0,0,5*s);
        B(titanium,0,-202,0,92,28,96);
        B(weave,0,-225,0,79,33,82);
        B(white,s*37,-209,0,29,39,86,0,0,6*s);
        if(s<0){
            B(weave,s*62,-130,0,29,71,66);
            B(blue,s*78,-130,0,7,53,54);
            B(strip,s*82,-120,-4,3,11,34);
            B(white,s*82,-137,-6,3,4,29);
        }
        E(rubber,0,-286,4,85,126,104,4,lod:PartClass.Silhouette);
        B(bevel,s*31,-271,3,23,62,84,0,0,-5*s);
        for(int k=0;k<4;k++){
            B(weave,s*7,-318+Mathf.Abs(k-2)*4,36-k*22,60,47,19,5,0,-17*s);
        }
        E(weave,-s*26,-282,42,39,74,49,15,0,-24*s);
    }
    void Leg(int s){
        Bone("thigh"+s);
        E(weave,0,-179,-2,169,470,202,1,lod:PartClass.Silhouette);
        E(rubber,0,-363,-3,123,175,133);
        B(white,0,-194,79,105,213,45,6,0,3*s,PartClass.Armor);
        B(pearl,s*51,-195,60,43,229,58,5,36*s,4*s);
        B(white,s*72,-184,-3,38,188,114,6,0,4*s,PartClass.Armor);
        B(pearl,s*47,-190,-65,49,182,53,-6,-35*s,4*s);
        B(navy,s*93,-176,1,8,121,33,6,0,4*s);
        B(blue,s*96,-142,7,7,39,18,6,0,4*s);
        B(pearl,s*5,-295,71,87,43,37,-5,0,3*s);
        B(titanium,s*32,-120,111,19,34,6,6,0,3*s);
        B(navy,s*34,-130,115,19,24,5,6,0,3*s);
        B(blue,s*33,-135,119,11,6,4,6,0,3*s);
        B(bevel,s*30,-220,100,14,85,8,6,0,3*s);
        B(pearl,-s*13,-267,91,69,32,13,6,0,3*s);
        B(weave,-s*12,-278,98,50,5,6,6,0,3*s);
        B(pearl,s*15,-206,-82,69,140,24,-6);
        B(navy,s*28,-189,-97,19,69,7,-6);
        B(weave,0,-335,-1,123,29,152);
        E(rubber,0,-449,0,124,133,147,lod:PartClass.Armor);
        Disc(titanium,s*60,-444,0,81,17,0,90);
        Disc(rubber,s*70,-444,0,57,8,0,90);
        Bone("shin"+s);
        E(weave,0,-181,-14,128,396,148,lod:PartClass.Silhouette);
        E(rubber,0,-342,0,89,218,100);
        // Short floating knee cup with uncovered flexion zone.
        B(weave,0,-3,59,117,115,55,7);
        B(white,0,12,78,96,82,43,14,lod:PartClass.Armor);
        B(pearl,0,-39,77,91,47,29,-23);
        B(bevel,s*49,0,63,28,83,38,5,35*s);
        B(navy,0,20,106,48,8,6,14);
        B(white,0,-18,96,71,25,20,-17);
        B(blue,s*24,-18,108,10,16,5,-17);
        B(pearl,s*44,-212,-16,38,211,85,7,0,5*s,PartClass.Armor);
        B(white,0,-220,55,77,269,40,3,lod:PartClass.Armor);
        B(white,s*40,-213,34,31,252,46,4,26*s,4*s);
        B(pearl,-s*33,-212,34,28,253,40,2,-28*s,-4*s);
        B(navy,s*23,-139,81,14,53,5,3);
        B(blue,s*23,-146,85,7,25,5,3);
        B(pearl,0,-287,73,69,57,13,3);
        B(titanium,0,-311,81,47,8,5,3);
        B(pearl,0,-200,-74,65,169,29,3);
        B(titanium,0,-175,-91,32,66,9,3);
        B(weave,0,-365,0,99,26,104);
        B(pearl,0,-384,14,96,23,99);
        Bone("boot"+s);
        E(rubber,0,-31,34,124,163,192,9,lod:PartClass.Silhouette);
        B(weave,0,-68,43,123,67,241,lod:PartClass.Armor);
        B(seal,0,-98,50,129,26,252,lod:PartClass.Armor);
        B(titanium,0,-79,60,131,13,242);
        B(white,0,-49,128,120,45,104,14,lod:PartClass.Armor);
        B(weave,0,-57,176,97,24,17,14);
        B(white,0,-19,83,98,41,64,25);
        B(navy,0,-15,112,48,8,15,25);
        B(pearl,0,-18,-57,105,87,37,6);
        B(pearl,0,-2,53,92,48,81,40);
        B(blue,0,-43,-76,71,10,5);
        Disc(weave,s*54,-16,-6,73,17,0,90);
        Disc(bevel,s*63,-16,-6,43,8,0,90);
    }
}

