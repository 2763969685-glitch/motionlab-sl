using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using LabApi.Loader.Features.Plugins;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MEC;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;
public sealed partial class GocLive: Plugin {
 public override string Name => "GocLive";
 public override string Author => "GOC / Site-02";
 public override string Description => "GOC airlift / local multiplayer screening";
 public override Version Version=>new Version(1,2,0);
 public override Version RequiredApiVersion=>new Version(1,1,7);
 string root;
 bool active;
 void Note(string msg){
   Log.Info("[GOC] "+msg);
   if(root!=null)File.AppendAllText(Path.Combine(root,"status.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+msg+"\n");
 }
 public override void Enable(){
   var evidence=Environment.GetEnvironmentVariable("OFFLINE_LAB_EVIDENCE");
   if (Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER")!="1" ||
       string.IsNullOrEmpty(evidence) || !Directory.Exists(evidence)) return;
   root=Path.Combine(evidence,"goc");
   Directory.CreateDirectory(root);
   active=true;
   ServerEvents.WaitingForPlayers+=Waiting;
   Hook();
   Note("LabAPI ready.");
 }
 partial void Hook();
 partial void Unhook();
 partial void OnMap();
 public override void Disable(){active=false;ServerEvents.WaitingForPlayers-=Waiting;Unhook();}
 void Waiting(){
   if(!active || Server.Port<9100 || Server.Port>9299)return;
   Timing.CallDelayed(1.33f,()=>{if(active)try{OnMap();}catch(Exception ex){Note(ex.ToString());}});
 }
 static string V(Vector3 p)=>string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0:0.000},{1:0.000},{2:0.000}",p.x,p.y,p.z);
}
