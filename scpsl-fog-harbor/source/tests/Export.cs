using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using TandemEntry;

internal static class Export
{
    public static void Save(string file)
    {
        const int fps = 12;
        const double duration = Sequence.Duration;
        var art = new Canvas();
        List<object> Sample(bool reduced)
        {
            var frames = new List<object>();
            int largest = 0, total = 0;
            for (int i = 0; i < duration * fps; i++)
            {
                double t = (double)i / fps;
                Sequence.Draw(art, t, Sequence.CodeNames, true, reduced);
                var layers = new List<object>(art.Rows.Count);
                foreach (var row in art.Rows)
                {
                    layers.Add(new
                    {
                        x = row.X, y = row.Y, w = row.Step * row.Glyphs.Length, h = row.H,
                        alpha = Math.Round(row.Alpha / 255.0, 4), c = "#" + row.Rgb,
                        text = row.Step == 0 ? row.Glyphs : "", align = row.Align
                    });
                }
                string hint = art.Native();
                int bytes = Encoding.UTF8.GetByteCount(hint);
                largest = Math.Max(largest, bytes);
                total += bytes;
                frames.Add(new { t, hint, layers });
            }
            Console.WriteLine($"{(reduced ? "Minimal" : "Full")} {frames.Count} frames, mean {total / frames.Count} B, max {largest} B (native UTF-8).");
            return frames;
        }
        var data = new { width = 1920, height = 1080, fps, duration, frames = Sample(false), minimal = Sample(true) };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, JsonSerializer.Serialize(data,
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
}
