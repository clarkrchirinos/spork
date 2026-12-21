using System.Collections.Generic;
using UnityEngine;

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

    /// Builds the low-poly model of each part. A part's +Z points away from the cell, +Y points up.
    public static class PartFactory
    {
        static Color Dark(Color c, float k = 0.55f) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        static Transform Piece(Transform parent, string name, Mesh mesh, Color color, Material mat = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : CellAssets.part;
            CellAssets.Tint(r, color);
            return go.transform;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }

        static Mesh Ball(string key, int lon = 8, int lat = 5) => MeshKit.Cached("ball" + key, b => MeshKit.Sphere(b, Matrix4x4.identity, lon, lat));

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

        static Mesh ConeMesh(string key, int sides, float r0, float h, float r1 = 0f) =>
            MeshKit.Cached(key, b => MeshKit.Cone(b, Matrix4x4.identity, sides, r0, h, r1));

        public static GameObject Build(PartDef def, Transform parent)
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
                    var rim = Piece(t, "rim", ConeMesh("sieveRim", 10, 0.3f, 0.12f, 0.26f), c);
                    rim.localPosition = new Vector3(0f, 0f, -0.04f);
                    var throat = Piece(t, "throat", Ball("throat"), new Color(0.1f, 0.18f, 0.14f));
                    throat.localPosition = new Vector3(0f, 0f, 0.08f);
                    throat.localScale = new Vector3(0.2f, 0.2f, 0.06f);
                    var bristle = ConeMesh("bristle", 4, 0.035f, 0.24f);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * 36f;
                        var p = Pivot(t, "bristle", Quaternion.Euler(0f, 0f, a) * new Vector3(0.24f, 0f, 0.06f), new Vector3(0f, 0f, a));
                        var b = Piece(p, "b", bristle, Color.Lerp(c, Color.white, 0.4f));
                        b.localRotation = Quaternion.Euler(0f, 28f, 0f);
                        v.joints.Add(p);
                    }
                    v.anim = PartVisual.Anim.Sieve;
                    break;
                }
                case "jaw":
                {
                    var bas = Piece(t, "base", Ball("jawBaseSmooth", 22, 13), Dark(c, 0.8f));
                    bas.localScale = new Vector3(0.26f, 0.18f, 0.2f);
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
                    var bas = Piece(t, "base", Ball("siphonBase"), Dark(c, 0.8f));
                    bas.localScale = new Vector3(0.2f, 0.17f, 0.16f);
                    Piece(t, "tube", ConeMesh("siphonTube", 7, 0.13f, 0.55f, 0.07f), c);
                    var lip = Piece(t, "lip", ConeMesh("siphonLip", 7, 0.075f, 0.09f, 0.11f), Color.Lerp(c, Color.white, 0.35f));
                    lip.localPosition = new Vector3(0f, 0f, 0.53f);
                    v.joints.Add(lip);
                    v.anim = PartVisual.Anim.Siphon;
                    break;
                }
                case "flagellum":
                {
                    Transform parentJoint = t;
                    for (int i = 0; i < 7; i++)
                    {
                        float r0 = 0.12f * (1f - i / 8f), r1 = 0.12f * (1f - (i + 1) / 8f);
                        var j = Pivot(parentJoint, "seg" + i, new Vector3(0f, 0f, i == 0 ? 0f : 0.22f), Vector3.zero);
                        Piece(j, "m", ConeMesh("flag" + i, 6, r0, 0.23f, Mathf.Max(r1, 0.015f)), Color.Lerp(c, Color.white, i / 10f));
                        v.joints.Add(j);
                        parentJoint = j;
                    }
                    v.anim = PartVisual.Anim.Flagellum;
                    break;
                }
                case "cilia":
                {
                    var hair = ConeMesh("ciliaHair", 4, 0.028f, 0.36f, 0.01f);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = Mathf.Lerp(-0.28f, 0.28f, i / 5f);
                        var j = Pivot(t, "hair" + i, new Vector3(x, 0f, 0f), Vector3.zero);
                        Piece(j, "h", hair, Color.Lerp(c, Color.white, (i % 2) * 0.3f));
                        v.joints.Add(j);
                    }
                    v.anim = PartVisual.Anim.Cilia;
                    break;
                }
                case "jet":
                {
                    var bulb = Piece(t, "bulb", Ball("jetBulb"), Dark(c, 0.85f));
                    bulb.localScale = new Vector3(0.22f, 0.18f, 0.22f);
                    bulb.localPosition = new Vector3(0f, 0f, 0.05f);
                    var noz = Pivot(t, "nozzle", new Vector3(0f, 0f, 0.14f), Vector3.zero);
                    Piece(noz, "n", ConeMesh("jetNozzle", 8, 0.08f, 0.24f, 0.17f), c);
                    v.joints.Add(noz);
                    v.anim = PartVisual.Anim.Jet;
                    break;
                }
                case "spike":
                {
                    var ring = Piece(t, "ring", ConeMesh("spikeRing", 6, 0.17f, 0.08f, 0.14f), Dark(c, 0.7f));
                    ring.localPosition = new Vector3(0f, 0f, -0.03f);
                    Piece(t, "barb", ConeMesh("spikeBarb", 5, 0.13f, 0.62f), c);
                    break;
                }
                case "toxin":
                {
                    var sac = Piece(t, "sac", Ball("toxSac", 9, 6), c);
                    sac.localScale = new Vector3(0.22f, 0.2f, 0.25f);
                    sac.localPosition = new Vector3(0f, 0f, 0.12f);
                    var noz = Piece(t, "nozzle", ConeMesh("toxNoz", 5, 0.06f, 0.16f, 0.03f), Dark(c, 0.7f));
                    noz.localPosition = new Vector3(0f, 0f, 0.32f);
                    var dot = Piece(t, "glow", Ball("toxDot", 6, 4), Color.white, CellAssets.glow);
                    dot.localScale = Vector3.one * 0.06f;
                    dot.localPosition = new Vector3(0.07f, 0.12f, 0.15f);
                    CellAssets.Tint(dot.GetComponent<Renderer>(), new Color(0.75f, 1.6f, 0.5f));
                    break;
                }
                case "spark":
                {
                    // A big oval pod, longer than it is wide, with the glowing crystal turning on top.
                    var bas = Piece(t, "base", Ball("sparkPod", 16, 9), Dark(c, 0.6f));
                    bas.localScale = new Vector3(0.24f, 0.15f, 0.36f);
                    bas.localPosition = new Vector3(0f, 0f, 0.1f);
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
                    // A snail's eye: a long stalk that leans up and out, bending in three pieces, with a dark eye on the end.
                    var lean = Pivot(t, "lean", Vector3.zero, new Vector3(-28f, 0f, 0f));
                    Transform at = lean;
                    float[] radii = { 0.055f, 0.046f, 0.038f, 0.032f };
                    for (int i = 0; i < 3; i++)
                    {
                        var joint = Pivot(at, "joint" + i, i == 0 ? Vector3.zero : new Vector3(0f, 0f, 0.15f), i == 0 ? Vector3.zero : new Vector3(-8f, 0f, 0f));
                        Piece(joint, "stalk" + i, ConeMesh("stalkSeg" + i, 7, radii[i], 0.16f, radii[i + 1]), c);
                        v.joints.Add(joint);
                        at = joint;
                    }
                    var head = Pivot(at, "head", new Vector3(0f, 0f, 0.17f), Vector3.zero);
                    var knob = Piece(head, "knob", Ball("stalkKnob", 10, 6), Color.Lerp(c, Color.white, 0.15f));
                    knob.localScale = Vector3.one * 0.12f;
                    var eyeBall = Piece(head, "eye", Ball("stalkEye", 10, 6), new Color(0.07f, 0.06f, 0.09f));
                    eyeBall.localScale = Vector3.one * 0.1f;
                    eyeBall.localPosition = new Vector3(0f, 0.01f, 0.045f);
                    var shine = Piece(head, "shine", Ball("eyeShine", 6, 4), Color.white, CellAssets.glow);
                    shine.localScale = Vector3.one * 0.022f;
                    shine.localPosition = new Vector3(-0.025f, 0.04f, 0.085f);
                    CellAssets.Tint(shine.GetComponent<Renderer>(), new Color(1.4f, 1.4f, 1.4f));
                    v.anim = PartVisual.Anim.Stalk;
                    v.phase = Random.value * 6f;
                    break;
                }
                case "eye":
                case "eye_brown":
                {
                    var white = Piece(t, "white", Ball("eyeWhite", 10, 6), new Color(0.97f, 0.97f, 0.94f));
                    white.localScale = Vector3.one * 0.17f;
                    var iris = Piece(t, "iris", Ball("eyeIris", 8, 5), c);
                    iris.localScale = new Vector3(0.11f, 0.11f, 0.05f);
                    iris.localPosition = new Vector3(0f, 0f, 0.135f);
                    var pupil = Piece(t, "pupil", Ball("eyePupil", 8, 5), new Color(0.03f, 0.04f, 0.05f));
                    pupil.localScale = new Vector3(0.06f, 0.06f, 0.03f);
                    pupil.localPosition = new Vector3(0f, 0f, 0.17f);
                    var shine = Piece(t, "shine", Ball("eyeShine", 6, 4), Color.white, CellAssets.glow);
                    shine.localScale = Vector3.one * 0.022f;
                    shine.localPosition = new Vector3(-0.03f, 0.04f, 0.185f);
                    CellAssets.Tint(shine.GetComponent<Renderer>(), new Color(1.4f, 1.4f, 1.4f));
                    break;
                }
            }
            return root;
        }
    }
}
