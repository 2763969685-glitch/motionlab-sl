using System;
using CommandSystem;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using System.Linq;
using CustomPlayerEffects;
using System.Text;
using System.Globalization;

public sealed class LightBench : Plugin {
 public override string Name => "LightBench";
 public override string Author => "Lab";
 public override string Description => "Offline lighting fixture";
 public override Version Version => new Version(1,0,0);
 public override Version RequiredApiVersion => new Version(1,1,7);
 public override void Enable(){}
 public override void Disable(){}
}
[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class LightCommand : ICommand {
 public string Command=>"nvbench";
 public string[] Aliases=>new string[0];
 public string Description=>"Local only";
 public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response){
  response="denied";
  if(!Misc.CheckPermission(sender,PlayerPermissions.ServerConfigs) || args.Count!=1 ||
    Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER")!="1")return false;
  string op=args.Array[args.Offset];
  var p=Player.ReadyList.First(x=>!x.IsDummy&&!x.IsHost);
  if(op=="dark") Map.TurnOffLights(90f);
  if(op=="bright") Map.TurnOnLights();
  if(byte.TryParse(op,out byte level))p.GetEffect<NightVision>().ServerSetState(level,0,false);
  response="NVTEST "+op+" boost="+p.GetEffect<NightVision>().Intensity+" human="+p.IsHuman;
  return true;
 }
}
