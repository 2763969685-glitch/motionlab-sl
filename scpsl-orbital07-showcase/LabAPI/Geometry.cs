using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Orbital07;

internal readonly struct Part
{
    internal readonly bool Pod;
    internal readonly string Name, Shape;
    internal readonly Vector3 Position, Size;
    internal readonly Quaternion Orientation;
    internal readonly Color32 Color;

    private Part(string[] row)
    {
        float Number(int i) => float.Parse(row[i], NumberStyles.Float, CultureInfo.InvariantCulture);
        if (row.Length != 14 || row[0] is not ("pod" or "station") ||
            row[2] is not ("Cube" or "Sphere" or "Cylinder") || row[13].Length != 6)
            throw new InvalidDataException("Invalid model record.");
        Pod = row[0] == "pod";
        Name = row[1];
        Shape = row[2];
        Position = new Vector3(Number(3), Number(4), Number(5));
        // The Unity cylinder has diameter 1 and height 2 at unit scale.
        Size = new Vector3(Number(6), Number(7) * (Shape == "Cylinder" ? .5f : 1f), Number(8));
        Orientation = new Quaternion(Number(9), Number(10), Number(11), Number(12));
        float norm = Orientation.x*Orientation.x + Orientation.y*Orientation.y +
                     Orientation.z*Orientation.z + Orientation.w*Orientation.w;
        if (!(Math.Abs(norm - 1) < .0001f && Position.sqrMagnitude < 2500f &&
              Size.x > 0 && Size.y > 0 && Size.z > 0 && Size.sqrMagnitude < 2500f))
            throw new InvalidDataException("Invalid transform for " + Name);
        uint rgb = uint.Parse(row[13], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        Color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }

    internal static Part[] Load(string resource = "Orbital07.csv")
    {
        using var stream = typeof(Part).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException(resource + " missing from assembly.");
        using var reader = new StreamReader(stream);
        if (reader.ReadLine() != "group,name,shape,x,y,z,sx,sy,sz,qx,qy,qz,qw,rgb")
            throw new InvalidDataException("Incorrect model schema.");
        var parts = new List<Part>();
        var names = new HashSet<string>();
        while (reader.ReadLine() is string row)
        {
            var part = new Part(row.Split(','));
            if (!names.Add(part.Name)) throw new InvalidDataException("Duplicate " + part.Name);
            parts.Add(part);
        }
        if (parts.Count > 348 || !parts.Exists(p => p.Pod) || !parts.Exists(p => !p.Pod))
            throw new InvalidDataException("Missing group or too many network objects.");
        return parts.ToArray();
    }
}

internal sealed class Exhibit
{
    internal readonly string Name;
    internal readonly Part[] Parts;
    internal readonly Vector3 Stroke;
    internal readonly float Span, Distance;

    internal Exhibit(string name, string resource, Vector3 stroke, float span, float distance)
    {
        Name = name;
        Parts = Part.Load(resource);
        Stroke = stroke;
        Span = span;
        Distance = distance;
    }
}
