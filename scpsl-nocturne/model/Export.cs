// Tiny data-only adapter for running Housing.Build away from Unity.
using System;
using System.Globalization;
namespace UnityEngine {
    public enum PrimitiveType {Cube,Cylinder,Sphere}
    public struct Vector3 {
        float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 operator *(Vector3 v,float s)=>new Vector3(v.x*s,v.y*s,v.z*s);
        public override string ToString()=>string.Join(",",x,y,z);
    }
    public struct Quaternion {
        Vector3 angles;
        public static Quaternion Euler(float x,float y,float z)=>new Quaternion{angles=new Vector3(x,y,z)};
        public override string ToString()=>angles.ToString();
    }
    public struct Color {
        Vector3 rgb;
        float alpha;
        public Color(float r,float g,float b,float a){rgb=new Vector3(r,g,b);alpha=a;}
        public override string ToString()=>rgb.ToString()+","+alpha;
    }
    public static class Mathf {
        public const float Deg2Rad=(float)(Math.PI/180);
        public static float Sin(float a)=>(float)Math.Sin(a);
        public static float Cos(float a)=>(float)Math.Cos(a);
    }
}
static class Export {
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Nocturne.Housing.Build((t,p,r,s,c)=>Console.WriteLine(string.Join(",",t,p,r,s,c)));
    }
}
