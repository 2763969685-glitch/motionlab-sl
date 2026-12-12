using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace Scp049Skin
{
    internal static class Program
    {
        private static int Main(string[] arguments)
        {
            Piece[] hood = Shell.Build(HatStyle.Hood);
            Piece[] hat = Shell.Build(HatStyle.Black);
            Piece[] round = Shell.Build(HatStyle.Round);
            foreach (Piece[] style in new[] { hat, round })
            {
                int clothing = 0;
                foreach (Piece piece in style)
                {
                    if (piece.Slot == Slot.Hat) continue;
                    if (clothing >= hood.Length || hood[clothing++].Name != piece.Name)
                        return Fail("hat swap changes clothing");
                }
                if (clothing != hood.Length) return Fail("hat swap drops clothing");
            }
            if (hood.Length < 15 || hat.Length <= hood.Length || round.Length <= hood.Length) return Fail("part count");
            float hemBottom = 99f;
            float capeBottom = 99f;
            float hemHalfWidth = 0f;
            float capeHalfWidth = 0f;
            int shoulderPieces = 0;
            for (int i = 0; i < hood.Length; i++)
            {
                Piece piece = hood[i];
                if (piece.Name == "shoulder-facing" || piece.Name == "shoulder-yoke")
                {
                    float limit = piece.Name == "shoulder-facing" ? 0.156f : 0.172f;
                    if (piece.Slot != Slot.Body || OuterX(piece) > limit)
                        return Fail("shoulder attachment: " + piece.Name);
                    shoulderPieces++;
                }
                if (Math.Abs(piece.X) > 0.4f || piece.Name.Contains("sleeve"))
                    return Fail("unexpected arm overlay: " + piece.Name);
                float bottom = piece.Y - piece.SY * 0.5f;
                if (piece.Slot == Slot.TailLeft || piece.Slot == Slot.TailRight)
                {
                    hemBottom = Math.Min(hemBottom, bottom);
                    hemHalfWidth = Math.Max(hemHalfWidth, OuterX(piece));
                }
                if (piece.Slot == Slot.Cape)
                {
                    capeBottom = Math.Min(capeBottom, bottom);
                    capeHalfWidth = Math.Max(capeHalfWidth, OuterX(piece));
                }
                if (piece.Slot == Slot.Eyes)
                {
                    if (piece.SX > 0.008f || piece.SY > 0.008f) return Fail("eye glint covers the stock eye");
                }
                else if (TopY(piece) > 1.44f) return Fail("garment enters the head area: " + piece.Name);
            }
            if (shoulderPieces != 4) return Fail("missing shoulder pieces");
            if (!FitsStockCrown(hat)) return Fail("wide hat fit or eye clearance");
            if (!FitsStockCrown(round)) return Fail("round hat fit or eye clearance");
            if (hemBottom > 0.20f || hemHalfWidth < capeHalfWidth + 0.06f)
                return Fail("hem " + hemBottom.ToString("0.00") + " cape " + capeBottom.ToString("0.00"));

            if (!CheckMotion()) return Fail("cape motion or recovery");
            string outPath = Path.GetFullPath(arguments.Length > 0 ? arguments[0] : "refs/shell-try.png");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            using (Bitmap bitmap = new Bitmap(1280, 840))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.FromArgb(239, 234, 225));
                Draw(graphics, hood, 150, 25, 186f, 0f, "兜帽 · 正面", 0f);
                Draw(graphics, round, 470, 25, 186f, 0f, "黑色圆帽 · 正面", 0f);
                Draw(graphics, hood, 790, 25, 186f, 0f, "兜帽 · 背面", 180f);
                Draw(graphics, hat, 1110, 25, 186f, 0f, "宽檐 · 正面", 0f);
                Draw(graphics, hood, 240, 450, 172f, 0.77f, "左摆抬起", 37f);
                Draw(graphics, hood, 640, 450, 172f, 0.90f, "披风跟上", 37f);
                Draw(graphics, hood, 1040, 450, 172f, 1.11f, "右摆抬起", 37f);
                bitmap.Save(outPath, System.Drawing.Imaging.ImageFormat.Png);
            }
            Console.WriteLine(outPath);
            Console.WriteLine("parts hood=" + hood.Length + " hat=" + hat.Length + " hemBottom=" + hemBottom.ToString("0.00") + " capeBottom=" + capeBottom.ToString("0.00"));
            return 0;
        }

        private static double TopY(Piece piece)
        {
            double pitch = Radians(piece.Pitch), roll = Radians(piece.Roll);
            double x = piece.SX * Math.Cos(pitch) * Math.Sin(roll);
            double y = piece.SY * Math.Cos(pitch) * Math.Cos(roll);
            double z = piece.SZ * Math.Sin(pitch);
            return piece.Y + 0.5 * (piece.Sphere ? Math.Sqrt(x*x + y*y + z*z)
                : Math.Abs(x) + Math.Abs(y) + Math.Abs(z));
        }

        // Support along world X after Unity's Z, X, Y rotations. A tilted long
        // panel can extend well beyond its center plus half the local width.
        private static float OuterX(Piece piece)
        {
            const double rad = Math.PI / 180.0;
            double y = piece.Yaw * rad, p = piece.Pitch * rad, r = piece.Roll * rad;
            double a = Math.Cos(y), b = Math.Sin(y) * Math.Sin(p);
            double x = piece.SX * (a * Math.Cos(r) + b * Math.Sin(r));
            double h = piece.SY * (b * Math.Cos(r) - a * Math.Sin(r));
            double z = piece.SZ * Math.Sin(y) * Math.Cos(p);
            double extent = piece.Sphere ? Math.Sqrt(x*x + h*h + z*z)
                : Math.Abs(x) + Math.Abs(h) + Math.Abs(z);
            return Math.Abs(piece.X) + (float)(extent * 0.5);
        }

        private static bool FitsStockCrown(Piece[] pieces)
        {
            Piece brim = null;
            Piece liner = null;
            Piece crown = null;
            Piece dome = null;
            foreach (Piece piece in pieces)
            {
                if (piece.Slot != Slot.Hat) continue;
                if (piece.Name == "brim" || piece.Name == "low-round-brim") brim = piece;
                if (piece.Name == "hat-liner") liner = piece;
                if (piece.Name == "crown" || piece.Name == "fitted-round-crown") crown = piece;
                if (piece.Name == "crown-roll" || piece.Name == "round-crown-edge") dome = piece;

                // Keep even the lower edge of each tilted part above the rays
                // from the original eyes, including a viewer 15 degrees above.
                foreach (float elevation in new[] { 0f, 15f })
                {
                    // Only the forward ray matters. A rising brim may dip below
                    // eye height behind the wearer. In that case test against
                    // the higher, brim-parallel ray in front of the eyes.
                    double a = Radians(Math.Max(elevation, -piece.Pitch));
                    double b = Radians(piece.Pitch) + a;
                    double normal = (piece.Y - Shell.EyeY) * Math.Cos(a) - (piece.Z - 0.037f) * Math.Sin(a);
                    double y = Math.Cos(b) * piece.SY * 0.5;
                    double z = Math.Sin(b) * piece.SZ * 0.5;
                    double extent = piece.Sphere ? Math.Sqrt(y*y + z*z) : Math.Abs(y) + Math.Abs(z);
                    if (normal - extent < 0.003) return false;
                }
            }
            if (brim == null || liner == null || crown == null || dome == null) return false;
            double pitch = Radians(brim.Pitch);
            double linerOffset = (liner.Y - brim.Y) * Math.Cos(pitch) + (liner.Z - brim.Z) * Math.Sin(pitch);
            double top = (Shell.HoodCrownY - brim.Y) * Math.Cos(pitch) + (-0.037f - brim.Z) * Math.Sin(pitch);
            double domeOffset = (dome.Y - brim.Y) * Math.Cos(pitch) + (dome.Z - brim.Z) * Math.Sin(pitch);
            if (brim.Name == "brim")
            {
                // Measure in the hat's frame, so changing pitch will not bias
                // the front/rear balance or shorten the measured overhang.
                double offset = (crown.Z - brim.Z) * Math.Cos(pitch) - (crown.Y - brim.Y) * Math.Sin(pitch);
                double overhang = (brim.SZ - crown.SZ) * 0.5;
                if (Math.Abs(offset) > 0.002 || overhang - Math.Abs(offset) < 0.070) return false;
                if (dome.SX >= crown.SX || dome.SZ >= crown.SZ) return false;
            }
            return top > 0.035f && top < domeOffset + dome.SY * 0.5f
                && linerOffset < 0f && linerOffset + liner.SY * 0.5f > 0f
                && liner.SX < crown.SX && liner.SZ < crown.SZ
                && crown.Pitch == brim.Pitch && dome.Pitch == brim.Pitch && liner.Pitch == brim.Pitch;
        }

        private static int Fail(string why)
        {
            Console.Error.WriteLine(why);
            return 1;
        }

        private static void PosePoint(CapeMotion motion, Slot slot, ref float x, ref float y, ref float z)
        {
            for (; slot != Slot.Body; slot = Shell.ClothParent(slot))
            {
                float pitch, roll, pivotY, pivotZ;
                motion.Pose(slot, out pitch, out roll);
                Shell.ClothPivot(slot, out pivotY, out pivotZ);
                Rotate(0f, pivotY, Radians(roll), ref x, ref y);
                Rotate(pivotY, pivotZ, Radians(pitch), ref y, ref z);
            }
        }

        private static bool CheckMotion()
        {
            foreach (int fps in new[] { 20, 30, 60, 120 })
            {
                var motion = new CapeMotion();
                float dt = 1f / fps, left, right, roll;
                float min = 0f, max = 0f;
                float lift = 0f, trail = 0f;
                for (int i = 0; i < fps * 3; ++i)
                {
                    motion.Advance(dt, 2.6f * dt, 0f);
                    motion.Pose(Slot.TailLeft, out left, out roll);
                    motion.Pose(Slot.TailRight, out right, out roll);
                    min = Math.Min(min, left - right);
                    max = Math.Max(max, left - right);
                    if (left < 0f || right < 0f || Math.Max(left, right) > 20f) return false;
                    // Track a point near the centre of the left hem through all
                    // three pivots. A broken parent chain can still pass angle tests.
                    float x = -0.048f, y = 0.166f, z = -0.288f;
                    PosePoint(motion, Slot.TailLeft, ref x, ref y, ref z);
                    lift = Math.Max(lift, y - 0.166f);
                    trail = Math.Max(trail, -0.288f - z);
                    if (y < 0.15f || z > -0.27f) return false;
                }
                if (min > -6f || max < 6f) return false;
                if (lift < 0.04f || lift > 0.16f || trail < 0.20f || trail > 0.42f) return false;
                var strafe = new CapeMotion();
                for (int i = 0; i < fps; ++i) strafe.Advance(dt, 2.6f * dt, 2.6f * dt);
                strafe.Pose(Slot.Cape, out left, out roll);
                if (roll >= 0f) return false;
                for (int i = 0; i < fps * 2; ++i) motion.Advance(dt, 0f, 0f);
                motion.Pose(Slot.TailLeft, out left, out roll);
                if (left != 0f || roll != 0f) return false;
                motion.Advance(dt, 0.05f, 0.05f);
                motion.Advance(dt, 5f, 0f);
                motion.Pose(Slot.Cape, out left, out roll);
                if (left != 0f || roll != 0f) return false;
            }
            return true;
        }

        private static void Draw(Graphics graphics, Piece[] source, int originX, int originY, float scale,
            float walkTime, string title, float viewAngle)
        {
            float view = Radians(viewAngle);
            float viewCos = (float)Math.Cos(view);
            float viewSin = (float)Math.Sin(view);
            var motion = new CapeMotion();
            for (int i = 0; i < walkTime * 60; ++i) motion.Advance(1f / 60f, 0.045f, 0f);
            Piece[] pieces = (Piece[])source.Clone();
            Array.Sort(pieces, delegate (Piece a, Piece b)
            {
                return (a.Z * viewCos - a.X * viewSin).CompareTo(b.Z * viewCos - b.X * viewSin);
            });
            using (Font font = new Font("Microsoft YaHei", 12f))
            using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center })
            {
                graphics.DrawString(title, font, Brushes.Black, originX, originY + 1.95f * scale + 8f, format);
            }
            foreach (Piece piece in pieces)
            {
                float piecePitch = Radians(piece.Pitch);
                var points = new System.Collections.Generic.List<PointF>();
                int rings = piece.Sphere ? 9 : 2;
                int samples = piece.Sphere || piece.Cylinder ? 24 : 4;
                for (int ring = 0; ring < rings; ring++)
                {
                    float fraction = (float)ring / (rings - 1);
                    float latitude = (fraction - 0.5f) * (float)Math.PI;
                    float radius = piece.Sphere ? (float)Math.Cos(latitude) : 1f;
                    float localY = piece.SY * (piece.Sphere ? 0.5f * (float)Math.Sin(latitude) : fraction - 0.5f);
                    for (int i = 0; i < samples; i++)
                    {
                        float angle = i * 2f * (float)Math.PI / samples;
                        float x = piece.SX * 0.5f * radius * (samples == 4 ? (i < 2 ? -1f : 1f) : (float)Math.Cos(angle));
                        float y = localY;
                        float z = piece.SZ * 0.5f * radius * (samples == 4 ? (i % 2 == 0 ? -1f : 1f) : (float)Math.Sin(angle));
                        Rotate(0f, 0f, Radians(piece.Roll), ref x, ref y);
                        Rotate(0f, 0f, piecePitch, ref y, ref z);
                        Rotate(0f, 0f, Radians(-piece.Yaw), ref x, ref z);
                        x += piece.X;
                        y += piece.Y;
                        z += piece.Z;
                        PosePoint(motion, piece.Slot, ref x, ref y, ref z);
                        points.Add(new PointF(originX + (x * viewCos + z * viewSin) * scale,
                            originY + (1.95f - y) * scale));
                    }
                }
                PointF[] hull = Hull(points.ToArray());
                using (SolidBrush brush = new SolidBrush(Tint(piece.Tint)))
                {
                    if (hull.Length >= 3) graphics.FillPolygon(brush, hull);
                }
            }
        }

        private static float Radians(float angle)
        {
            return angle * (float)(Math.PI / 180.0);
        }

        private static void Rotate(float pivotA, float pivotB, float angle, ref float a, ref float b)
        {
            float da = a - pivotA;
            float db = b - pivotB;
            float c = (float)Math.Cos(angle);
            float s = (float)Math.Sin(angle);
            a = pivotA + da * c - db * s;
            b = pivotB + da * s + db * c;
        }

        private static PointF[] Hull(PointF[] points)
        {
            Array.Sort(points, delegate (PointF a, PointF b)
            {
                if (a.X == b.X) return a.Y.CompareTo(b.Y);
                return a.X.CompareTo(b.X);
            });
            PointF[] lower = new PointF[points.Length];
            int ln = 0;
            for (int i = 0; i < points.Length; i++)
            {
                while (ln >= 2 && Cross(lower[ln - 2], lower[ln - 1], points[i]) <= 0f) ln--;
                lower[ln++] = points[i];
            }
            PointF[] upper = new PointF[points.Length];
            int un = 0;
            for (int i = points.Length - 1; i >= 0; i--)
            {
                while (un >= 2 && Cross(upper[un - 2], upper[un - 1], points[i]) <= 0f) un--;
                upper[un++] = points[i];
            }
            PointF[] hull = new PointF[ln + un - 2];
            int h = 0;
            for (int i = 0; i < ln - 1; i++) hull[h++] = lower[i];
            for (int i = 0; i < un - 1; i++) hull[h++] = upper[i];
            return hull;
        }

        private static float Cross(PointF o, PointF a, PointF b)
        {
            return (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        }

        private static Color Tint(string name)
        {
            if (name == "cape") return Color.FromArgb(25, 32, 39);
            if (name == "cape-fold") return Color.FromArgb(34, 42, 49);
            if (name == "cape-seam") return Color.FromArgb(47, 55, 61);
            if (name == "hat-felt") return Color.FromArgb(32, 35, 40);
            if (name == "hat-leather") return Color.FromArgb(52, 33, 24);
            if (name == "hat-stitch") return Color.FromArgb(83, 58, 40);
            if (name == "felt") return Color.FromArgb(26, 28, 32);
            if (name == "felt-edge") return Color.FromArgb(12, 13, 15);
            if (name == "hatband") return Color.FromArgb(52, 39, 32);
            if (name == "binding") return Color.FromArgb(37, 43, 48);
            if (name == "lapel") return Color.FromArgb(52, 58, 60);
            if (name == "cloth-edge") return Color.FromArgb(79, 81, 78);
            if (name == "robe") return Color.FromArgb(40, 42, 44);
            if (name == "clasp") return Color.FromArgb(89, 79, 69);
            if (name == "metal") return Color.FromArgb(115, 128, 133);
            if (name == "cross-glow") return Color.FromArgb(255, 240, 194);
            if (name == "eye-glint") return Color.FromArgb(209, 153, 89);
            if (name == "leather") return Color.FromArgb(59, 36, 24);
            if (name == "leather-edge") return Color.FromArgb(93, 61, 41);
            if (name == "brass") return Color.FromArgb(130, 101, 62);
            if (name == "amber") return Color.FromArgb(116, 66, 27);
            if (name == "green-glass") return Color.FromArgb(58, 100, 85);
            if (name == "paper") return Color.FromArgb(166, 150, 114);
            if (name == "cape-ridge") return Color.FromArgb(41, 47, 52);
            if (name == "enamel") return Color.FromArgb(22, 46, 45);
            if (name == "gold-edge") return Color.FromArgb(175, 137, 84);
            if (name == "leather-shadow") return Color.FromArgb(24, 15, 11);
            if (name == "honey") return Color.FromArgb(187, 125, 59);
            if (name == "sea-glass") return Color.FromArgb(123, 165, 144);
            if (name == "piping") return Color.FromArgb(68, 70, 70);
            if (name == "coat-shadow") return Color.FromArgb(36, 38, 40);
            if (name == "cape-shadow") return Color.FromArgb(19, 23, 27);
            if (name == "lining") return Color.FromArgb(58, 25, 27);
            return Color.Gray;
        }
    }
}
