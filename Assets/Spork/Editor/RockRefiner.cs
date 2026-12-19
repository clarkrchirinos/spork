using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Turns a rough rock drawing (grey rock, darker craters, light-blue crystals) into the clean picture the game
    /// uses: the same shapes and colours, with smooth edges and a dark outline, shaded craters, and each crystal
    /// redrawn as a sharp shard (a light face and a dark face, a bright ridge, a dark edge and a soft glow), pointing
    /// away from the middle of the rock.
    public static class RockRefiner
    {
        const string Dir = "Assets/Spork/Art/Cutscene";

        [MenuItem("Spork/Refine Asteroid Art")]
        public static void RefineAll()
        {
            Refine(Dir + "/AsteroidRough.png", Dir + "/Asteroid.png");
            for (int i = 1; i <= 3; i++) Refine(Dir + "/PieceRough" + i + ".png", Dir + "/Piece" + i + ".png");
            MakeCracks();
            AssetDatabase.Refresh();
            Debug.Log("[Spork] asteroid art refined PASSED");
        }

        // Colours (the drawing's own: neutral grey rock, darker craters, light blue crystals).
        static readonly Color Rock = new Color(0.5f, 0.5f, 0.53f), RockEdge = new Color(0.2f, 0.2f, 0.23f);
        static readonly Color Crater = new Color(0.36f, 0.36f, 0.39f), CraterDeep = new Color(0.27f, 0.27f, 0.3f), CraterLip = new Color(0.62f, 0.62f, 0.65f);
        static readonly Color CrystalLight = new Color(0.78f, 1f, 1f), CrystalDark = new Color(0.3f, 0.78f, 0.92f), CrystalTip = new Color(0.92f, 1f, 1f);
        static readonly Color CrystalEdge = new Color(0.07f, 0.3f, 0.42f), Glow = new Color(0.55f, 0.95f, 1f);

        enum Kind : byte { None, Rock, Crater, Crystal }

        public static bool Refine(string roughPath, string outPath)
        {
            if (!File.Exists(roughPath)) return false;
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(roughPath));
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            Object.DestroyImmediate(src);

            // 1. Sort the drawing's pixels into rock, crater and crystal.
            var kind = new Kind[w * h];
            bool any = false;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                // See-through, or the white paper round the drawing: nothing there.
                if (c.a < 0.5f || (c.r > 0.86f && c.g > 0.86f && c.b > 0.86f)) continue;
                any = true;
                if (c.b > c.r + 0.2f && c.g > c.r + 0.15f) kind[i] = Kind.Crystal;
                else kind[i] = (c.r + c.g + c.b) / 3f < 0.44f ? Kind.Crater : Kind.Rock;
            }
            if (!any) return false;

            // 2. Smooth masks: the rock's outline (rock and craters together) and the craters, blurred to lose jaggies.
            // Crystals set into the rock leave holes in it: fill those (anything the outside can't reach is rock).
            var solid = Mask(kind, k => k == Kind.Rock || k == Kind.Crater);
            var reach = new bool[w * h];
            var todo = new Stack<int>();
            for (int x = 0; x < w; x++) { todo.Push(x); todo.Push((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { todo.Push(y * w); todo.Push(y * w + w - 1); }
            while (todo.Count > 0)
            {
                int i = todo.Pop();
                if (reach[i] || solid[i] > 0f) continue;
                reach[i] = true;
                int x = i % w, y = i / w;
                if (x > 0) todo.Push(i - 1);
                if (x < w - 1) todo.Push(i + 1);
                if (y > 0) todo.Push(i - w);
                if (y < h - 1) todo.Push(i + w);
            }
            for (int i = 0; i < solid.Length; i++) if (!reach[i]) solid[i] = 1f;
            var rockMask = Blur(solid, w, h, 3);
            var craterMask = Blur(Mask(kind, k => k == Kind.Crater), w, h, 2);
            // A very soft copy of the rock, for its round shading (light from the top left).
            var soft = Blur(rockMask, w, h, 22);
            var inside = Inset(rockMask, w, h, 6);

            // The middle of the rock: crystals point away from it.
            Vector2 mid = Vector2.zero;
            float n = 0f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (rockMask[y * w + x] > 0.5f) { mid += new Vector2(x, y); n++; }
            mid = n > 0 ? mid / n : new Vector2(w * 0.5f, h * 0.5f);

            var outC = new Color[w * h];
            var rng = new System.Random(roughPath.Length * 31 + w);
            float[] grain = new float[w * h];
            for (int i = 0; i < grain.Length; i++) grain[i] = (float)rng.NextDouble();
            grain = Blur(grain, w, h, 1);

            // 3. The rock: fill, round shading, grain, dark outline.
            var light = new Vector2(-0.7f, 0.7f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.65f, rockMask[i]));
                    if (a <= 0f) continue;
                    var g = new Vector2(At(soft, w, h, x + 3, y) - At(soft, w, h, x - 3, y), At(soft, w, h, x, y + 3) - At(soft, w, h, x, y - 3));
                    // The soft mask rises inward, so its slope points inward: the edge facing the light is the one whose inward points away.
                    float facing = Vector2.Dot(-g.normalized, light) * Mathf.Clamp01(g.magnitude * 6f);
                    float shade = 1f + 0.16f * facing + (grain[i] - 0.5f) * 0.12f;
                    var col = Rock * shade;
                    // Craters: deeper toward the light side (its wall is in shadow), a bright lip on the far side.
                    float cm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.65f, craterMask[i]));
                    if (cm > 0f)
                    {
                        float towardLight = At(craterMask, w, h, x - 6, y + 6), away = At(craterMask, w, h, x + 5, y - 5);
                        var cc = Color.Lerp(Crater, CraterDeep, Mathf.Clamp01((1f - towardLight) * 1.6f));
                        col = Color.Lerp(col, cc, cm);
                        float lip = cm * Mathf.Clamp01((1f - away) * 1.5f);
                        col = Color.Lerp(col, CraterLip, lip * 0.55f);
                        float ring = cm * (1f - cm) * 4f;
                        col = Color.Lerp(col, RockEdge * 1.4f, ring * 0.5f);
                    }
                    float edge = 1f - inside[i];
                    col = Color.Lerp(col, RockEdge, Mathf.SmoothStep(0f, 1f, edge));
                    col.a = a;
                    outC[i] = col;
                }

            // 4. The crystals: each light-blue patch becomes a sharp shard (or two, if the patch is wide).
            var shards = new List<(Vector2 c, Vector2 axis, float len, float wid)>();
            foreach (var blob in Blobs(kind, w, h, Kind.Crystal))
            {
                if (blob.Count < 25) continue;
                Vector2 c = Vector2.zero;
                foreach (var p in blob) c += p;
                c /= blob.Count;
                float sxx = 0, syy = 0, sxy = 0;
                foreach (var p in blob) { var d = p - c; sxx += d.x * d.x; syy += d.y * d.y; sxy += d.x * d.y; }
                float ang = 0.5f * Mathf.Atan2(2f * sxy, sxx - syy);
                var axis = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var across = new Vector2(-axis.y, axis.x);
                float lo = 1e9f, hi = -1e9f, wl = 1e9f, wh = -1e9f;
                foreach (var p in blob)
                {
                    float u = Vector2.Dot(p - c, axis), v = Vector2.Dot(p - c, across);
                    lo = Mathf.Min(lo, u); hi = Mathf.Max(hi, u); wl = Mathf.Min(wl, v); wh = Mathf.Max(wh, v);
                }
                float len = (hi - lo) * 1.2f + 4f, wid = (wh - wl) * 0.95f + 2f;
                // Point away from the middle of the rock.
                if (Vector2.Dot(axis, c - mid) < 0f) axis = -axis;
                if (wid > len * 0.62f)
                {
                    // A wide patch: a pair of shards, splayed a little.
                    var a1 = Rotate(axis, 18f);
                    var a2 = Rotate(axis, -22f);
                    shards.Add((c + across * wid * 0.22f, a1, len * 1.05f, wid * 0.5f));
                    shards.Add((c - across * wid * 0.24f - axis * len * 0.08f, a2, len * 0.8f, wid * 0.44f));
                }
                else shards.Add((c, axis, len, Mathf.Min(wid, len * 0.55f)));
            }
            // Glows first (under every shard), then the shards.
            foreach (var s in shards) Shard(outC, w, h, s.c, s.axis, s.len, s.wid, true);
            foreach (var s in shards) Shard(outC, w, h, s.c, s.axis, s.len, s.wid, false);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(outC);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log($"[Spork] refined {Path.GetFileName(roughPath)} -> {Path.GetFileName(outPath)}: {shards.Count} crystal shards");
            return true;
        }


        public const string CracksPath = Dir + "/Cracks.png";

        /// The glowing cracks that show before the rock breaks: lines along every seam where two pieces meet inside
        /// the asteroid (and round any gap between them), so the rock splits exactly where it cracked.
        public static bool MakeCracks()
        {
            var rock = Load(Dir + "/Asteroid.png", out int w, out int h);
            if (rock == null) return false;
            var pieces = new Color[3][];
            for (int i = 0; i < 3; i++)
            {
                pieces[i] = Load(Dir + "/Piece" + (i + 1) + ".png", out int pw, out int ph);
                if (pieces[i] == null || pw != w || ph != h) return false;
            }
            // Which piece each spot belongs to (-1: none).
            var label = new int[w * h];
            for (int p = 0; p < label.Length; p++)
            {
                int best = -1;
                float top = 0.5f;
                for (int i = 0; i < 3; i++) if (pieces[i][p].a > top) { top = pieces[i][p].a; best = i; }
                label[p] = best;
            }
            // Spots of rock no piece covers go to the nearest piece, so every seam is one clean line.
            var queue = new Queue<int>();
            for (int p = 0; p < label.Length; p++) if (label[p] >= 0) queue.Enqueue(p);
            while (queue.Count > 0)
            {
                int p = queue.Dequeue(), x = p % w, y = p / w;
                void Spread(int q) { if (label[q] < 0 && rock[q].a >= 0.5f) { label[q] = label[p]; queue.Enqueue(q); } }
                if (x > 0) Spread(p - 1);
                if (x < w - 1) Spread(p + 1);
                if (y > 0) Spread(p - w);
                if (y < h - 1) Spread(p + w);
            }
            var seam = new float[w * h];
            const int R = 2;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int p = y * w + x;
                    if (rock[p].a < 0.5f) continue;
                    bool split = false;
                    for (int dy = -R; dy <= R && !split; dy++)
                        for (int dx = -R; dx <= R && !split; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            int q = ny * w + nx;
                            if (rock[q].a < 0.5f) continue;
                            split = label[q] != label[p];
                        }
                    if (split) seam[p] = 1f;
                }
            var core = Blur(seam, w, h, 1);
            var halo = Blur(seam, w, h, 5);
            var outC = new Color[w * h];
            for (int p = 0; p < outC.Length; p++)
            {
                float a = Mathf.Clamp01(core[p] * 1.8f) + Mathf.Clamp01(halo[p] * 2.2f) * 0.45f;
                outC[p] = new Color(1f, 1f, 1f, Mathf.Clamp01(a) * Mathf.Clamp01(rock[p].a * 2f - 0.5f));
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(outC);
            tex.Apply();
            File.WriteAllBytes(CracksPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            int count = 0;
            foreach (var s in seam) if (s > 0f) count++;
            Debug.Log($"[Spork] cracks made from the piece seams: {count} pixels of seam");
            return true;
        }

        static Color[] Load(string path, out int w, out int h)
        {
            w = h = 0;
            if (!File.Exists(path)) return null;
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(path));
            w = t.width;
            h = t.height;
            var px = t.GetPixels();
            Object.DestroyImmediate(t);
            return px;
        }
        /// The middle of a picture's solid part, from -0.5 to 0.5 across the square (for the pieces' flight out).
        public static Vector2 Centre(string path)
        {
            if (!File.Exists(path)) return Vector2.zero;
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(path));
            var px = t.GetPixels();
            int w = t.width, h = t.height;
            Object.DestroyImmediate(t);
            Vector2 s = Vector2.zero;
            float n = 0f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = px[y * w + x].a;
                    s += new Vector2((x + 0.5f) / w - 0.5f, (y + 0.5f) / h - 0.5f) * a;
                    n += a;
                }
            return n > 0f ? s / n : Vector2.zero;
        }

        /// One crystal shard: a long six-sided shape, pointed at the tip, with a light face, a dark face and a
        /// brighter tip, a white ridge down the middle and a dark edge. With glow set, only its soft glow.
        static void Shard(Color[] outC, int w, int h, Vector2 c, Vector2 axis, float len, float wid, bool glow)
        {
            var across = new Vector2(-axis.y, axis.x);
            float L = len * 0.5f, W = wid * 0.5f, pad = glow ? 12f : 2f;
            float r = Mathf.Max(L, W) + pad;
            int x0 = Mathf.Max(0, (int)(c.x - r)), x1 = Mathf.Min(w - 1, (int)(c.x + r));
            int y0 = Mathf.Max(0, (int)(c.y - r)), y1 = Mathf.Min(h - 1, (int)(c.y + r));
            // The light comes from the top left: the face on that side is the light one.
            bool leftLit = Vector2.Dot(across, new Vector2(-0.7f, 0.7f)) > 0f;
            float shoulder = 0.3f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var d = new Vector2(x + 0.5f, y + 0.5f) - c;
                    float u = Vector2.Dot(d, axis) / L, v = Vector2.Dot(d, across);
                    // Half-width along the shard: widest at the shoulder, to a point at the tip, a bit narrower at the base.
                    float hw = u > shoulder ? W * Mathf.Clamp01((1f - u) / (1f - shoulder)) : W * Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(-1f, shoulder, u));
                    if (u < -1f) hw = 0f;
                    float sideDist = hw - Mathf.Abs(v);
                    // Distance to the edge (in pixels, roughly): the slanted tip edges count by their slope.
                    float tipSlope = W / (L * (1f - shoulder));
                    if (u > shoulder) sideDist /= Mathf.Sqrt(1f + tipSlope * tipSlope);
                    float dist = Mathf.Min(sideDist, (u + 1f) * L);
                    // Past the point: the distance to the point itself.
                    if (u > 1f) dist = -Mathf.Sqrt(((u - 1f) * L) * ((u - 1f) * L) + v * v);
                    int i = y * w + x;
                    if (glow)
                    {
                        if (dist > 0f || dist < -pad) continue;
                        float ga = 0.45f * Mathf.Pow(1f - (-dist / pad), 2f);
                        outC[i] = Over(outC[i], new Color(Glow.r, Glow.g, Glow.b, ga));
                        continue;
                    }
                    float a = Mathf.Clamp01(dist + 0.5f);
                    if (a <= 0f) continue;
                    bool lit = (v > 0f) == leftLit;
                    var col = lit ? CrystalLight : CrystalDark;
                    // The tip: a brighter cap on the lit side, a darker one on the other.
                    if (u > shoulder + 0.1f) col = lit ? CrystalTip : Color.Lerp(CrystalDark, CrystalLight, 0.25f);
                    // A soft white ridge down the middle, and a thin line at the shoulder.
                    float ridge = Mathf.Clamp01(1f - Mathf.Abs(v) / 1.4f);
                    col = Color.Lerp(col, Color.white, ridge * 0.85f);
                    float shoulderLine = Mathf.Clamp01(1f - Mathf.Abs((u - shoulder - 0.1f) * L) / 1.1f);
                    col = Color.Lerp(col, CrystalEdge, shoulderLine * 0.35f);
                    // The dark edge.
                    col = Color.Lerp(col, CrystalEdge, Mathf.Clamp01(2.6f - dist) * 0.9f);
                    col.a = a;
                    outC[i] = Over(outC[i], col);
                }
        }

        static Color Over(Color under, Color top)
        {
            float a = top.a + under.a * (1f - top.a);
            if (a <= 1e-5f) return new Color(0f, 0f, 0f, 0f);
            var c = (top * top.a + under * under.a * (1f - top.a)) / a;
            c.a = a;
            return c;
        }

        static Vector2 Rotate(Vector2 v, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static float At(float[] m, int w, int h, int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0f : m[y * w + x];

        static float[] Mask(Kind[] k, System.Func<Kind, bool> f)
        {
            var m = new float[k.Length];
            for (int i = 0; i < k.Length; i++) m[i] = f(k[i]) ? 1f : 0f;
            return m;
        }

        /// A box blur, twice (close to a soft round blur).
        static float[] Blur(float[] m, int w, int h, int r)
        {
            var a = BoxH(m, w, h, r);
            a = BoxV(a, w, h, r);
            a = BoxH(a, w, h, r);
            return BoxV(a, w, h, r);
        }

        static float[] BoxH(float[] m, int w, int h, int r)
        {
            var o = new float[m.Length];
            for (int y = 0; y < h; y++)
            {
                float s = 0f;
                for (int x = -r; x <= r; x++) s += At(m, w, h, x, y);
                for (int x = 0; x < w; x++)
                {
                    o[y * w + x] = s / (2 * r + 1);
                    s += At(m, w, h, x + r + 1, y) - At(m, w, h, x - r, y);
                }
            }
            return o;
        }

        static float[] BoxV(float[] m, int w, int h, int r)
        {
            var o = new float[m.Length];
            for (int x = 0; x < w; x++)
            {
                float s = 0f;
                for (int y = -r; y <= r; y++) s += At(m, w, h, x, y);
                for (int y = 0; y < h; y++)
                {
                    o[y * w + x] = s / (2 * r + 1);
                    s += At(m, w, h, x, y + r + 1) - At(m, w, h, x, y - r);
                }
            }
            return o;
        }

        /// How far inside the shape each pixel is, as 0 (on the edge) to 1 (at least px pixels in).
        static float[] Inset(float[] mask, int w, int h, int px)
        {
            var dist = new float[w * h];
            const float Far = 1e6f;
            for (int i = 0; i < dist.Length; i++) dist[i] = mask[i] > 0.5f ? Far : 0f;
            // Two passes of a simple distance sweep (good enough for an outline).
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (dist[i] == 0f) continue;
                    float d = dist[i];
                    if (x > 0) d = Mathf.Min(d, dist[i - 1] + 1f);
                    if (y > 0) d = Mathf.Min(d, dist[i - w] + 1f);
                    if (x > 0 && y > 0) d = Mathf.Min(d, dist[i - w - 1] + 1.414f);
                    if (x < w - 1 && y > 0) d = Mathf.Min(d, dist[i - w + 1] + 1.414f);
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1) d = Mathf.Min(d, 1f);
                    dist[i] = d;
                }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    if (dist[i] == 0f) continue;
                    float d = dist[i];
                    if (x < w - 1) d = Mathf.Min(d, dist[i + 1] + 1f);
                    if (y < h - 1) d = Mathf.Min(d, dist[i + w] + 1f);
                    if (x < w - 1 && y < h - 1) d = Mathf.Min(d, dist[i + w + 1] + 1.414f);
                    if (x > 0 && y < h - 1) d = Mathf.Min(d, dist[i + w - 1] + 1.414f);
                    dist[i] = d;
                }
            var o = new float[w * h];
            for (int i = 0; i < o.Length; i++) o[i] = Mathf.Clamp01((dist[i] - 1f) / px);
            return o;
        }

        /// The separate patches of one kind of pixel (4-way connected).
        static List<List<Vector2>> Blobs(Kind[] kind, int w, int h, Kind want)
        {
            var seen = new bool[w * h];
            var blobs = new List<List<Vector2>>();
            var stack = new Stack<int>();
            for (int s = 0; s < kind.Length; s++)
            {
                if (seen[s] || kind[s] != want) continue;
                var blob = new List<Vector2>();
                stack.Push(s);
                seen[s] = true;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    int x = i % w, y = i / w;
                    blob.Add(new Vector2(x + 0.5f, y + 0.5f));
                    void Try(int nx, int ny)
                    {
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) return;
                        int j = ny * w + nx;
                        if (seen[j] || kind[j] != want) return;
                        seen[j] = true;
                        stack.Push(j);
                    }
                    Try(x + 1, y); Try(x - 1, y); Try(x, y + 1); Try(x, y - 1);
                }
                blobs.Add(blob);
            }
            return blobs;
        }
    }
}
