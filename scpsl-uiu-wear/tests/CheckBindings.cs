// Exercise pure paths in the actual plugin against a server Managed directory.
// Do not start Unity or attempt to instantiate networked objects here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Globalization;

static class CheckBindings {
    const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    static void Check(bool condition, string reason) {
        if(!condition)throw new InvalidDataException(reason);
    }
    static void CheckGame(Assembly plugin, Assembly api) {
        var wearer=plugin.GetType("UiuWear",true);
        Check(!plugin.GetReferencedAssemblies().Any(a=>a.Name.StartsWith("Goc",StringComparison.OrdinalIgnoreCase)||a.Name=="NtfDropIntro"),"Unexpected runtime dependency");
        Check(plugin.GetManifestResourceNames().Length==0,"Unexpected stage or audio");
        var p=api.GetType("LabApi.Features.Wrappers.Player",true);
        Check(wearer.GetMethod("EquipKit",new[]{p,typeof(int)})?.ReturnType==typeof(bool),"EquipKit");
        Check(wearer.GetMethod("GetKitNumber",new[]{p})?.ReturnType==typeof(int),"GetKitNumber");
        Check(wearer.GetMethod("IsBound",new[]{p})?.ReturnType==typeof(bool),"IsBound");
        var shell=plugin.GetType("Shell",true);
        Check((bool)shell.GetProperty("CanCullObservers",Flags).GetValue(null),"Mirror observer link");
        var hand=plugin.GetType("UiuMotion.HeldPropRig",true);
        foreach(var name in new[]{"Order","PhysicsTick","Frozen","ServerWriteDelegateField","ServerSetSyncDataMethod","ServerSendRpcMethod","BarrelLocalDirField"})
            Check(hand.GetField(name,Flags).GetValue(null)!=null,name);
        foreach(var pair in new Dictionary<string,int>{{"JointCount",13},{"FirstCount",32},{"CoreCount",85},{"Budget",233}}){
            Check((int)shell.GetField(pair.Key,Flags).GetRawConstantValue()==pair.Value,pair.Key);
        }
        Console.WriteLine("PASS assembly, player API, visibility, hand sockets, model budgets");
    }
    static void CheckDistance(Assembly plugin){
        var visibility=plugin.GetType("FacilityVisibility",true);
        var cfg=Activator.CreateInstance(plugin.GetType("ArmorStreamSettings",true));
        var method=visibility.GetMethod("EvaluateTier",Flags);
        var pars=method.GetParameters();
        var tier=pars[12].ParameterType;
        var vec=pars[1].ParameterType;
        var z=Enum.Parse(pars[2].ParameterType,"HeavyContainment");
        var zero=Activator.CreateInstance(vec);
        var detail=new List<string>{"from,metres,hidden,expected,actual"};
        var counts=new Dictionary<string,int>{{"Hidden",0},{"Full",0},{"Core",0}};
        var goal=plugin.GetType("Shell",true).GetMethod("GoalCount",Flags);
        foreach(string current in new[]{"Hidden","Core","Full"}){
            object state=Enum.Parse(tier,current);
            for(int part=0;part<=233;part++)
                Check((int)goal.Invoke(null,new[]{state,(object)part})==Math.Min(part,current=="Hidden"?0:current=="Core"?85:233),"LOD target");
            for(int d=0;d<=100;d++)
            foreach(bool hidden in new[]{false,true}){
                var eye=Activator.CreateInstance(vec,(float)d,0f,0f);
                string found=method.Invoke(null,new object[]{cfg,zero,z,-1,false,false,true,eye,z,-1,true,!hidden,state,0f}).ToString();
                string want=hidden||d>(current=="Hidden"?72:90)?"Hidden":d<=(current=="Full"?22:18)?"Full":"Core";
                Check(found==want,current+" at "+d+" m: "+found+" vs "+want);
                counts[found]++;
                detail.Add($"{current},{d},{hidden},{want},{found}");
            }
        }
        string file=Path.Combine(AppContext.BaseDirectory,"distance.csv");
        File.WriteAllLines(file,detail);
        var rows=File.ReadAllLines(file).Skip(1).Select(x=>x.Split(',')).ToArray();
        Check(rows.Length==606&&rows.All(r=>r[3]==r[4]),"Distance detail mismatch");
        foreach(var entry in counts)Check(entry.Value==rows.Count(r=>r[4]==entry.Key),"LOD totals");
        Console.WriteLine("PASS LOD targets and distances, hidden={0}, full={1}, core={2}",counts["Hidden"],counts["Full"],counts["Core"]);
    }
    public static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var m=Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>{
            var p=Path.Combine(m,new AssemblyName(e.Name).Name+".dll");
            return File.Exists(p)?Assembly.LoadFrom(p):null;
        };
        try{
            var plugin=Assembly.Load(File.ReadAllBytes(args[1]));
            var api=Assembly.LoadFrom(Path.Combine(m,"LabApi.dll"));
            CheckGame(plugin,api);
            CheckDistance(plugin);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
