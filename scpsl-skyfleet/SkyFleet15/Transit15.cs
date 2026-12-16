using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using LabApi.Features.Wrappers;
using UnityEngine;
using Log=LabApi.Features.Console.Logger;
using PrimitiveKind=AdminToys.PrimitiveToyType;
using Flags=AdminToys.PrimitiveFlags;

public sealed partial class FleetPreview
{
    // Only the flat, bundled Transit07 layout is supported. Keep a single copy
    // of the geometry for both hosts without loading the 14.x ProjectMER DLL.
    static Vector3 ReadVector(JsonElement v)=>new(v.GetProperty("x").GetSingle(),
        v.GetProperty("y").GetSingle(),v.GetProperty("z").GetSingle());
    static Color32 Paint(JsonElement prop)
    {
        string[] rgb=prop.GetProperty("Color").GetString().Split(':');
        if(rgb.Length!=4 || rgb[3]!="1") throw new InvalidDataException("Invalid stage color");
        byte Channel(int i)=>byte.Parse(rgb[i],CultureInfo.InvariantCulture);
        return new Color32(Channel(0),Channel(1),Channel(2),255);
    }
    readonly List<AdminToy> stage=new();
    T StagePart<T>(T part,string name) where T:AdminToy
    {
        if(part==null) throw new InvalidOperationException("Cannot create "+name);
        stage.Add(part);
        part.Transform.gameObject.name=name;
        part.IsStatic=true;
        return part;
    }
    void BuildTransit()
    {
        try
        {
            using var file=typeof(FleetPreview).Assembly.GetManifestResourceStream("Transit07.json");
            using var layout=JsonDocument.Parse(file);
            int parent=layout.RootElement.GetProperty("RootObjectId").GetInt32();
            var root=StagePart(PrimitiveObjectToy.Create(origin,Quaternion.identity,Vector3.one,null,false),
                "CustomSchematic-Transit07");
            root.Type=PrimitiveKind.Cube;
            root.Flags=Flags.None;
            root.Spawn();
            foreach(var block in layout.RootElement.GetProperty("Blocks").EnumerateArray())
            {
                if(block.GetProperty("ParentId").GetInt32()!=parent) throw new InvalidDataException("Nested stage item");
                var prop=block.GetProperty("Properties");
                var name=block.GetProperty("Name").GetString();
                int kind=block.GetProperty("BlockType").GetInt32();
                var position=ReadVector(block.GetProperty("Position"));
                var scale=ReadVector(block.GetProperty("Scale"));
                var rot=Quaternion.Euler(ReadVector(block.GetProperty("Rotation")));
                if(kind==0)
                {
                    var mark=new GameObject(name).transform;
                    mark.SetParent(root.Transform,false);
                    mark.SetLocalPositionAndRotation(position,rot);
                }
                else if(kind==1)
                {
                    var toy=StagePart(PrimitiveObjectToy.Create(position,rot,scale,root.Transform,false),name);
                    toy.Transform.SetLocalPositionAndRotation(position,rot);
                    toy.Type=prop.GetProperty("PrimitiveType").GetInt32() switch {
                        2=>PrimitiveKind.Cylinder,3=>PrimitiveKind.Cube,
                        _=>throw new InvalidDataException(name)
                    };
                    toy.Flags=(Flags)prop.GetProperty("PrimitiveFlags").GetInt32();
                    toy.Color=Paint(prop);
                    toy.Spawn();
                }
                else if(kind==2)
                {
                    var lamp=StagePart(LightSourceToy.Create(position,rot,scale,root.Transform,false),name);
                    lamp.Transform.SetLocalPositionAndRotation(position,rot);
                    lamp.Type=LightType.Point;
                    lamp.ShadowType=LightShadows.None;
                    lamp.Color=Paint(prop);
                    lamp.Range=prop.GetProperty("Range").GetSingle();
                    lamp.Intensity=prop.GetProperty("Intensity").GetSingle();
                    lamp.Spawn();
                }
                else throw new InvalidDataException(name);
            }
        }
        catch(Exception e)
        {
            ReleaseTransit();
            Log.Error("[Fleet] Transit07 build failed "+e);
        }
    }
    void ReleaseTransit()
    {
        for(int i=stage.Count-1;i>=0;i--)
        {
            try { if(!stage[i].IsDestroyed) stage[i].Destroy(); }
            catch(Exception ex) { Log.Warn("[Fleet] Transit cleanup "+ex.Message); }
        }
        stage.Clear();
    }
}
