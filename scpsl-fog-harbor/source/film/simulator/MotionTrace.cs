using System;
using System.IO;
using System.Linq;
using TandemEntry;
using LabApi.Features.Wrappers;
using UnityEngine;
using PlayerRoles;
using static System.MathF;

// Sample the plugin without running Unity or loading a game's meshes.
// Record actual primitive dimensions, point lights, actor pivots and aim.
internal static class MotionTrace
{
    static void Main(string[] args)
    {
        using var writer = new BinaryWriter(File.Create(args.Length == 0 ? "stage.bin" : args[0]));
        var cfg = new Config { VolumePercent = 0 };
        var audience = new Player(1, "DIRECTOR", 1);
        Player.List.Add(audience);
        var stage = new CaptainStage(0);
        var minimal = new System.Collections.Generic.HashSet<Player>();
        var audio = new AudioBus();
        void Vec(Vector3 v) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
        void WritePose(int type, Vector3 p, Quaternion q, Vector3 scale, Color c, float value = 0, float range = 0)
        {
            writer.Write(type);
            Vec(p - stage.Origin);
            Vec(q*new Vector3(scale.x,0,0)); Vec(q*new Vector3(0,scale.y,0)); Vec(q*new Vector3(0,0,scale.z));
            writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a);
            writer.Write(value); writer.Write(range);
        }
        const int fps = 30;
        int total = (int)(Sequence.Duration * fps);
        writer.Write(total);
        stage.Begin();
        stage.AdmitPreview(audience, false);
        try {
            for(int i=0; i<total; ++i)
            {
                float t=(float)i/fps;
                // Sample just after the frame boundary so round-off never reuses a previous frame.
                Time.realtimeSinceStartup=1.12f+t+.0002f;
                if(!stage.Advance(Time.realtimeSinceStartup,cfg,audio,minimal))
                    throw new InvalidOperationException($"Stage stopped at {t}");
                var pieces=AdminToy.List.OfType<PrimitiveObjectToy>()
                    .Where(s=>s.Flags==AdminToys.PrimitiveFlags.Visible).ToList();
                var lights=AdminToy.List.OfType<LightSourceToy>().ToList();
                var actors=Player.List.Where(p=>p.IsDummy).ToList();
                writer.Write(pieces.Count+lights.Count+actors.Count);
                foreach(var item in pieces) {
                    var x=item.Transform;
                    WritePose(item.Type switch {
                        PrimitiveType.Cube=>0, PrimitiveType.Sphere=>1, PrimitiveType.Cylinder=>2,
                        _=>throw new NotSupportedException(item.Type.ToString())
                    },x.position,x.rotation,x.lossyScale,item.Color);
                }
                foreach(var lamp in lights)
                    WritePose(3,lamp.Transform.position,lamp.Transform.rotation,Vector3.one,lamp.Color,lamp.Intensity,lamp.Range);
                int k=0;
                foreach(var p in actors) {
                    if (p.Role!=RoleTypeId.NtfCaptain) throw new InvalidOperationException("Incorrect role");
                    WritePose(4+k++,p.Position,Quaternion.Euler(0,p.LookRotation.y,0),Vector3.one,default,
                        p.LookRotation.x,p.LookRotation.y);
                }
                if(i%60==0 || i==493)
                    Console.WriteLine($"t={t,5:0.00}  meshes={pieces.Count}  lights={lights.Count}  actors={actors.Count}");
            }
        } finally { stage.Dispose(); }
        if(AdminToy.List.Count!=0 || Player.List.Count!=1)throw new InvalidOperationException("Cleanup failed");
    }
}

namespace TandemEntry {
    internal sealed partial class CaptainStage {
        internal Vector3 Origin => Eye;
    }
}
