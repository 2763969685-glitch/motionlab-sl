// Local test plugin only. Not compiled into UiuWear.
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using CommandSystem;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using Mirror;
using PlayerRoles;
using UnityEngine;

public sealed class UiuFit:Plugin {
    public override string Name=>"UiuFit";
    public override string Author=>"Offline";
    public override string Description=>"Isolated wardrobe test";
    public override Version Version=>new Version(1,0,0);
    public override Version RequiredApiVersion=>new Version(1,1,7);
    internal static UiuFit Test;
    readonly Vector3 origin=new Vector3(0,300.014f,-38.85f);
    readonly List<LightSourceToy> lights=new List<LightSourceToy>();
    Player cam;
    Player[] team;
    Shell[] rigs;
    CoroutineHandle routine;
    string path;
    internal string state="idle";
    public override void Enable(){
        var root=Environment.GetEnvironmentVariable("OFFLINE_LAB_EVIDENCE");
        if(!Directory.Exists(root))return;
        path=Path.Combine(root,"uiu-check.log");Test=this;
    }
    public override void Disable(){
        Test=null;
        if(path==null)return;
        Timing.KillCoroutines(routine);
        foreach(var x in lights)if(!x.IsDestroyed)x.Destroy();
    }
    void Log(string msg)=>File.AppendAllText(path,Time.realtimeSinceStartup.ToString("F3")+" "+msg+"\n");
    void Light(float x,float y,float z,Color c,float intensity){
        var light=LightSourceToy.Create(origin+new Vector3(x,y,z),null,false);
        light.IsStatic=true;light.Type=LightType.Point;light.Color=c;light.Intensity=intensity;
        light.Range=7;light.ShadowType=LightShadows.None;light.Spawn();lights.Add(light);
    }
    void Camera(float x,float z,float h,float aim, float pan=0){
        Vector3 eye=origin+new Vector3(x,h,z);
        var look=Quaternion.LookRotation(new Vector3(pan,aim-h,-z)).eulerAngles;
        cam.Position=eye-Vector3.up*.628f;
        cam.LookRotation=new Vector2(-Mathf.DeltaAngle(0,look.x),look.y);
    }
    void Place(int i,float x,float z,float turn=0){
        var p=team[i];p.Position=origin+new Vector3(x,.946f,z);
        p.LookRotation=new Vector2(0,180+turn);
    }
    void Check(bool ok,string name){
        Log((ok?"PASS ":"FAIL ")+name);
        if(!ok){state="failed";throw new InvalidOperationException(name);}
    }
    internal void Setup(){
        if(state!="idle")return;
        cam=Player.ReadyList.Single(x=>!x.IsNpc&&!x.IsHost&&x.Role==RoleTypeId.ClassD);
        team=Player.DummyList.Where(x=>x.Role==RoleTypeId.FacilityGuard).OrderBy(x=>x.PlayerId).ToArray();
        Check(team.Length==4,"four guards");
        cam.Gravity=Vector3.zero;Camera(0,-1.84f,1.22f,1f);
        Light(-1.95f,2.85f,-1.9f,new Color(1,.94f,.85f),10.2f);
        Light(2.1f,2.5f,-1.4f,new Color(.72f,.86f,1),7.6f);
        Light(.2f,2.9f,1.75f,new Color(.72f,.88f,1),11.9f);
        rigs=new Shell[4];
        Check(!UiuWear.EquipKit(null,1) && !UiuWear.EquipKit(team[0],5) && !UiuWear.EquipKit(team[0],-1),"bad arguments");
        for(int i=0;i<4;i++){
            var p=team[i];p.InfoArea=(PlayerInfoArea)0;p.Gravity=Vector3.zero;
            Place(i,i*5,0);
            Check(UiuWear.EquipKit(p,i+1),"equip "+(i+1));
            rigs[i]=UiuWear.Live.GetKit(p);
            Check(UiuWear.EquipKit(p,i+1)&&UiuWear.Live.GetKit(p)==rigs[i],"idempotent "+(i+1));
        }
        state="building";
    }
    internal string Read(){
        if(state=="building" && rigs.All(x=>x.Bound) && rigs[0].ObserverPartCount(cam)==Shell.Budget){
            Log(UiuWear.Live.LodStatus()); Log(UiuWear.Live.InspectViewer(cam));
            state="ready";
        }
        return "UIUFIT_"+state;
    }
    internal void Record(){
        if(state!="ready")return;
        state="recording";
        routine=Timing.RunCoroutine(Shots());
    }
    IEnumerator<float> Shots(){
        float start=Time.realtimeSinceStartup;
        Log("SLATE");
        bool rotated=false,close=false,armed=false,wide=false,walk=false,group=false;
        int featured=0;
        while(true){
            float t=Time.realtimeSinceStartup-start;
            if(t>21.0f)break;
            if(!rotated&&t>=.6f){
                Check(rigs[0].ObserverPartCount(cam)==Shell.Budget,"lead visible "+rigs[0].ObserverPartCount(cam));
                rotated=true;
            }
            if(t>=.75f && t<6.2f){
                float a=Mathf.SmoothStep(0f,360f,Mathf.Clamp01((t-.75f)/5.35f));
                team[0].LookRotation=new Vector2(0,180+a);
            }
            if(!close&&t>=6.25f){close=true;Camera(0,-.896f,1.62f,1.44f);}
            if(!armed&&t>=8.45f){
                armed=true;
                foreach(var p in team)p.CurrentItem=p.AddItem(ItemType.GunE11SR);
            }
            if(!wide&&t>=10.1f){
                wide=true;
                Camera(0,-1.95f,1.2f,1.01f);
                Log("RIFLE visible="+rigs[0].PropVisible+" count="+rigs[0].ObserverPartCount(cam));
            }
            if(!walk && t>=11.5f){walk=true;Camera(.04f,-4.99f,1.25f,1.01f);Place(0,0,0);}
            if(t>=11.7f && t<13.4f)Place(0,0,-3.18f*Mathf.Clamp01((t-11.7f)/1.56f));
            if(t>=13.8f&&t<18.6f){
                int index=Math.Min(3,1+(int)((t-13.8f)/1.59f));
                if(featured!=index){
                    Place(featured,-5*(featured+1),0);
                    featured=index;Place(featured,0,0);
                    if(index==1)Camera(0,-1.07f,1.6f,1.38f);
                    Log("VIEW "+(index+1));
                }
            }
            if(!group&&t>=18.6f){
                group=true;Camera(0,-2.05f,1.34f,1f);
                for(int i=0;i<4;i++)Place(i,(i-1.5f)*.98f,.11f*Mathf.Abs(i-1.5f));
            }
            yield return Timing.WaitForOneFrame;
        }
        Log(UiuWear.Live.InspectViewer(cam));
        for(int i=0;i<4;i++){
            var s=rigs[i];
            Check(s.Bound&&s.Count==Shell.Budget&&s.Drivers==13&&s.Count==s.Cubes+s.Cylinders+s.Spheres+s.Drivers&&s.ObserverPartCount(cam)==Shell.Budget,
                $"kit={i+1} total={s.Count} cubes={s.Cubes} cylinders={s.Cylinders} spheres={s.Spheres} joints={s.Drivers} observer={s.ObserverPartCount(cam)} prop={s.PropVisible} writes={s.Writes}");
        }
        foreach(var p in team)UiuWear.EquipKit(p,0);
        yield return Timing.WaitForSeconds(.55f);
        Check(rigs.All(x=>x.Count==0&&!x.Masked)&&team.All(x=>UiuWear.GetKitNumber(x)==0&&x.Role==RoleTypeId.FacilityGuard&&x.CurrentItem?.Type==ItemType.GunE11SR),"off, no masks, same roles and held items");
        Log("CLEAN");
        state="clean";
    }
}
[CommandHandler(typeof(RemoteAdminCommandHandler))]
public sealed class UiuFitCommand:ICommand {
    public string Command=>"uiucheck";
    public string[] Aliases=>Array.Empty<string>();
    public string Description=>"Offline fixture only";
    public bool Execute(ArraySegment<string> args,ICommandSender sender,out string response){
        response="Offline only";
        if(UiuFit.Test==null||!Misc.CheckPermission(sender,PlayerPermissions.ServerConfigs)||args.Count!=1)return false;
        string action=args.Array[args.Offset];
        if(action=="setup")UiuFit.Test.Setup();
        if(action=="play")UiuFit.Test.Record();
        response=UiuFit.Test.Read();return true;
    }
}
