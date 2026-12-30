using System;
using System.Globalization;
using CommandSystem;
using LabApi.Features.Wrappers;
using UnityEngine;

[CommandHandler(typeof(GameConsoleCommandHandler))]
[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class ScarletCommand : ICommand
{
    public string Command=>"scarlet";
    public string[] Aliases=>new[] {"bsdemo"};
    public string Description=>"scarlet bridge|aim [player-id]|x y z [rings|streams] / scarlet status|stop";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response)
    {
        response="Requires PlayersManagement.";
        if(!sender.CheckPermission(PlayerPermissions.PlayersManagement))return false;
        var app=BlackSunLive.Current;
        if(app==null){response="ScarletScion is disabled.";return false;}
        if(args.Count==0 || args.Count==1&&args.At(0)=="status"){response=app.Status;return true;}
        if(args.Count==1&&args.At(0)=="stop"){app.Stop();response=app.Status;return true;}
        response=Description;
        int first=0,end=args.Count;
        int? observer=null;
        if(end>=2 && args.At(1)=="canopy"){
            if(!int.TryParse(args.At(0),out int legacy))return false;
            observer=legacy;
            first=2;
        }
        string last=args.At(end-1);
        if(last=="rings"||last=="streams")end--;
        int length=end-first;
        bool bridge=length==0||length==1&&args.At(first)=="bridge";
        Vector3 target;
        if(bridge) {
            if(!app.BridgeCentre(out target)){
                response="Gate A bridge geometry not verified. Strike cancelled.";
                return false;
            }
        } else if(length<=2 && args.At(first)=="aim") {
            if(length==2){
                if(observer.HasValue||!int.TryParse(args.At(first+1),out int id))return false;
                observer=id;
            }
            Player player=observer.HasValue?Player.Get(observer.Value):Player.Get(sender);
            if(player==null || !player.IsAlive){response="Use aim with a living player's ID.";return false;}
            var cam=player.Camera;
            var hits=Physics.RaycastAll(cam.position,cam.forward,240f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            int index=Array.FindIndex(hits,h=>!h.collider.transform.IsChildOf(cam.root));
            if(index<0||hits[index].normal.y<.55f){
                response="Aim at an exposed floor within 240 metres.";return false;
            }
            target=hits[index].point;
        } else if(length==3) {
            bool Read(int i,out float v)=>float.TryParse(args.At(first+i),NumberStyles.Float,
                CultureInfo.InvariantCulture,out v)&&Math.Abs(v)<=1024;
            if(!Read(0,out float x)||!Read(1,out float y)||!Read(2,out float z)){
                response="Provide three finite world coordinates in [-1024,1024].";return false;
            }
            target=new Vector3(x,y,z);
        } else return false;
        return app.Start(target,bridge,last!="streams",out response);
    }
}
