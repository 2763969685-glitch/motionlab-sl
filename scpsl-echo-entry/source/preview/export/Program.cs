using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Text.Json;
using EchoEntry;

var film = new Sequence();
var rigs = film.World.Groups;
const int fps = 24;
float[] vecs(Vector3 p) => [p.X,p.Y,p.Z];
float[] Q(Quaternion q) => [q.X,q.Y,q.Z,q.W];
var groups=rigs.Select(g=>new {name=g.Name, parts=g.Parts.Select(s=>new {
    shape=s.Shape, p=vecs(s.P),q=Q(s.Q),s=vecs(s.S),rgb=s.Color,range=s.Range,intensity=s.Intensity
})});
var frames=new List<object>();
for(int k=0;k<fps*Sequence.Duration;k++)
{
    film.At(k/(float)fps);
    frames.Add(rigs.Select(g=>g.Visible?vecs(g.P).Concat(Q(g.Q)).ToArray():null).ToArray());
}
File.WriteAllText("scene.json",JsonSerializer.Serialize(new {fps,groups,frames}));
Console.WriteLine($"{rigs.Count} rig nodes, {rigs.Sum(g=>g.Parts.Count)} parts, {frames.Count} frames");
if(args.Contains("--geometry"))return;
float[] track = new EchoScore().Render(true);
using var output = new BinaryWriter(File.Create("echo.wav"));
void FourCC(string s) => output.Write(Encoding.ASCII.GetBytes(s));
FourCC("RIFF"); output.Write(36 + track.Length * 2); FourCC("WAVEfmt ");
output.Write(16); output.Write((short)1); output.Write((short)2);
output.Write(48000); output.Write(192000); output.Write((short)4); output.Write((short)16);
FourCC("data"); output.Write(track.Length * 2);
foreach (float value in track) output.Write((short)Math.Round(value * 32767));
