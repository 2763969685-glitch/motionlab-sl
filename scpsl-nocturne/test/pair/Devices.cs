using System;
using LabApi.Features.Wrappers;
namespace Nocturne {
    internal sealed class Boost {
        Player owner;
        public bool Valid=>owner.Lit==Variant.Name;
        public bool Begin(Player p,byte strength){
            if(p.Lit!="")throw new Exception("Two effects on one player");
            owner=p;p.Lit=Variant.Name;
            return true;
        }
        public void Release(){
            if(!Valid)throw new Exception("Effect owner changed");
            owner.Lit="";
        }
    }
    internal sealed class Sound {
        public void Stop(){}
        public void Pump(Player p,bool down,float volume,double seconds,ref int index){}
    }
    internal sealed class OpticalRig {
        readonly Player p;
        public OpticalRig(Player p){this.p=p;p.Nodes[Variant.Name]=0;}
        public bool Reusable=>Parked;
        public bool NeedsCore=>p.Nodes[Variant.Name]<48;
        public bool Parked=>p.Visible!=Variant.Name;
        public bool Pending=>p.Nodes[Variant.Name]<204;
        public bool SendBatch(int n){p.Nodes[Variant.Name]+=n;return true;}
        public bool Animate(Phase phase,double t){
            if(phase!=Phase.Lowering && phase!=Phase.Raising || NeedsCore)Park();
            else {
                if(p.Visible!="" && Parked)throw new Exception("Two rigs on one player");
                p.Visible=Variant.Name;
            }
            return true;
        }
        public void Park(){if(!Parked)p.Visible="";}
        public void Close()=>Park();
        public static void Reset(){}
    }
}
