using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Fish
{
    /// Marks a part's model so the editor can tell which part was clicked.
    public class FishPartHit : MonoBehaviour
    {
        public int uid;
    }

    /// The 3D body of a fish: round rings lofted along its spine (head at +Z), with its parts stuck on the surface.
    /// Swimming sends a wave down the body from head to tail; the parts ride along with it.
    public class FishBody : MonoBehaviour
    {
        public FishDesign design;
        /// 0 = drifting, 1 = swimming hard.
        public float swim;
        public bool wiggle = true;
        /// The swimming wave's phase. Advanced by Tick.
        public float beat;

        public const float WaveSway = 0.16f, WaveLength = 2.4f, BeatRest = 2.2f, BeatSwim = 7f;

        MeshFilter skinFilter;
        MeshRenderer skin;
        Mesh mesh;
        Vector3[] baseVerts, liveVerts;
        /// How far along the spine each corner of the skin is.
        float[] restZ;
        float headZ, tailZ;
        readonly List<(Transform t, FishPartVisual v, FishPart p, Vector3 pos, Quaternion rot)> parts = new List<(Transform, FishPartVisual, FishPart, Vector3, Quaternion)>();

        public float HeadZ => headZ;
        public float TailZ => tailZ;
        public float Length => headZ - tailZ;
        /// The fattest half-width and half-height of the body.
        public float MaxWidth { get; private set; }
        public float MaxHeight { get; private set; }
        /// A rough radius for bumping into things.
        public float Radius => Mathf.Max(Length * 0.42f, Mathf.Max(MaxWidth, MaxHeight));
        public Renderer Skin => skin;

        /// A land creature wearing this body: drawn with its skin material, rounder, and coloured for the pattern.
        public Material landSkin;
        bool Land => landSkin != null;

        int Sides => Land ? (design.bodyTexture switch { BodyTexture.Polygon => 9, BodyTexture.MorePolygon => 6, _ => 24 }) : design.bodyTexture switch { BodyTexture.Smooth => 20, BodyTexture.Polygon => 8, BodyTexture.MorePolygon => 6, _ => 16 };
        int Steps => Land ? (design.bodyTexture switch { BodyTexture.Polygon => 2, BodyTexture.MorePolygon => 1, _ => 6 }) : design.bodyTexture switch { BodyTexture.Smooth => 5, BodyTexture.Polygon => 2, BodyTexture.MorePolygon => 1, _ => 4 };

        /// Where section i sits along the spine (z).
        public float SectionZ(int i) => ((design.sections.Count - 1) * 0.5f - i) * FishDesign.Gap;

        public void Build(FishDesign d)
        {
            design = d;
            for (int i = transform.childCount - 1; i >= 0; i--) CellAssets.Kill(transform.GetChild(i).gameObject);
            parts.Clear();
            var go = new GameObject("skin");
            go.transform.SetParent(transform, false);
            skinFilter = go.AddComponent<MeshFilter>();
            skin = go.AddComponent<MeshRenderer>();
            skin.sharedMaterial = Land ? landSkin : FishSkins.Of(design.bodyColor, design.bodyTexture);
            go.AddComponent<FishPartHit>().uid = 0;
            BuildSkin();
            foreach (var p in d.parts) AddPart(p);
            // Meat eaters frown, and both eyes blink together.
            float frown = 0f, blink = Random.value * 10f;
            foreach (var p in d.parts) if (FishPartCatalog.Get(p.id)?.diet == Diet.Carnivore) frown = 1f;
            foreach (var e in parts)
                if (e.v != null && e.v.cellPart != null && e.v.cellPart.eye != null) { e.v.cellPart.eye.frown = frown; e.v.cellPart.eye.phase = blink; e.v.cellPart.eye.Animate(0f, null); }
            ApplyColor();
            Animate(0f);
        }

        public void ApplyColor()
        {
            if (skin == null) return;
            if (Land) { skin.sharedMaterial = landSkin; return; }
            skin.sharedMaterial = FishSkins.Of(design.bodyColor, design.bodyTexture);
        }

        /// Half-width and half-height at a point along the spine, smoothly through the sections (and rounding off at the ends).
        public Vector2 RadiiAt(float z)
        {
            var s = design.sections;
            int n = s.Count;
            float z0 = SectionZ(0), zn = SectionZ(n - 1);
            if (z >= z0 || (Land && z <= zn))
            {
                // Round ends that carry on the body's own slope, so there is no ridge where they start.
                bool head = z >= z0;
                var a = head ? s[0] : s[n - 1];
                var b = head ? s[1] : s[n - 2];
                float len = head ? headZ - z0 : zn - tailZ;
                float k = Mathf.Clamp01((head ? z - z0 : zn - z) / Mathf.Max(0.001f, len));
                float go = len * k * 0.5f / FishDesign.Gap, f = Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
                float R(float at, float before) => Mathf.Max(at * 0.35f, at + (at - before) * go) * f;
                return new Vector2(Mathf.Max(0.004f, R(a.width, b.width)), Mathf.Max(0.004f, R(a.height, b.height)));
            }
            if (z <= zn)
            {
                // The tail: a narrow wrist behind the last section.
                float k = Mathf.Clamp01((zn - z) / Mathf.Max(0.001f, zn - tailZ));
                float end = k > 0.95f ? Mathf.Sqrt(Mathf.Max(0f, 1f - (k - 0.95f) / 0.05f)) : 1f, len = (zn - tailZ) / FishDesign.Gap;
                // It carries on at the body's own slope, so there is no ridge, and levels out at the wrist.
                float Wrist(float at, float before)
                {
                    float slope = Mathf.Min(0f, at - before) * len, k2 = k * k, k3 = k2 * k;
                    return Mathf.Max(at * 0.02f, ((2f * k3 - 3f * k2 + 1f) * at + (k3 - 2f * k2 + k) * slope + (3f * k2 - 2f * k3) * at * 0.27f) * end);
                }
                return new Vector2(Wrist(s[n - 1].width, s[n - 2].width), Wrist(s[n - 1].height, s[n - 2].height));
            }
            float u = (z0 - z) / FishDesign.Gap;
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, n - 2);
            float tt = u - i;
            SpineSection P(int j) => s[Mathf.Clamp(j, 0, n - 1)];
            float CR(float a, float b, float c, float d) => 0.5f * (2f * b + (c - a) * tt + (2f * a - 5f * b + 4f * c - d) * tt * tt + (3f * b - a - 3f * c + d) * tt * tt * tt);
            float w = CR(P(i - 1).width, P(i).width, P(i + 1).width, P(i + 2).width);
            float h = CR(P(i - 1).height, P(i).height, P(i + 1).height, P(i + 2).height);
            return new Vector2(Mathf.Max(0.05f, w), Mathf.Max(0.05f, h));
        }

        // ---------- The bent spine (creatures only) ----------

        // The body is made straight, and every point of it is then moved onto the curve through the sections, each ring square
        // to the curve. "Straight" points have z along the spine and y up from its middle; bent ones are as you see them.

        /// The sections' middles (x is up, y is forward), with one more past each end so the curve runs on.
        Vector2[] spine;
        bool bent;
        /// Points along the curve from nose to tail, for finding the way back.
        float[] curveZ;
        Vector2[] curveAt, curveDir;
        /// The head turns a bit back to straight ahead at the end of a bent neck.
        const float LookAhead = 0.4f;

        void BuildCurve()
        {
            bent = false;
            if (!Land) return;
            var s = design.sections;
            int n = s.Count;
            spine = new Vector2[n + 2];
            for (int i = 0; i < n; i++)
            {
                spine[i + 1] = new Vector2(s[i].rise, SectionZ(i) + s[i].shift);
                bent |= s[i].rise != 0f || s[i].shift != 0f;
            }
            var neck = spine[1] - spine[2];
            var face = (neck.normalized + new Vector2(0f, LookAhead)).normalized;
            spine[0] = spine[2] + face * (2f * Mathf.Max(0.05f, neck.magnitude));
            spine[n + 1] = 2f * spine[n] - spine[n - 1];
            int count = (n + 1) * 8 + 1;
            curveZ = new float[count];
            curveAt = new Vector2[count];
            curveDir = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                curveZ[i] = Mathf.Lerp(headZ, tailZ, i / (count - 1f));
                Curve(curveZ[i], out curveAt[i], out curveDir[i]);
            }
        }

        /// The middle of the body at a point along the spine, and the way to the head there (x is up, y is forward).
        void Curve(float z, out Vector2 at, out Vector2 dir)
        {
            if (!bent) { at = new Vector2(0f, z); dir = new Vector2(0f, 1f); return; }
            int n = spine.Length - 2;
            float u = (SectionZ(0) - z) / FishDesign.Gap;
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, n - 2);
            float t = Mathf.Clamp01(u - i);
            Vector2 a = spine[i], b = spine[i + 1], c = spine[i + 2], d = spine[i + 3];
            Vector2 k1 = c - a, k2 = 2f * a - 5f * b + 4f * c - d, k3 = 3f * b - a - 3f * c + d;
            at = 0.5f * (2f * b + k1 * t + k2 * t * t + k3 * t * t * t);
            dir = -(k1 + 2f * k2 * t + 3f * k3 * t * t);
            if (dir.sqrMagnitude < 1e-6f) dir = b - c;
            dir.Normalize();
            // Past the first and the last section it goes straight on.
            if (u < 0f) at -= dir * u * FishDesign.Gap;
            else if (u > n - 1) at -= dir * (u - (n - 1)) * FishDesign.Gap;
        }

        /// From the straight body to the body as bent.
        public Vector3 Bend(Vector3 p)
        {
            if (!bent) return p;
            Curve(p.z, out var at, out var dir);
            return new Vector3(p.x, at.x + dir.y * p.y, at.y - dir.x * p.y);
        }

        /// How the body is turned at a point along the spine.
        public Quaternion Turn(float z)
        {
            if (!bent) return Quaternion.identity;
            Curve(z, out _, out var dir);
            return Quaternion.LookRotation(new Vector3(0f, dir.x, dir.y), new Vector3(0f, dir.y, -dir.x));
        }

        /// The other way: where a point would be on the straight body. (Where a bent body lies against itself, the bit that the
        /// point is deepest in.)
        public Vector3 Straighten(Vector3 p)
        {
            if (!bent) return p;
            var q = new Vector2(p.y, p.z);
            var best = p;
            float least = float.MaxValue;
            void Try(Vector3 s) { float k = Depth(s); if (k < least) { least = k; best = s; } }
            Vector3 On(float z, Vector2 at, Vector2 dir) => new Vector3(p.x, (q.x - at.x) * dir.y - (q.y - at.y) * dir.x, z);
            // It is beside the spine somewhere between these two points (inside a bend it can be so in several places).
            void Between(float z0, float s0, float z1, float s1)
            {
                for (int k = 0; k < 4; k++)
                {
                    float z = Mathf.Lerp(z0, z1, Mathf.Clamp(s0 / (s0 - s1), 0.05f, 0.95f));
                    Curve(z, out var at, out var dir);
                    float side = Vector2.Dot(q - at, dir);
                    if (k == 3 || Mathf.Abs(side) < 1e-4f) { Try(On(z, at, dir)); return; }
                    if (side <= 0f == s0 <= 0f) { z0 = z; s0 = side; } else { z1 = z; s1 = side; }
                }
            }
            int last = curveZ.Length - 1;
            float before = Vector2.Dot(q - curveAt[0], curveDir[0]);
            if (before > 0f) Try(On(headZ + before, curveAt[0], curveDir[0]));
            for (int i = 1; i <= last; i++)
            {
                float now = Vector2.Dot(q - curveAt[i], curveDir[i]);
                if (before <= 0f != now <= 0f) Between(curveZ[i - 1], before, curveZ[i], now);
                else if (Mathf.Abs(before) < 0.04f && Mathf.Abs(now) < 0.04f)
                {
                    // Deep in a tight fold it can be beside the spine for just a moment between two points: a closer look.
                    float z0 = curveZ[i - 1], s0 = before;
                    for (int k = 1; k <= 6; k++)
                    {
                        float z1 = Mathf.Lerp(curveZ[i - 1], curveZ[i], k / 6f);
                        Curve(z1, out var at, out var dir);
                        float s1 = Vector2.Dot(q - at, dir);
                        if (s0 <= 0f != s1 <= 0f) Between(z0, s0, z1, s1);
                        else if (Mathf.Abs(s1) < 0.003f) Try(On(z1, at, dir));
                        z0 = z1;
                        s0 = s1;
                    }
                }
                before = now;
            }
            if (before <= 0f) Try(On(tailZ + before, curveAt[last], curveDir[last]));
            return best;
        }

        /// How deep in the skin a point of the straight body is (below 0 inside, 0 on the skin, above 0 outside).
        public float Depth(Vector3 p)
        {
            float z = Mathf.Clamp(p.z, tailZ, headZ);
            var r = RadiiAt(z);
            float y = p.y < 0f ? p.y / 0.88f : p.y;
            float ex = p.x / Mathf.Max(0.02f, r.x), ey = y / Mathf.Max(0.02f, r.y);
            float k = ex * ex + ey * ey - 1f;
            // Past either end counts as outside.
            if (p.z > headZ) k += (p.z - headZ) * 20f;
            if (p.z < tailZ) k += (tailZ - p.z) * 20f;
            return k;
        }

        /// How far the middle of the body is raised at a point along the spine (0 for fish).
        public float RiseAt(float z)
        {
            if (!bent) return 0f;
            Curve(z, out var at, out _);
            return at.x;
        }

        /// Where the skin really reaches, bent as it is.
        public Bounds Extent { get; private set; }

        /// Each body has its own skin shape: it goes when the body does (fish come and go all the time).
        void OnDestroy()
        {
            if (mesh != null) CellAssets.Kill(mesh);
        }

        void BuildSkin()
        {
            var s = design.sections;
            int n = s.Count;
            headZ = SectionZ(0) + Mathf.Max(s[0].width, s[0].height) * 0.95f;
            tailZ = SectionZ(n - 1) - Mathf.Max(0.22f, s[n - 1].height * 0.9f);
            if (Land) tailZ = SectionZ(n - 1) - Mathf.Max(0.2f, Mathf.Max(s[n - 1].width, s[n - 1].height) * 1.1f);
            MaxWidth = 0f;
            MaxHeight = 0f;
            foreach (var sec in s) { MaxWidth = Mathf.Max(MaxWidth, sec.width); MaxHeight = Mathf.Max(MaxHeight, sec.height); }

            BuildCurve();

            // Rings: a few on the head cap, Steps between each pair of sections, a few on the tail.
            var zs = new List<float>();
            int capRings = Mathf.Max(2, Steps);
            for (int k = 0; k < capRings; k++)
            {
                float a = k / (float)capRings;
                zs.Add(Mathf.Lerp(SectionZ(0), headZ, Mathf.Sin((1f - a) * Mathf.PI * 0.5f)));
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < Steps; k++)
                    zs.Add(Mathf.Lerp(SectionZ(i), SectionZ(i + 1), k / (float)Steps));
            for (int k = 0; k < capRings; k++) zs.Add(Mathf.Lerp(SectionZ(n - 1), tailZ, Land ? Mathf.Sin(k / (float)capRings * Mathf.PI * 0.5f) : k / (float)capRings * 0.97f));
            // Strip any ring right on the head point (the head tip is added as a single point).
            zs.RemoveAll(z => z >= headZ - 0.001f);
            int sides = Sides;
            var rings = new List<Vector3[]>();
            foreach (float z in zs)
            {
                var r = RadiiAt(z);
                var ring = new Vector3[sides];
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides;
                    // A slightly flatter belly than back, like a fish.
                    float y = Mathf.Cos(a) * r.y;
                    if (y < 0f) y *= 0.88f;
                    ring[j] = new Vector3(Mathf.Sin(a) * r.x, y, z);
                }
                rings.Add(ring);
            }
            var tip = new Vector3(0f, Land ? 0f : s[0].height * 0.05f, headZ);
            var end = new Vector3(0f, 0f, tailZ);

            bool smooth = design.bodyTexture == BodyTexture.Smooth || design.bodyTexture == BodyTexture.Normal;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i0 = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            }
            // Winding: faces point outward. Rings run from the head (first) to the tail.
            if (!smooth)
            {
                for (int j = 0; j < sides; j++) Tri(tip, rings[0][j], rings[0][(j + 1) % sides]);
                for (int r = 0; r < rings.Count - 1; r++)
                    for (int j = 0; j < sides; j++)
                    {
                        int j1 = (j + 1) % sides;
                        Tri(rings[r][j], rings[r + 1][j], rings[r + 1][j1]);
                        Tri(rings[r][j], rings[r + 1][j1], rings[r][j1]);
                    }
                var last = rings[rings.Count - 1];
                for (int j = 0; j < sides; j++) Tri(end, last[(j + 1) % sides], last[j]);
            }
            else
            {
                // Shared vertices so the skin is shaded smoothly.
                verts.Add(tip);
                foreach (var ring in rings) verts.AddRange(ring);
                verts.Add(end);
                int R(int r, int j) => 1 + r * sides + (j % sides);
                for (int j = 0; j < sides; j++) { tris.Add(0); tris.Add(R(0, j)); tris.Add(R(0, j + 1)); }
                for (int r = 0; r < rings.Count - 1; r++)
                    for (int j = 0; j < sides; j++)
                    {
                        tris.Add(R(r, j)); tris.Add(R(r + 1, j)); tris.Add(R(r + 1, j + 1));
                        tris.Add(R(r, j)); tris.Add(R(r + 1, j + 1)); tris.Add(R(r, j + 1));
                    }
                int e = verts.Count - 1, lr = rings.Count - 1;
                for (int j = 0; j < sides; j++) { tris.Add(e); tris.Add(R(lr, j + 1)); tris.Add(R(lr, j)); }
            }
            // Fix winding to face outward (rings go clockwise or anti-clockwise depending on the angle direction).
            for (int i = 0; i < tris.Count; i += 3)
            {
                var a = verts[tris[i]]; var b = verts[tris[i + 1]]; var c = verts[tris[i + 2]];
                var mid = (a + b + c) / 3f;
                var axis = new Vector3(0f, 0f, Mathf.Clamp(mid.z, tailZ, headZ));
                var nrm = Vector3.Cross(b - a, c - a);
                var outDir = mid - axis;
                if (mid.z >= SectionZ(0)) outDir = mid - new Vector3(0f, 0f, SectionZ(0) - 0.2f);
                if (mid.z <= SectionZ(n - 1) - 0.01f) outDir = mid - new Vector3(0f, 0f, SectionZ(n - 1) + 0.2f);
                if (Vector3.Dot(nrm, outDir) < 0f) { int t0 = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t0; }
            }
            if (mesh == null) mesh = new Mesh { name = "fish skin" };
            mesh.Clear();
            restZ = new float[verts.Count];
            baseVerts = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++) { restZ[i] = verts[i].z; baseVerts[i] = Bend(verts[i]); }
            mesh.SetVertices(baseVerts);
            mesh.SetTriangles(tris, 0);
            ColourSkin(verts);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Extent = mesh.bounds;
            mesh.MarkDynamic();
            skinFilter.sharedMesh = mesh;
            liveVerts = new Vector3[baseVerts.Length];
        }

        /// Tells the creature skin shader where each corner is on the body: how near the belly, and how far along.
        void ColourSkin(List<Vector3> verts)
        {
            var colors = new Color[verts.Count];
            var skins = new Vector4[verts.Count];
            var rests = new Vector4[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                var r = RadiiAt(v.z);
                float up = Mathf.Clamp(v.y / Mathf.Max(0.02f, r.y), -1f, 1f);
                // The tips have no top or bottom: they count as the back.
                if (r.y < 0.05f) up = 0.2f;
                // A fish's belly is pale only low down, and its back is darker, as real fish are.
                float low = Land ? -up : -up * 1.15f + 0.05f, dark = Land ? 1f : Mathf.Lerp(1.06f, 0.8f, Mathf.InverseLerp(0.1f, 1f, up));
                float shade = Mathf.Lerp(0.95f, 1f, Mathf.InverseLerp(-1f, -0.2f, up)) * dark;
                colors[i] = new Color(shade, shade, shade, 1f);
                skins[i] = new Vector4(low, 1f, 0f, 0.3f);
                rests[i] = new Vector4(v.x, v.y, v.z, Mathf.InverseLerp(headZ, tailZ, v.z));
            }
            mesh.SetColors(colors);
            mesh.SetUVs(0, skins);
            mesh.SetUVs(1, rests);
        }

        /// A point on the skin: along (0 tail .. 1 head) and around (degrees, 0 top, 90 right). Also gives the outward direction.
        public Vector3 SurfacePoint(float along, float around, out Vector3 normal)
        {
            float z = Mathf.Lerp(SectionZ(design.sections.Count - 1), SectionZ(0), Mathf.Clamp01(along));
            var r = RadiiAt(z);
            float a = around * Mathf.Deg2Rad;
            float y = Mathf.Cos(a) * r.y;
            if (y < 0f) y *= 0.88f;
            var p = new Vector3(Mathf.Sin(a) * r.x, y, z);
            normal = new Vector3(Mathf.Sin(a) / Mathf.Max(0.05f, r.x), Mathf.Cos(a) / Mathf.Max(0.05f, r.y), 0f).normalized;
            return p;
        }

        /// Where a part sits and which way it faces, in the body's space (before the swimming wave).
        public (Vector3 pos, Quaternion rot) Mount(FishPart p)
        {
            var def = FishPartCatalog.Get(p.id);
            if (def.mount == FishPartDef.Mount.Tip)
                return (new Vector3(0f, design.sections[0].height * 0.05f, headZ - 0.04f), Quaternion.LookRotation(Vector3.forward, Vector3.up));
            if (def.mount == FishPartDef.Mount.Tail)
                return (new Vector3(0f, 0f, tailZ + 0.03f), Quaternion.LookRotation(Vector3.back, Vector3.up));
            var pos = SurfacePoint(p.along, p.around, out var n);
            // Up = toward the head, so flat fins lie along the body.
            var up = Vector3.ProjectOnPlane(Vector3.forward, n);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.up;
            return (pos - n * 0.02f, Quaternion.LookRotation(n, up));
        }

        void AddPart(FishPart p)
        {
            var def = FishPartCatalog.Get(p.id);
            if (def == null) return;
            var (pos, rot) = Mount(p);
            bool left = Mathf.DeltaAngle(0f, p.around) < -1f;
            var go = FishPartFactory.Build(def, transform, left, design.bodyColor, design.bodyTexture);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            float size = Mathf.Lerp(0.85f, 1.25f, Mathf.InverseLerp(0.25f, 0.8f, MaxHeight));
            go.transform.localScale = Vector3.one * p.scale * size;
            var hit = go.AddComponent<FishPartHit>();
            hit.uid = p.uid;
            parts.Add((go.transform, go.GetComponent<FishPartVisual>(), p, pos, rot));
        }

        public Transform PartModel(int uid)
        {
            foreach (var e in parts) if (e.p.uid == uid) return e.t;
            return null;
        }

        public FishPartVisual PartVisualOf(string id)
        {
            foreach (var e in parts) if (e.p.id == id) return e.v;
            return null;
        }

        /// The mouth, if the fish has one (it sits on the tip of the head).
        public FishPartVisual Mouth
        {
            get
            {
                foreach (var e in parts) if (FishPartCatalog.Get(e.p.id).group == FishPartGroup.Mouth) return e.v;
                return null;
            }
        }

        /// The front of the mouth in world space.
        public Vector3 MouthPoint => transform.TransformPoint(new Vector3(0f, 0f, headZ + 0.1f));

        /// How far the body is pushed sideways at z by the swimming wave, and which way it's turned there (degrees).
        public (float x, float yaw) Wave(float z)
        {
            if (!wiggle) return (0f, 0f);
            // Grows from almost nothing at the head to the full sway at the tail.
            float k = Mathf.Clamp01((headZ - z) / Mathf.Max(0.01f, Length));
            float amp = WaveSway * (0.35f + 0.65f * swim) * (0.08f + k * k * 1.3f);
            float ph = beat - (headZ - z) / WaveLength * 2f * Mathf.PI;
            float x = Mathf.Sin(ph) * amp;
            // The slope of the wave, for turning the parts with it.
            float dz = 0.02f;
            float k2 = Mathf.Clamp01((headZ - (z - dz)) / Mathf.Max(0.01f, Length));
            float amp2 = WaveSway * (0.35f + 0.65f * swim) * (0.08f + k2 * k2 * 1.3f);
            float x2 = Mathf.Sin(beat - (headZ - (z - dz)) / WaveLength * 2f * Mathf.PI) * amp2;
            float yaw = Mathf.Atan2(x - x2, dz) * Mathf.Rad2Deg;
            return (x, yaw);
        }

        /// How many times the tail has swished (once each way): the fish stage plays a whoosh on each one.
        public int swishes;

        public void Tick(float dt)
        {
            int before = Mathf.FloorToInt(beat / Mathf.PI);
            beat += dt * Mathf.Lerp(BeatRest, BeatSwim, swim);
            swishes += Mathf.FloorToInt(beat / Mathf.PI) - before;
        }

        public void Animate(float t)
        {
            if (baseVerts == null) return;
            for (int i = 0; i < baseVerts.Length; i++)
            {
                var v = baseVerts[i];
                v.x += Wave(restZ[i]).x;
                liveVerts[i] = v;
            }
            mesh.vertices = liveVerts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            foreach (var e in parts)
            {
                if (e.t == null) continue;
                var (x, yaw) = Wave(e.pos.z);
                e.t.localPosition = e.pos + new Vector3(x, 0f, 0f);
                e.t.localRotation = Quaternion.Euler(0f, yaw, 0f) * e.rot;
                if (e.v != null) e.v.Animate(t, swim, beat);
            }
        }

        /// The part under a ray, or null (the body itself has uid 0).
        public FishPart PartUnder(Ray ray)
        {
            float best = float.MaxValue;
            FishPart hit = null;
            foreach (var e in parts)
            {
                if (e.t == null) continue;
                var b = new Bounds(e.t.position, Vector3.zero);
                foreach (var r in e.t.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                if (b.IntersectRay(ray, out float d) && d < best) { best = d; hit = e.p; }
            }
            return hit;
        }
    }
}
