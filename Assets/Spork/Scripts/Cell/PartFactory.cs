using System.Collections.Generic;
using Spork.Creature;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.Cell
{
    /// Materials shared by every cell. Set once by the game at start.
    public static class CellAssets
    {
        public static Material body, nucleus, part, glow;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// While true, Tint gives things of the same colour one shared material instead of a tint of their own. The
        /// graphics card can then draw them together, which is much faster when there are hundreds. Only for things built
        /// once in a fixed colour (the creature stage's wild creatures and food).
        public static bool shareTints;
        static readonly Dictionary<(Material, Color), Material> shared = new Dictionary<(Material, Color), Material>();

        public static void Tint(Renderer r, Color c)
        {
            if (shareTints && r.sharedMaterial != null)
            {
                var key = (r.sharedMaterial, c);
                if (!shared.TryGetValue(key, out var m) || m == null)
                {
                    m = new Material(r.sharedMaterial);
                    m.SetColor(BaseColor, c);
                    shared[key] = m;
                }
                r.sharedMaterial = m;
                return;
            }
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColor, c);
            r.SetPropertyBlock(mpb);
        }

        public static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }

    /// The moving bits of one attached part.
    public class PartVisual : MonoBehaviour
    {
        public enum Anim { None, Flagellum, Cilia, Jaw, Jet, Spark, Stalk, Sieve, Siphon }

        public Anim anim;
        public readonly List<Transform> joints = new List<Transform>();
        public Renderer glow;
        public Color glowColor;
        public float phase;
        /// True for a part on the left side of the body: its flagellum sweeps the opposite way to the right side's.
        public bool mirrored;
        public Vector3 baseScale = Vector3.one;

        /// An eye that looks about and blinks (null for other parts).
        public Spork.Creature.CreatureEye eye;

        /// How long a bite (snapper jaw) and a gulp (sieve mouth, siphon) take.
        public const float BiteTime = 0.35f, GulpTime = 0.45f;
        /// When the mouth last bit or gulped, on the same clock Animate is given.
        public float actAt = -99f;
        readonly List<Quaternion> rest = new List<Quaternion>();

        /// Starts a bite or gulp now (does nothing for parts that aren't mouths).
        public void Act(float now) => actAt = now;

        public void Animate(float t, float swim, float beat = 0f)
        {
            float raw = t;
            if (eye != null) eye.Animate(raw, null);
            t += phase;
            switch (anim)
            {
                case Anim.Flagellum:
                    for (int i = 0; i < joints.Count; i++)
                    {
                        // Follows the body's beat: one full sweep is one wag (and one swim sound for the player).
                        float a = Mathf.Sin(beat - i * 0.9f) * (16f + 14f * swim);
                        if (mirrored) a = -a;
                        joints[i].localRotation = Quaternion.Euler(0f, a, 0f);
                    }
                    break;
                case Anim.Cilia:
                    for (int i = 0; i < joints.Count; i++)
                        joints[i].localRotation = Quaternion.Euler(Mathf.Sin(t * (9f + 6f * swim) + i * 0.8f) * 28f, 0f, 0f);
                    break;
                case Anim.Jaw:
                {
                    // At rest the pincers hang a little open and barely move. A bite throws them wide, then snaps them shut.
                    float open = 12f + Mathf.Sin(t * 1.4f) * 3f;
                    float k = (raw - actAt) / BiteTime;
                    if (k >= 0f && k < 1f)
                    {
                        if (k < 0.35f) open = Mathf.Lerp(open, 42f, Mathf.SmoothStep(0f, 1f, k / 0.35f));
                        else if (k < 0.5f) { float snap = (k - 0.35f) / 0.15f; open = Mathf.Lerp(42f, -4f, snap * snap); }
                        else open = Mathf.Lerp(-4f, open, Mathf.SmoothStep(0f, 1f, (k - 0.5f) / 0.5f));
                    }
                    if (joints.Count == 2)
                    {
                        joints[0].localRotation = Quaternion.Euler(0f, -open, 0f);
                        joints[1].localRotation = Quaternion.Euler(0f, open, 0f);
                    }
                    break;
                }
                case Anim.Sieve:
                {
                    // The bristles sway gently. A gulp folds them in over the mouth, then lets them spread out again.
                    float k = (raw - actAt) / GulpTime;
                    float fold = k >= 0f && k < 1f ? Mathf.Sin(k * Mathf.PI) * 48f : 0f;
                    for (int i = 0; i < joints.Count; i++)
                    {
                        if (rest.Count < joints.Count) rest.Add(joints[i].localRotation);
                        joints[i].localRotation = rest[i] * Quaternion.Euler(0f, -fold + Mathf.Sin(t * 2f + i * 0.7f) * 4f, 0f);
                    }
                    break;
                }
                case Anim.Siphon:
                {
                    // A gulp: the lip swells as it sucks the food in.
                    float k = (raw - actAt) / GulpTime;
                    float swell = k >= 0f && k < 1f ? Mathf.Sin(k * Mathf.PI) * 0.5f : 0f;
                    if (joints.Count > 0) joints[0].localScale = new Vector3(1f + swell, 1f + swell, 1f - swell * 0.4f);
                    break;
                }
                case Anim.Jet:
                    if (joints.Count > 0) joints[0].localScale = Vector3.one * (1f + Mathf.Max(0f, Mathf.Sin(t * 4f)) * 0.18f);
                    break;
                case Anim.Stalk:
                    // A slow, curious sway, more at the tip than the base.
                    for (int i = 0; i < joints.Count; i++)
                        joints[i].localRotation = Quaternion.Euler(Mathf.Sin(t * 1.6f + i * 0.7f) * (5f + 3f * i), Mathf.Sin(t * 1.1f + i * 0.9f) * (6f + 4f * i), 0f);
                    break;
                case Anim.Spark:
                    if (joints.Count > 0) joints[0].localRotation = Quaternion.Euler(0f, t * 70f, 0f);
                    if (glow != null) CellAssets.Tint(glow, glowColor * (1.6f + Mathf.Sin(t * 5f) * 0.9f));
                    break;
            }
        }
    }

    /// Builds the smooth, rounded model of each part. A part's +Z points away from the cell, +Y points up.
    public static class PartFactory
    {
        static Color Dark(Color c, float k = 0.55f) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        static Transform Piece(Transform parent, string name, Mesh mesh, Color color, Material mat = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : Sea.Skin;
            CellAssets.Tint(r, color);
            return go.transform;
        }

        /// A sculpted piece with its colours painted on (made once for each key).
        static Transform Model(Transform parent, string name, string key, System.Action<Sculpt> build)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Sculpt.Cached("cell " + key, build);
            go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Skin;
            return go.transform;
        }

        static Ink Paint(Color c, float shine = 0.7f) => Ink.Paint(c.linear, shine);
        static Color Light(Color c, float k) => Color.Lerp(c, Color.white, k);
        static Vector2 Q(float z, float r) => new Vector2(z, r);

        static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }


        /// The snapper jaw's pincers: how far out each one starts (degrees), how long it is, how far it curls in
        /// (degrees, from root to tip) and how thick it is at the root.
        public const float PincerOut = 30f, PincerLength = 0.46f, PincerCurl = 100f, PincerRoot = 0.07f, PincerTipAt = 0.6f;
        static readonly Dictionary<string, Mesh> pincers = new Dictionary<string, Mesh>();

        /// One stretch of a pincer, from root (0) to tip (1) (side -1 is the left one, curling right; side 1 the right one, curling left): a smooth,
        /// tapering, curved horn along +Z, shaded smoothly. The root and tip pieces meet exactly, so it looks like one.
        static Mesh PincerMesh(int side, float from, float to)
        {
            string key = "jawPincer" + side + "_" + from.ToString("0.00") + "_" + to.ToString("0.00");
            if (pincers.TryGetValue(key, out var cached) && cached != null) return cached;
            int rings = Mathf.Max(3, Mathf.RoundToInt(16 * (to - from)));
            const int sides = 12;
            float bend = PincerCurl * Mathf.Deg2Rad, radius = PincerLength / bend, inward = -side;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var centres = new List<Vector3>();
            for (int i = 0; i <= rings; i++)
            {
                float u = Mathf.Lerp(from, to, i / (float)rings), th = u * bend;
                var mid = new Vector3(inward * radius * (1f - Mathf.Cos(th)), 0f, radius * Mathf.Sin(th));
                var along = new Vector3(inward * Mathf.Sin(th), 0f, Mathf.Cos(th));
                var across = Vector3.Cross(Vector3.up, along).normalized;
                // Thick at the root, a slight swell, then a smooth taper to a point.
                float r = PincerRoot * (1f + 0.18f * Mathf.Sin(u * Mathf.PI * 0.9f)) * Mathf.Pow(1f - u, 0.75f);
                centres.Add(mid);
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides;
                    // A little flatter top to bottom than side to side.
                    verts.Add(mid + across * (Mathf.Cos(a) * r) + Vector3.up * (Mathf.Sin(a) * r * 0.8f));
                }
            }
            int baseCentre = verts.Count;
            verts.Add(centres[0]);
            void Tri(int a, int b, int c, Vector3 inside)
            {
                var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                if (Vector3.Dot(n, (verts[a] + verts[b] + verts[c]) / 3f - inside) < 0f) { tris.Add(a); tris.Add(c); tris.Add(b); }
                else { tris.Add(a); tris.Add(b); tris.Add(c); }
            }
            for (int i = 0; i < rings; i++)
            {
                var inside = (centres[i] + centres[i + 1]) * 0.5f;
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    int a = i * sides + j, b = i * sides + j1, c2 = (i + 1) * sides + j, d = (i + 1) * sides + j1;
                    Tri(a, b, d, inside);
                    Tri(a, d, c2, inside);
                }
            }
            var into = centres[0] + (centres[1] - centres[0]) * 2f;
            for (int j = 0; j < sides; j++) Tri(j, (j + 1) % sides, baseCentre, into);
            var m = new Mesh { name = key };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            pincers[key] = m;
            return m;
        }

        /// lid: the colour of an eye's lids (the body's colour).
        public static GameObject Build(PartDef def, Transform parent, bool mirrored = false, Color? lid = null)
        {
            var root = new GameObject(def.id);
            root.transform.SetParent(parent, false);
            var v = root.AddComponent<PartVisual>();
            v.phase = Random.value * 10f;
            var c = def.color;
            var t = root.transform;

            switch (def.id)
            {
                case "sieve":
                {
                    // A soft, round lip leading down into a dark throat, with a ring of feathery bristles.
                    Model(t, "rim", "sieveRim", s =>
                    {
                        var lip = Paint(Light(c, 0.3f), 0.85f);
                        var hole = Paint(new Color(0.06f, 0.14f, 0.12f), 0.4f);
                        s.Lathe(new[] { Q(-0.06f, 0.2f), Q(-0.02f, 0.27f), Q(0.04f, 0.3f), Q(0.09f, 0.285f), Q(0.1f, 0.245f), Q(0.07f, 0.2f), Q(0f, 0.13f), Q(-0.01f, 0f) },
                            k => k < 0.3f ? Ink.Mix(Paint(Dark(c, 0.75f)), Paint(c), k / 0.3f) : k < 0.55f ? Ink.Mix(Paint(c), lip, (k - 0.3f) / 0.25f) : Ink.Mix(lip, hole, Mathf.Clamp01((k - 0.55f) / 0.16f)), 24);
                    });
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f;
                        var p = Pivot(t, "bristle", Quaternion.Euler(0f, 0f, a) * new Vector3(0.245f, 0f, 0.07f), new Vector3(0f, 0f, a));
                        bool big = i % 2 == 0;
                        Model(p, "b", "bristle" + big, s =>
                        {
                            float l = big ? 0.24f : 0.19f;
                            s.Tube(new[] { new Vector3(0f, 0f, -0.02f), new Vector3(0.06f, 0f, l * 0.45f), new Vector3(0.1f, 0f, l * 0.8f), new Vector3(0.09f, 0f, l) }, new[] { 0.032f, 0.026f, 0.017f, 0.009f },
                                (k, o) => Paint(Color.Lerp(c, Light(c, 0.75f), k)), 9, 3);
                            s.Ball(new Vector3(0.09f, 0f, l), 0.018f, Paint(Light(c, 0.85f), 0.95f), 8, 6);
                        });
                        v.joints.Add(p);
                    }
                    v.anim = PartVisual.Anim.Sieve;
                    break;
                }
                case "jaw":
                {
                    Model(t, "base", "jawBase", s =>
                    {
                        s.Ball(Vector3.zero, new Vector3(0.26f, 0.18f, 0.2f), d => Paint(Color.Lerp(Dark(c, 0.62f), Dark(c, 0.95f), d.y * 0.5f + 0.5f)), 24, 14);
                        // The mouth between the pincers.
                        s.Ball(new Vector3(0f, 0f, 0.15f), new Vector3(0.11f, 0.08f, 0.07f), Paint(new Color(0.24f, 0.05f, 0.08f), 0.9f), 16, 10);
                    });
                    // Two smooth, curved pincers: each sweeps out a little, then curls in toward the other,
                    // thick at the root and tapering to a fine point, its tip a paler colour.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var pivot = Pivot(t, s < 0 ? "left" : "right", new Vector3(0.11f * s, 0f, 0.08f), Vector3.zero);
                        var a = Piece(pivot, "pincer", PincerMesh(s, 0f, PincerTipAt), c);
                        a.localRotation = Quaternion.Euler(0f, PincerOut * s, 0f);
                        Piece(a, "tip", PincerMesh(s, PincerTipAt, 1f), Color.Lerp(c, Color.white, 0.55f));
                        v.joints.Add(pivot);
                    }
                    v.anim = PartVisual.Anim.Jaw;
                    break;
                }
                case "siphon":
                {
                    Model(t, "tube", "siphonTube", s =>
                    {
                        s.Ball(Vector3.zero, new Vector3(0.2f, 0.17f, 0.15f), d => Paint(Color.Lerp(Dark(c, 0.6f), Dark(c, 0.9f), d.y * 0.5f + 0.5f)), 18, 11);
                        // A trunk with soft folds round it.
                        var path = new List<Vector2>();
                        for (int i = 0; i <= 12; i++) path.Add(Q(0.55f * i / 12f, Mathf.Lerp(0.135f, 0.07f, Mathf.Sqrt(i / 12f)) * (i % 2 == 0 ? 1f : 0.88f)));
                        s.Lathe(path.ToArray(), k => Paint(Color.Lerp(Dark(c, 0.85f), Light(c, 0.12f), Mathf.Abs(Mathf.Cos(k * Mathf.PI * 6f)) * 0.6f + k * 0.4f)), 18);
                    });
                    var lip = Pivot(t, "lip", new Vector3(0f, 0f, 0.53f), Vector3.zero);
                    Model(lip, "l", "siphonLip", s =>
                    {
                        var pale = Paint(Light(c, 0.45f), 0.9f);
                        s.Lathe(new[] { Q(-0.02f, 0.066f), Q(0.03f, 0.078f), Q(0.075f, 0.105f), Q(0.092f, 0.1f), Q(0.075f, 0.075f), Q(0.01f, 0.045f), Q(0f, 0f) },
                            k => k < 0.55f ? Ink.Mix(Paint(c), pale, k * 1.8f) : Ink.Mix(pale, Paint(new Color(0.2f, 0.07f, 0.07f), 0.6f), Mathf.Clamp01((k - 0.55f) * 6f)), 20);
                    });
                    v.joints.Add(lip);
                    v.anim = PartVisual.Anim.Siphon;
                    break;
                }
                case "flagellum":
                {
                    // One long, smooth whip: each piece has rounded ends the same size as its neighbours', so the joins don't show as it bends.
                    Transform parentJoint = t;
                    for (int i = 0; i < 7; i++)
                    {
                        float R(float at) => Mathf.Max(0.014f, 0.115f * Mathf.Pow(1f - at / 7.6f, 1.15f));
                        float r0 = R(i), r1 = R(i + 1);
                        int n = i;
                        var j = Pivot(parentJoint, "seg" + i, new Vector3(0f, 0f, i == 0 ? 0f : 0.22f), Vector3.zero);
                        Model(j, "m", "flag" + i, s =>
                        {
                            Ink At(float k) => Paint(Color.Lerp(Dark(c, 0.85f), Light(c, 0.7f), (n + k) / 7f), 0.85f);
                            s.Ball(Vector3.zero, r0, At(0f), 14, 9);
                            s.Tube(new[] { Vector3.zero, new Vector3(0f, 0f, 0.075f), new Vector3(0f, 0f, 0.15f), new Vector3(0f, 0f, 0.222f) }, new[] { r0, Mathf.Lerp(r0, r1, 0.33f), Mathf.Lerp(r0, r1, 0.67f), r1 }, (k, o) => At(k), 14, 2, 1f, n == 6);
                            if (n == 0) s.Ball(Vector3.zero, new Vector3(0.15f, 0.13f, 0.09f), Paint(Dark(c, 0.7f)), 16, 9);
                        });
                        v.joints.Add(j);
                        parentJoint = j;
                    }
                    v.anim = PartVisual.Anim.Flagellum;
                    break;
                }
                case "cilia":
                {
                    Model(t, "pad", "ciliaPad", s => s.Ball(new Vector3(0f, 0f, -0.01f), new Vector3(0.34f, 0.06f, 0.055f), Paint(Dark(c, 0.8f)), 18, 9));
                    for (int i = 0; i < 9; i++)
                    {
                        float x = Mathf.Lerp(-0.29f, 0.29f, i / 8f);
                        var j = Pivot(t, "hair" + i, new Vector3(x, 0f, 0f), Vector3.zero);
                        int kind = i % 3;
                        // (The beat turns the pivot, so the hairs are fanned out by their own models.)
                        var h = Model(j, "h", "ciliaHair" + kind, s => s.Tube(new[] { Vector3.zero, new Vector3(0f, 0.015f, 0.12f), new Vector3(0f, 0.01f, 0.24f), new Vector3(0f, -0.02f, kind == 1 ? 0.36f : 0.32f) },
                            new[] { 0.028f, 0.022f, 0.015f, 0.007f }, (k, o) => Paint(Color.Lerp(c, Light(c, 0.85f), k)), 8, 3));
                        h.localRotation = Quaternion.Euler(0f, x * 60f, 0f);
                        v.joints.Add(j);
                    }
                    v.anim = PartVisual.Anim.Cilia;
                    break;
                }
                case "jet":
                {
                    Model(t, "bulb", "jetBulb", s =>
                    {
                        s.Ball(new Vector3(0f, 0f, 0.05f), new Vector3(0.22f, 0.18f, 0.22f), d => Paint(Color.Lerp(Dark(c, 0.65f), c, d.y * 0.5f + 0.5f), 0.85f), 22, 13);
                        // Muscle bands round it.
                        for (int i = -1; i <= 1; i++)
                        {
                            float z = 0.05f + i * 0.08f, f = Mathf.Sqrt(1f - i * i * 0.08f * 0.08f / (0.22f * 0.22f));
                            s.at = Matrix4x4.TRS(new Vector3(0f, 0f, z), Quaternion.identity, new Vector3(1f, 0.82f, 1f));
                            s.Lathe(new[] { Q(-0.022f, 0.2f * f), Q(0f, 0.234f * f), Q(0.022f, 0.2f * f) }, k => Paint(Light(c, 0.35f)), 22);
                        }
                        s.at = Matrix4x4.identity;
                    });
                    var noz = Pivot(t, "nozzle", new Vector3(0f, 0f, 0.14f), Vector3.zero);
                    Model(noz, "n", "jetNozzle", s => s.Lathe(new[] { Q(0f, 0.1f), Q(0.08f, 0.092f), Q(0.17f, 0.125f), Q(0.235f, 0.172f), Q(0.24f, 0.155f), Q(0.17f, 0.1f), Q(0.08f, 0.05f), Q(0.07f, 0f) },
                        k => k < 0.5f ? Ink.Mix(Paint(Dark(c, 0.85f)), Paint(Light(c, 0.4f), 0.9f), k * 2f) : Ink.Mix(Paint(Light(c, 0.4f)), Paint(new Color(0.1f, 0.08f, 0.3f)), Mathf.Clamp01((k - 0.52f) * 5f)), 22));
                    v.joints.Add(noz);
                    v.anim = PartVisual.Anim.Jet;
                    break;
                }
                case "spike":
                {
                    Model(t, "ring", "spikeRing", s => s.Lathe(new[] { Q(-0.05f, 0.13f), Q(-0.02f, 0.172f), Q(0.03f, 0.165f), Q(0.055f, 0.13f), Q(0.05f, 0.09f) }, k => Paint(Color.Lerp(new Color(0.55f, 0.42f, 0.36f), new Color(0.78f, 0.62f, 0.52f), k)), 20));
                    // A horn: warm at the root with growth rings, polished ivory at the point.
                    Model(t, "barb", "spikeBarb", s =>
                    {
                        var p = new List<Vector2>();
                        for (int i = 0; i <= 10; i++)
                        {
                            float k = i / 10f;
                            p.Add(Q(0.62f * k, 0.125f * Mathf.Pow(1f - k, 0.85f) * (i % 2 == 1 && i < 7 ? 0.93f : 1f)));
                        }
                        s.Lathe(p.ToArray(), k => Paint(Color.Lerp(new Color(0.8f, 0.62f, 0.48f), c, Mathf.SmoothStep(0f, 1f, k * 1.7f)), 0.6f + 0.35f * k), 18);
                    });
                    break;
                }
                case "toxin":
                {
                    Model(t, "sac", "toxSac", s =>
                    {
                        s.Ball(new Vector3(0f, 0f, 0.12f), new Vector3(0.22f, 0.2f, 0.25f), d => Paint(Color.Lerp(Dark(c, 0.6f), Light(c, 0.12f), d.y * 0.5f + 0.5f), 0.95f), 22, 14);
                        s.Lathe(new[] { Q(0.3f, 0.085f), Q(0.36f, 0.055f), Q(0.44f, 0.038f), Q(0.48f, 0.046f), Q(0.478f, 0.028f), Q(0.44f, 0f) }, k => Paint(Color.Lerp(Dark(c, 0.8f), k > 0.85f ? new Color(0.12f, 0.3f, 0.05f) : Dark(c, 0.55f), k)), 14);
                    });
                    // Drops of poison shining through its skin.
                    Transform dots = Piece(t, "glow", Sculpt.Cached("cell toxDots", s =>
                    {
                        foreach (var (at, r) in new[] { (new Vector3(0.07f, 0.17f, 0.12f), 0.045f), (new Vector3(-0.06f, 0.18f, 0.17f), 0.032f), (new Vector3(0f, 0.18f, 0.03f), 0.028f), (new Vector3(-0.12f, 0.14f, 0.07f), 0.022f), (new Vector3(0.13f, 0.1f, 0.22f), 0.024f) })
                            s.Ball(at, r, Ink.Paint(Color.white), 10, 7);
                    }), Color.white, CellAssets.glow);
                    CellAssets.Tint(dots.GetComponent<Renderer>(), new Color(0.75f, 1.6f, 0.5f));
                    break;
                }
                case "spark":
                {
                    // A big oval pod, longer than it is wide, with the glowing crystal turning on top.
                    Model(t, "base", "sparkPod", s =>
                    {
                        s.Ball(new Vector3(0f, 0f, 0.1f), new Vector3(0.24f, 0.15f, 0.36f), d => Paint(Color.Lerp(Dark(c, 0.4f), Dark(c, Mathf.Repeat(d.z * 3.5f, 1f) < 0.4f ? 0.95f : 0.68f), d.y * 0.6f + 0.55f)), 24, 22);
                        s.at = Matrix4x4.TRS(new Vector3(0f, 0.12f, 0.14f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one);
                        s.Lathe(new[] { Q(-0.02f, 0.13f), Q(0.03f, 0.13f), Q(0.05f, 0.105f), Q(0.02f, 0.07f), Q(0f, 0f) }, k => Paint(Color.Lerp(Dark(c, 0.55f), Dark(c, 0.3f), k)), 18);
                        s.at = Matrix4x4.identity;
                    });
                    var spin = Pivot(t, "spin", new Vector3(0f, 0.13f, 0.14f), Vector3.zero);
                    var crystal = Piece(spin, "crystal", MeshKit.Cached("crystal", b => MeshKit.Crystal(b, Matrix4x4.identity)), Color.white, CellAssets.glow);
                    crystal.localScale = new Vector3(0.15f, 0.28f, 0.2f);
                    v.joints.Add(spin);
                    v.glow = crystal.GetComponent<Renderer>();
                    v.glowColor = c;
                    v.anim = PartVisual.Anim.Spark;
                    break;
                }
                case "eye_stalk":
                {
                    // A snail's eye: a long stalk that leans up and out, bending in three pieces, with an eye on the end.
                    var lean = Pivot(t, "lean", Vector3.zero, new Vector3(-28f, 0f, 0f));
                    Transform at = lean;
                    float[] radii = { 0.06f, 0.048f, 0.04f, 0.036f };
                    for (int i = 0; i < 3; i++)
                    {
                        int n = i;
                        var joint = Pivot(at, "joint" + i, i == 0 ? Vector3.zero : new Vector3(0f, 0f, 0.15f), i == 0 ? Vector3.zero : new Vector3(-8f, 0f, 0f));
                        Model(joint, "stalk" + i, "stalkSeg" + i, s =>
                        {
                            s.Ball(Vector3.zero, radii[n], Paint(Light(c, n * 0.1f)), 12, 8);
                            s.Tube(new[] { Vector3.zero, new Vector3(0f, 0f, 0.08f), new Vector3(0f, 0f, 0.155f) }, new[] { radii[n], (radii[n] + radii[n + 1]) * 0.5f, radii[n + 1] }, (k, o) => Paint(Light(c, (n + k) * 0.1f)), 12, 3, 1f, false);
                        });
                        v.joints.Add(joint);
                        at = joint;
                    }
                    var head = Pivot(at, "head", new Vector3(0f, 0f, 0.2f), Vector3.zero);
                    v.eye = Eye(head, def, new Color(0.85f, 0.55f, 0.15f), lid ?? c, Quaternion.Euler(20f, 0f, 0f), 0.75f, mirrored);
                    v.anim = PartVisual.Anim.Stalk;
                    v.phase = Random.value * 6f;
                    break;
                }
                case "eye":
                case "eye_brown":
                    v.eye = Eye(t, def, c, lid ?? new Color(0.45f, 0.86f, 0.74f), Quaternion.identity, 1.13f, mirrored);
                    v.eye.wide = 8f;
                    break;
            }
            return root;
        }

        /// The same lively eye the land creatures have.
        static CreatureEye Eye(Transform t, PartDef def, Color iris, Color lid, Quaternion turn, float size, bool mirrored)
        {
            var e = CreaturePartFactory.Eye(t, def.id, iris, false, Spork.Fish.FishSkins.Of(lid, BodyTexture.Smooth, false), Vector3.zero, turn, mirrored ? 1f : -1f, size);
            e.phase = 1f;
            e.Animate(0f, null);
            return e;
        }

        /// Turns an eye on a cell's back to look up more, since cells are seen from above.
        public static void LookUp(PartVisual v)
        {
            if (v == null || v.eye == null) return;
            v.eye.frame.localRotation = Quaternion.Euler(-34f, 0f, 0f);
            v.eye.wide = 16f;
        }

        /// Puts an eye's lids in the body's colour.
        public static void ColorLids(PartVisual v, Color body)
        {
            if (v == null || v.eye == null) return;
            var skin = Spork.Fish.FishSkins.Of(body, BodyTexture.Smooth, false);
            v.eye.upper.GetComponent<Renderer>().sharedMaterial = v.eye.lower.GetComponent<Renderer>().sharedMaterial = skin;
        }
    }
}
