using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Traces a weapon drawn on paper from a photo: finds the ink (against the paper around it, so shadows and uneven
    /// light don't matter), fills what the lines enclose, keeps the shape that lies along the guard → tip line the
    /// player clicked, cuts it off at the guard and turns its edge into a blade outline in metres — the same
    /// { along, across } outline the drawing pad writes. A pencil line with a small gap still closes.
    /// </summary>
    public static class WeaponPhoto
    {
        /// <summary>A photo shrunk for tracing: pixels bottom row first (y up, like a texture), and the filled shapes found in it.</summary>
        public sealed class Photo
        {
            public int width, height;
            public Color32[] pixels;
            /// <summary>Which shape each pixel belongs to (0 = paper), and how many shapes there are.</summary>
            public int[] shape;
            public int shapes;
        }

        const int MaxSide = 360;

        /// <summary>Reads a PNG or JPG file into a photo ready to trace, or null with the reason.</summary>
        public static Photo Load(string path, out string problem)
        {
            problem = null;
            byte[] bytes;
            try { bytes = System.IO.File.ReadAllBytes(path); }
            catch (System.Exception e) { problem = "Couldn't open that file: " + e.Message; return null; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(bytes)) { problem = "That isn't a picture I can read — use a PNG or JPG."; return null; }
                return Prepare(tex.GetPixels32(), tex.width, tex.height);
            }
            finally { if (Application.isPlaying) Object.Destroy(tex); else Object.DestroyImmediate(tex); }
        }

        /// <summary>Shrinks the picture and finds the drawn shapes in it.</summary>
        public static Photo Prepare(Color32[] src, int sw, int sh)
        {
            float s = Mathf.Min(1f, (float)MaxSide / Mathf.Max(sw, sh));
            int w = Mathf.Max(8, Mathf.RoundToInt(sw * s)), h = Mathf.Max(8, Mathf.RoundToInt(sh * s));
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int y0 = y * sh / h, y1 = Mathf.Max(y0 + 1, (y + 1) * sh / h);
                for (int x = 0; x < w; x++)
                {
                    int x0 = x * sw / w, x1 = Mathf.Max(x0 + 1, (x + 1) * sw / w);
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int yy = y0; yy < y1 && yy < sh; yy++)
                    for (int xx = x0; xx < x1 && xx < sw; xx++)
                    {
                        var c = src[yy * sw + xx];
                        r += c.r; g += c.g; b += c.b; n++;
                    }
                    n = Mathf.Max(1, n);
                    px[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
            }
            var photo = new Photo { width = w, height = h, pixels = px };
            FindShapes(photo);
            return photo;
        }

        static void FindShapes(Photo p)
        {
            int w = p.width, h = p.height, n = w * h;
            // Ink: clearly darker than the paper around it.
            var lum = new float[n];
            for (int i = 0; i < n; i++) lum[i] = 0.299f * p.pixels[i].r + 0.587f * p.pixels[i].g + 0.114f * p.pixels[i].b;
            var sum = new double[(w + 1) * (h + 1)];
            for (int y = 0; y < h; y++)
            {
                double row = 0;
                for (int x = 0; x < w; x++)
                {
                    row += lum[y * w + x];
                    sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + row;
                }
            }
            int rad = Mathf.Max(3, Mathf.Max(w, h) / 24);
            var ink = new bool[n];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int xa = Mathf.Max(0, x - rad), xb = Mathf.Min(w, x + rad + 1), ya = Mathf.Max(0, y - rad), yb = Mathf.Min(h, y + rad + 1);
                double box = sum[yb * (w + 1) + xb] - sum[ya * (w + 1) + xb] - sum[yb * (w + 1) + xa] + sum[ya * (w + 1) + xa];
                float mean = (float)(box / ((xb - xa) * (yb - ya)));
                ink[y * w + x] = lum[y * w + x] < mean * 0.86f - 4f;
            }
            // Close small gaps in the lines, then everything the paper can't reach from the photo's edge is a shape.
            ink = Grow(ink, w, h);
            ink = Grow(ink, w, h);
            var paper = new bool[n];
            var queue = new Queue<int>();
            for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
            for (int y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % w, y = i / w;
                if (x > 0) Seed(x - 1, y);
                if (x < w - 1) Seed(x + 1, y);
                if (y > 0) Seed(x, y - 1);
                if (y < h - 1) Seed(x, y + 1);
            }
            var solid = new bool[n];
            for (int i = 0; i < n; i++) solid[i] = !paper[i];
            solid = Shrink(solid, w, h); // give back one of the two pixels the lines grew by

            p.shape = new int[n];
            p.shapes = 0;
            for (int start = 0; start < n; start++)
            {
                if (!solid[start] || p.shape[start] != 0) continue;
                int id = ++p.shapes;
                p.shape[start] = id;
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    int x = i % w, y = i / w;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int j = ny * w + nx;
                        if (solid[j] && p.shape[j] == 0) { p.shape[j] = id; queue.Enqueue(j); }
                    }
                }
            }

            void Seed(int x, int y)
            {
                int i = y * w + x;
                if (paper[i] || ink[i]) return;
                paper[i] = true;
                queue.Enqueue(i);
            }
        }

        static bool[] Grow(bool[] m, int w, int h)
        {
            var o = new bool[m.Length];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool any = false;
                for (int dy = -1; dy <= 1 && !any; dy++)
                for (int dx = -1; dx <= 1 && !any; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    any = nx >= 0 && ny >= 0 && nx < w && ny < h && m[ny * w + nx];
                }
                o[y * w + x] = any;
            }
            return o;
        }

        static bool[] Shrink(bool[] m, int w, int h)
        {
            var o = new bool[m.Length];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool all = true;
                for (int dy = -1; dy <= 1 && all; dy++)
                for (int dx = -1; dx <= 1 && all; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    all = nx < 0 || ny < 0 || nx >= w || ny >= h || m[ny * w + nx];
                }
                o[y * w + x] = all && m[y * w + x];
            }
            return o;
        }

        /// <summary>The shape that lies along the guard → tip line (in photo pixels), or 0.</summary>
        public static int ShapeAlong(Photo p, Vector2 guard, Vector2 tip)
        {
            var d = tip - guard;
            float len = d.magnitude;
            if (len < 4f || p.shapes == 0) return 0;
            float reach = Mathf.Max(3f, len * 0.08f);
            var hits = new int[p.shapes + 1];
            for (int y = 0; y < p.height; y++)
            for (int x = 0; x < p.width; x++)
            {
                int id = p.shape[y * p.width + x];
                if (id == 0) continue;
                var q = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(q - guard, d) / (len * len));
                if ((guard + d * t - q).sqrMagnitude <= reach * reach) hits[id]++;
            }
            int best = 0;
            for (int id = 1; id <= p.shapes; id++) if (hits[id] > hits[best]) best = id;
            return hits[best] >= 4 ? best : 0;
        }

        static readonly int[] DX = { 1, 1, 0, -1, -1, -1, 0, 1 };
        static readonly int[] DY = { 0, 1, 1, 1, 0, -1, -1, -1 };

        /// <summary>The edge of one shape, in order round it (photo pixels).</summary>
        public static List<Vector2> Edge(Photo p, int id)
        {
            int w = p.width, h = p.height;
            bool In(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && p.shape[y * w + x] == id;
            int sx = -1, sy = -1;
            for (int y = 0; y < h && sx < 0; y++)
            for (int x = 0; x < w; x++)
                if (In(x, y)) { sx = x; sy = y; break; }
            var pts = new List<Vector2>();
            if (sx < 0) return pts;
            int cx = sx, cy = sy, back = 4, firstMove = -1;
            pts.Add(new Vector2(cx + 0.5f, cy + 0.5f));
            for (int step = 0; step < w * h * 4; step++)
            {
                int found = -1;
                for (int k = 1; k <= 8; k++)
                {
                    int d = (back + k) & 7;
                    if (In(cx + DX[d], cy + DY[d])) { found = d; break; }
                }
                if (found < 0) break;
                if (cx == sx && cy == sy)
                {
                    if (firstMove < 0) firstMove = found;
                    else if (found == firstMove) break;
                }
                int prev = (found + 7) & 7;
                int bx = cx + DX[prev], by = cy + DY[prev];
                cx += DX[found];
                cy += DY[found];
                for (int d = 0; d < 8; d++)
                    if (DX[d] == bx - cx && DY[d] == by - cy) { back = d; break; }
                if (cx != sx || cy != sy) pts.Add(new Vector2(cx + 0.5f, cy + 0.5f));
            }
            return pts;
        }

        /// <summary>
        /// Traces the drawn weapon: guard and tip are where the player clicked (photo pixels), length the blade's
        /// length in metres. Returns the blade outline (cut off at the guard) or null with the reason; edgePx is the
        /// shape's whole edge in photo pixels, to show what was found.
        /// </summary>
        public static List<Vector2> Trace(Photo p, Vector2 guard, Vector2 tip, float length, out string problem, out List<Vector2> edgePx)
        {
            problem = null;
            edgePx = null;
            int id = ShapeAlong(p, guard, tip);
            if (id == 0)
            {
                problem = "I couldn't find a drawing along that line. Click the guard, then the tip, on the drawing itself — dark lines on light paper work best.";
                return null;
            }
            edgePx = Edge(p, id);
            var d = tip - guard;
            float scale = length / d.magnitude;
            var along = d.normalized;
            var across = new Vector2(along.y, -along.x); // to the right of the blade when its tip points up
            var metres = new List<Vector2>(edgePx.Count);
            foreach (var q in edgePx)
            {
                var r = q - guard;
                metres.Add(new Vector2(Vector2.Dot(r, along) * scale, Mathf.Clamp(Vector2.Dot(r, across) * scale, -0.4f, 0.4f)));
            }
            // Cut a hair above the click, so the guard's own top line doesn't come along as a sliver.
            float cut = 6f * scale;
            var blade = ClipAtGuard(metres, cut);
            var outline = WeaponSketch.ToOutline(blade, false, out problem);
            if (outline == null)
                problem = blade.Count < 3
                    ? "Nothing of the drawing is above the guard you clicked — click where the blade starts, then its tip."
                    : "The traced shape came out tangled — try a clearer photo (flat, bright, dark lines) or click the guard and tip again.";
            return outline;
        }

        /// <summary>Cuts the shape at along = cut and moves it down to start at 0, keeping the blade side (Sutherland–Hodgman against one line).</summary>
        static List<Vector2> ClipAtGuard(List<Vector2> pts, float cut)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i] - new Vector2(cut, 0f);
                var b = pts[(i + 1) % pts.Count] - new Vector2(cut, 0f);
                bool ina = a.x >= 0f, inb = b.x >= 0f;
                if (ina) o.Add(a);
                if (ina != inb)
                {
                    float t = a.x / (a.x - b.x);
                    o.Add(new Vector2(0f, Mathf.Lerp(a.y, b.y, t)));
                }
            }
            return o;
        }

        /// <summary>A texture to show the photo with.</summary>
        public static Texture2D Texture(Photo p)
        {
            var tex = new Texture2D(p.width, p.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(p.pixels);
            tex.Apply();
            return tex;
        }
    }
}
