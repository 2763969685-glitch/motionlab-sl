using System;
using System.Linq;
using System.Reflection;
using CommandSystem;
using UnityEngine;
using LabApi.Features.Wrappers;
using LabApi.Events.Handlers;
using LabApi.Events.Arguments.PlayerEvents;
using UserSettings.ServerSpecific;
using static MEC.Timing;
using static UserSettings.ServerSpecific.ServerSpecificSettingsSync;
class VerifyPair {
    static void Require(bool ok,string reason){ if(!ok)throw new Exception(reason); }
    static void Tap(Player p,KeyCode key) {
        var entry=DefinedSettings.Cast<SSKeybindSetting>().Single(k=>k.Key==key);
        ServerOnSettingValueReceived(new ReferenceHub{player=p},entry);
    }
    static object Load(Assembly a,string name)=>Activator.CreateInstance(a.GetType("Nocturne."+name,true));
    static void Call(object obj,string name)=>obj.GetType().GetMethod(name).Invoke(obj,null);
    static void Main(string[] names) {
        var modules=names.Select(n=>Assembly.LoadFrom(n+".Test.dll")).ToArray();
        var plugins=modules.Select(m=>Load(m,"NightPlugin")).ToArray();
        Player.ReadyList.AddRange(Enumerable.Range(0,50).Select(i=>new Player{connectionId=i}));
        foreach(var plugin in plugins)Call(plugin,"Enable");
        Step(410);
        var all=Player.ReadyList;
        bool pair=names.Length==2;
        string pre=pair?"Nocturne":names[0];
        Require(DefinedSettings.Length==names.Length,"key count");
        Require(all.All(p=>p.Nodes.Count==1 && p.Nodes[pre]>=204),"one preload per player");
        var command=(ICommand)Load(modules[0],"NightCommand");
        Require(command.Execute(new ArraySegment<string>(Array.Empty<string>()),all[0],out _),"command");
        Step(62);
        Require(all[0].Lit==names[0] && all.Skip(1).All(p=>p.Lit==""),"command isolation");
        Tap(all[0],names[0]=="Nocturne"?KeyCode.H:KeyCode.J);
        Step(85);
        Require(all[0].Lit=="" && all[0].Hud=="","normal stow");
        for(int frame=0;frame<190;frame++){
            Step(1);
            Require(all[0].CurrentHint=="","stale meter resurfaced");
        }
        if(pair){
            foreach(var p in all)Tap(p,p.connectionId%2==0?KeyCode.H:KeyCode.J);
            Step(75);
            foreach(var p in all){
                bool h=p.connectionId%2==0;
                Require(p.Lit==(h?"Nocturne":"Vesper"),"independent players");
                Tap(p,h?KeyCode.J:KeyCode.H);
                Tap(p,KeyCode.J);
                Tap(p,KeyCode.H);
            }
            Step(109);
            foreach(var p in all) {
                bool j=p.connectionId%2==0;
                Require(p.Lit==(j?"Vesper":"Nocturne") && p.Hud.Contains(j?"VX / 04":"PN / 04"),"crossed handoff");
                Tap(p,j?KeyCode.J:KeyCode.H);
            }
            Step(90);
            foreach(var p in all){ Tap(p,KeyCode.H);Tap(p,KeyCode.J); }
            Step(14);
            var changed=all[0];
            changed.RoleBase=new PlayerRoles.PlayerRoleBase();
            changed.Lit="";
            PlayerEvents.ChangedRole(new PlayerChangedRoleEventArgs{Player=changed});
            Step(140);
            Require(changed.Lit=="" && changed.Hud=="" && changed.Visible=="","role cancels queued lens");
            Require(all.Skip(1).All(p=>p.Lit=="Vesper"),"handoff while lowering");
            foreach(var p in all.Skip(1))Tap(p,KeyCode.H);
            Call(plugins[Array.IndexOf(names,"Vesper")],"Disable");
            Step(80);
            Require(all.Skip(1).All(p=>p.Lit=="Nocturne"),"peer unloaded in flight");
        }
        foreach(var plugin in plugins)if(!pair || plugin.GetType().Assembly.GetName().Name=="Nocturne.Test")Call(plugin,"Disable");
        Require(all.All(p=>p.Lit=="" && p.Hud=="" && p.Visible==""),"cleanup");
        Require(DefinedSettings.Length==0 && ServerOnSettingValueReceived==null,"leaked key/event");
        Console.WriteLine("Passed simulated lifecycle and exclusivity: "+string.Join(" + ",names));
    }
}
