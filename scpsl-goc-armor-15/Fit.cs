using System;
using System.Collections.Generic;
using System.Reflection;
using LabApi.Features.Wrappers;
using UnityEngine;
using Bone=UnityEngine.HumanBodyBones;

namespace Goc09.Wear15;

// Socket poses are expressed in player-local metres. A bone is never used
// as a network parent, because individual Unity bones have no network ID.
internal sealed class Fit
{
    private readonly Player player;
    private readonly Transform root;
    private readonly Dictionary<Bone,Transform> bones=new();
    private static readonly PropertyInfo Role=typeof(Player).GetProperty("RoleBase")!;
    private static readonly Type Fpc=Role.PropertyType.Assembly.GetType("PlayerRoles.FirstPersonControl.IFpcRole",true)!;
    private static readonly PropertyInfo Movement=Fpc.GetProperty("FpcModule")!;
    private static readonly Bone[] Used={
        Bone.Hips,Bone.Chest,Bone.UpperChest,Bone.Neck,Bone.Head,
        Bone.LeftUpperArm,Bone.LeftLowerArm,Bone.LeftHand,Bone.RightUpperArm,Bone.RightLowerArm,Bone.RightHand,
        Bone.LeftUpperLeg,Bone.LeftLowerLeg,Bone.LeftFoot,Bone.LeftToes,
        Bone.RightUpperLeg,Bone.RightLowerLeg,Bone.RightFoot,Bone.RightToes};
    private static object? Read(object? o,string name)
    {
        if(o==null)return null;
        var type=o.GetType();
        return type.GetProperty(name)?.GetValue(o)??type.GetField(name)?.GetValue(o);
    }
    internal Fit(Player p)
    {
        player=p;root=(p.GameObject??throw new InvalidOperationException("Player root")).transform;
        object? role=Role.GetValue(p);
        if(!Fpc.IsInstanceOfType(role))throw new InvalidOperationException("需要第一人称人类角色。");
        object? movement=Movement.GetValue(role);
        object? model=Read(movement,"CharacterModelInstance");
        var go=(model as Component)?.gameObject??model as GameObject;
        if(go==null)return;
        foreach(var a in go.GetComponentsInChildren<Animator>(true))
        {
            if(a==null||a.avatar==null||!a.avatar.isValid||!a.isHuman)continue;
            foreach(var b in Used)
            {
                var t=a.GetBoneTransform(b);
                if(t!=null)bones[b]=t;
            }
            if(bones.Count!=0)break;
        }
        if(bones.Count==Used.Length)return;
        // Some dedicated-server prefabs retain transforms but strip the Avatar.
        foreach(var t in go.GetComponentsInChildren<Transform>(true))
        {
            var name=t.name.Replace(" ","").Replace("_","").Replace(".","").ToLowerInvariant();
            foreach(var b in Used)
            {
                if(bones.ContainsKey(b))continue;
                string id=b.ToString().ToLowerInvariant();
                if(name==id || name.EndsWith(":"+id,StringComparison.Ordinal) ||
                   name=="mixamorig"+id || Alias(name,id))bones[b]=t;
            }
        }
    }
    private static bool Alias(string n,string id)
    {
        string mix=id.Replace("upperarm","arm").Replace("lowerarm","forearm")
            .Replace("upperleg","upleg").Replace("lowerleg","leg");
        return n==mix||n.EndsWith(":"+mix,StringComparison.Ordinal)||n=="mixamorig"+mix;
    }
    private bool Has(Bone b)=>bones.TryGetValue(b,out var t)&&t!=null;
    // Adjacent segments share joints. Read each Unity transform once per pose.
    private readonly Dictionary<Bone,Vector3> local=new();
    private Vector3 At(Bone b)
    {
        if(!local.TryGetValue(b,out var point))
            local.Add(b,point=root.InverseTransformPoint(bones[b].position));
        return point;
    }
    internal bool HasBody=>Has(Bone.Hips)&&Has(Bone.Head)&&(Has(Bone.Neck)||Has(Bone.UpperChest)||Has(Bone.Chest));
    internal readonly Dictionary<string,(Vector3 p,Quaternion q)> Poses=new();
    // Keep the bottom of the helmet seated on the top of the vest.
    private const float HelmetHeight = .184f;
    internal void Sample()
    {
        if(!TrySample())throw new InvalidOperationException("角色骨架尚未就绪。");
    }
    internal bool TrySample(bool coreOnly=false)
    {
        Poses.Clear();
        local.Clear();
        var camera=player.Camera;
        var look=Quaternion.Inverse(root.rotation)*camera.rotation;
        var f=look*Vector3.forward;
        var lookingDown=f.y < -.57357644f; // sin(-35 degrees)
        f.y=0;
        var yaw=f.sqrMagnitude<.0001f?Quaternion.identity:Quaternion.LookRotation(f,Vector3.up);
        // Only the cosmetic shell stops at the collar. Leave camera and bones alone.
        var helmetLook=lookingDown
            ? yaw*Quaternion.LookRotation(new Vector3(0,-.57357644f,.81915204f),Vector3.up)
            : look;
        var eye=root.InverseTransformPoint(camera.position);
        // Upper-body-only fallback follows crouch and gaze without simulating absent limbs.
        var head=eye+look*new Vector3(0,-.034f,-.069f);
        var chest=head+yaw*new Vector3(0,-.291f,-.025f);
        head=chest+yaw*new Vector3(0,HelmetHeight,.025f);
        var torso=yaw;
        if(HasBody)
        {
            var hip=At(Bone.Hips);
            var neck=Has(Bone.Neck)?At(Bone.Neck):At(Bone.Head)-Vector3.up*.092f;
            var up=neck-hip;
            if(up.sqrMagnitude<.025f||up.sqrMagnitude>1.5f)return false;
            if(Has(Bone.RightUpperArm)&&Has(Bone.LeftUpperArm))
            {
                var right=At(Bone.RightUpperArm)-At(Bone.LeftUpperArm);
                var forward=Vector3.Cross(right,up);
                if(forward.sqrMagnitude>.00001f)torso=Quaternion.LookRotation(forward,up);
            }
            else torso=Quaternion.FromToRotation(Vector3.up,up)*yaw;
            // Preserve lateral head motion and gaze. Varying skeleton neck
            // lengths must not open a gap between the helmet and the plates.
            chest=Vector3.Lerp(hip,neck,.749f);
            head=At(Bone.Head)+yaw*new Vector3(0,0,.025f);
            head.y=chest.y+HelmetHeight;
            if(coreOnly)
            {
                Poses.Add("Chest",(chest,torso));
                Poses.Add("Head",(head,helmetLook));
                return true;
            }
            // A free head turn should not swing the skirt into a raised thigh.
            var pelvis=yaw;
            if(Has(Bone.LeftUpperLeg)&&Has(Bone.RightUpperLeg))
            {
                var across=At(Bone.RightUpperLeg)-At(Bone.LeftUpperLeg);
                var front=Vector3.Cross(across,Vector3.up);
                if(front.sqrMagnitude>.00001f)pelvis=Quaternion.LookRotation(front,Vector3.up);
            }
            Poses.Add("Hips",(hip,pelvis));
            void Segment(string key,Bone a,Bone b)
            {
                if(!Has(a)||!Has(b))return;
                var start=At(a);var end=At(b);var v=start-end;
                if(v.sqrMagnitude<.0036f||v.sqrMagnitude>1f)return;
                Poses.Add(key,((start+end)*.5f,Quaternion.FromToRotation(torso*Vector3.up,v)*torso));
            }
            Segment("ArmL",Bone.LeftUpperArm,Bone.LeftLowerArm);
            Segment("ArmR",Bone.RightUpperArm,Bone.RightLowerArm);
            Segment("ForeL",Bone.LeftLowerArm,Bone.LeftHand);
            Segment("ForeR",Bone.RightLowerArm,Bone.RightHand);
            Segment("ThighL",Bone.LeftUpperLeg,Bone.LeftLowerLeg);
            Segment("ThighR",Bone.RightUpperLeg,Bone.RightLowerLeg);
            Segment("ShinL",Bone.LeftLowerLeg,Bone.LeftFoot);
            Segment("ShinR",Bone.RightLowerLeg,Bone.RightFoot);
            // Use ankle position and toe heading. Keep soles level as the
            // knees flex, including rigs without separate toe transforms.
            void Boot(string key,Bone foot,Bone toes)
            {
                if(!Has(foot))return;
                var ankle=At(foot);
                var heading=pelvis;
                if(Has(toes))
                {
                    var toe=At(toes)-ankle;
                    toe.y=0;
                    if(toe.sqrMagnitude>.0004f&&toe.sqrMagnitude<.25f)
                        heading=Quaternion.LookRotation(toe,Vector3.up);
                }
                Poses.Add(key,(ankle,heading));
            }
            Boot("FootL",Bone.LeftFoot,Bone.LeftToes);
            Boot("FootR",Bone.RightFoot,Bone.RightToes);
        }
        Poses.Add("Chest",(chest,torso));
        Poses.Add("Head",(head,helmetLook));
        return true;
    }
}
