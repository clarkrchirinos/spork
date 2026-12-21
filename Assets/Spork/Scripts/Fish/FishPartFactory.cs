using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Fish
{
    /// The moving bits of one fish part.
    public class FishPartVisual : MonoBehaviour
    {
        public enum Anim { None, Bite, Gulp, Fin, Tail, Bulb, Ink, CellPart }

        public Anim anim;
        public readonly List<Transform> joints = new List<Transform>();
        public Renderer glow;
        public Color glowColor;
        public float phase;
        public bool mirrored;
        /// An eye borrowed from the cell stage animates itself.
        public PartVisual cellPart;

        public const float BiteTime = 0.35f, GulpTime = 0.45f, SquirtTime = 0.5f;
        public float actAt = -99f;
        readonly List<Quaternion> rest = new List<Quaternion>();

        public void Act(float now) => actAt = now;

        public void Animate(float t, float swim, float beat)
        {
            float raw = t;
            t += phase;
            if (rest.Count < joints.Count)
                for (int i = rest.Count; i < joints.Count; i++) rest.Add(joints[i].localRotation);
            switch (anim)
            {
                case Anim.Bite:
                {
                    float open = 6f + Mathf.Sin(t * 1.3f) * 2f;
                    float k = (raw - actAt) / BiteTime;
                    if (k >= 0f && k < 1f)
                    {
                        if (k < 0.35f) open = Mathf.Lerp(open, 34f, Mathf.SmoothStep(0f, 1f, k / 0.35f));
                        else if (k < 0.5f) { float s = (k - 0.35f) / 0.15f; open = Mathf.Lerp(34f, 0f, s * s); }
                        else open = Mathf.Lerp(0f, open, Mathf.SmoothStep(0f, 1f, (k - 0.5f) / 0.5f));
                    }
                    if (joints.Count > 0) joints[0].localRotation = rest[0] * Quaternion.Euler(open, 0f, 0f);
                    break;
                }
                case Anim.Gulp:
                {
                    float k = (raw - actAt) / GulpTime;
                    float swell = k >= 0f && k < 1f ? Mathf.Sin(k * Mathf.PI) * 0.45f : Mathf.Sin(t * 2f) * 0.03f;
                    foreach (var j in joints) j.localScale = new Vector3(1f + swell, 1f + swell, 1f - swell * 0.3f);
                    break;
                }
                case Anim.Fin:
                    // A slow paddle, quicker while swimming.
                    for (int i = 0; i < joints.Count; i++)
                    {
                        float a = Mathf.Sin(t * (2.2f + 3.5f * swim) + i * 0.5f) * (10f + 14f * swim);
                        joints[i].localRotation = rest[i] * Quaternion.Euler(0f, mirrored ? -a : a, 0f);
                    }
                    break;
                case Anim.Tail:
                    for (int i = 0; i < joints.Count; i++)
                        joints[i].localRotation = rest[i] * Quaternion.Euler(0f, Mathf.Sin(beat - 1.2f - i * 0.6f) * (10f + 12f * swim), 0f);
                    break;
                case Anim.Bulb:
                    for (int i = 0; i < joints.Count; i++)
                        joints[i].localRotation = rest[i] * Quaternion.Euler(Mathf.Sin(t * 1.4f + i) * 8f, 0f, Mathf.Sin(t * 0.9f + i) * 6f);
                    if (glow != null) CellAssets.Tint(glow, glowColor * (1.5f + Mathf.Sin(t * 2.5f) * 0.5f));
                    break;
                case Anim.Ink:
                {
                    float k = (raw - actAt) / SquirtTime;
                    float squeeze = k >= 0f && k < 1f ? Mathf.Sin(k * Mathf.PI) * 0.35f : Mathf.Sin(t * 1.5f) * 0.03f;
                    if (joints.Count > 0) joints[0].localScale = new Vector3(1f - squeeze, 1f - squeeze, 1f + squeeze * 0.5f);
                    break;
                }
                case Anim.CellPart:
                    if (cellPart != null) cellPart.Animate(raw, swim, beat);
                    break;
            }
        }
    }

    /// Builds the low-poly models of the fish parts in code. Each part points out along its +Z (away from the body);
    /// for parts on the back and sides +Y points toward the head, and for the mouth and tail +Y points up.
    /// Flat fins lie in the part's Y-Z plane.
    public static class FishPartFactory
    {
        static Color Dark(Color c, float k = 0.6f) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static Color Light(Color c, float k = 0.35f) => Color.Lerp(c, Color.white, k);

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

        static Mesh Ball(string key, int lon = 8, int lat = 5) => MeshKit.Cached("fball" + key, b => MeshKit.Sphere(b, Matrix4x4.identity, lon, lat));
        static Mesh ConeMesh(string key, int sides, float r0, float h, float r1 = 0f) => MeshKit.Cached("fcone" + key, b => MeshKit.Cone(b, Matrix4x4.identity, sides, r0, h, r1));

        /// A flat, two-sided fin from an outline in the Y-Z plane (x = 0), fanned from its first point.
        public static Mesh Fin(string key, Vector2[] outline) => MeshKit.Cached("fin" + key, b =>
        {
            var o = new Vector3(0f, outline[0].x, outline[0].y);
            for (int i = 1; i < outline.Length - 1; i++)
            {
                var p = new Vector3(0f, outline[i].x, outline[i].y);
                var q = new Vector3(0f, outline[i + 1].x, outline[i + 1].y);
                b.Tri(o, p, q);
                b.Tri(o, q, p);
            }
        });

        /// Thin darker rays from the fin's root out to some of its outline points, sitting just off both faces.
        static Mesh Rays(string key, Vector2[] outline, int[] tips) => MeshKit.Cached("rays" + key, b =>
        {
            var o = new Vector2(outline[0].x, outline[0].y);
            foreach (int i in tips)
            {
                var tip = outline[i];
                var dir = (tip - o).normalized;
                var side = new Vector2(-dir.y, dir.x) * 0.012f;
                foreach (float x in new[] { 0.004f, -0.004f })
                {
                    var a = new Vector3(x, o.x + side.x, o.y + side.y);
                    var c = new Vector3(x, o.x - side.x, o.y - side.y);
                    var t = new Vector3(x, tip.x * 0.94f, tip.y * 0.94f);
                    // Both windings: whichever faces the camera shows (the other is hidden behind the fin).
                    b.Tri(a, t, c);
                    b.Tri(a, c, t);
                }
            }
        });

        static void FinWithRays(Transform parent, string key, Vector2[] outline, int[] rays, Color c)
        {
            Piece(parent, "membrane", Fin(key, outline), Light(c, 0.15f));
            Piece(parent, "rays", Rays(key, outline, rays), Dark(c, 0.62f));
        }

        static readonly Vector2[] TailOutline =
        {
            new Vector2(0f, 0f), new Vector2(0.1f, 0f), new Vector2(0.34f, 0.32f), new Vector2(0.56f, 0.66f), new Vector2(0.3f, 0.52f),
            new Vector2(0f, 0.34f), new Vector2(-0.3f, 0.52f), new Vector2(-0.56f, 0.66f), new Vector2(-0.34f, 0.32f), new Vector2(-0.1f, 0f),
        };
        static readonly Vector2[] SideOutline =
        {
            new Vector2(0f, 0f), new Vector2(0.1f, 0f), new Vector2(0.08f, 0.16f), new Vector2(-0.04f, 0.34f), new Vector2(-0.2f, 0.42f),
            new Vector2(-0.32f, 0.36f), new Vector2(-0.28f, 0.18f), new Vector2(-0.14f, 0f),
        };
        static readonly Vector2[] BackOutline =
        {
            new Vector2(0f, 0f), new Vector2(0.3f, 0f), new Vector2(0.2f, 0.22f), new Vector2(0.06f, 0.42f), new Vector2(-0.14f, 0.48f),
            new Vector2(-0.3f, 0.3f), new Vector2(-0.38f, 0.12f), new Vector2(-0.42f, 0f),
        };

        static Vector2[] Frill()
        {
            // A fan with five scallops round its edge.
            var pts = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.08f, 0f) };
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.Lerp(20f, -150f, i / 10f) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? 0.42f : 0.33f;
                pts.Add(new Vector2(Mathf.Sin(a) * r * 0.9f, Mathf.Cos(a) * r));
            }
            pts.Add(new Vector2(-0.12f, 0f));
            return pts.ToArray();
        }
        static readonly Vector2[] FrillOutline = Frill();

        public static GameObject Build(FishPartDef def, Transform parent, bool mirrored = false, Color? bodyColor = null)
        {
            var root = new GameObject(def.id);
            root.transform.SetParent(parent, false);
            var v = root.AddComponent<FishPartVisual>();
            v.phase = Random.value * 10f;
            v.mirrored = mirrored;
            // Mouths are the same colour as the body they grow from.
            var c = def.group == FishPartGroup.Mouth && bodyColor.HasValue ? new Color(bodyColor.Value.r, bodyColor.Value.g, bodyColor.Value.b, 1f) : def.color;
            var t = root.transform;

            if (def.cellModel != null)
            {
                var cellDef = PartCatalog.Get(def.cellModel);
                var model = PartFactory.Build(cellDef, t);
                model.transform.localScale = Vector3.one * 0.85f;
                v.cellPart = model.GetComponent<PartVisual>();
                v.anim = FishPartVisual.Anim.CellPart;
                return root;
            }

            switch (def.id)
            {
                case "lips":
                {
                    var top = Pivot(t, "top lip", new Vector3(0f, 0.055f, 0.02f), Vector3.zero);
                    Piece(top, "m", Ball("lip", 8, 5), c).localScale = new Vector3(0.2f, 0.075f, 0.13f);
                    var bot = Pivot(t, "bottom lip", new Vector3(0f, -0.055f, 0.02f), Vector3.zero);
                    Piece(bot, "m", Ball("lip", 8, 5), Dark(c, 0.85f)).localScale = new Vector3(0.18f, 0.07f, 0.12f);
                    Piece(t, "mouth", Ball("hole", 6, 4), new Color(0.12f, 0.05f, 0.08f)).localScale = new Vector3(0.12f, 0.03f, 0.1f);
                    v.joints.Add(top);
                    v.joints.Add(bot);
                    v.anim = FishPartVisual.Anim.Gulp;
                    break;
                }
                case "fangs":
                {
                    var upper = Piece(t, "upper jaw", Ball("jawUp", 8, 5), c);
                    upper.localScale = new Vector3(0.22f, 0.08f, 0.2f);
                    upper.localPosition = new Vector3(0f, 0.04f, 0.06f);
                    var lower = Pivot(t, "lower jaw", new Vector3(0f, -0.02f, -0.06f), Vector3.zero);
                    var lj = Piece(lower, "m", Ball("jawLow", 8, 5), Dark(c, 0.8f));
                    lj.localScale = new Vector3(0.2f, 0.07f, 0.2f);
                    lj.localPosition = new Vector3(0f, -0.03f, 0.13f);
                    var tooth = ConeMesh("tooth", 4, 0.022f, 0.07f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = Mathf.Lerp(-60f, 60f, i / 4f) * Mathf.Deg2Rad;
                        var pos = new Vector3(Mathf.Sin(a) * 0.15f, 0f, 0.07f + Mathf.Cos(a) * 0.14f);
                        Piece(t, "top tooth", tooth, new Color(0.97f, 0.96f, 0.9f)).SetLocalPositionAndRotation(pos + new Vector3(0f, 0.02f, 0f), Quaternion.Euler(90f, 0f, 0f));
                        var lt = Piece(lower, "bottom tooth", tooth, new Color(0.97f, 0.96f, 0.9f));
                        lt.SetLocalPositionAndRotation(pos + new Vector3(0f, -0.03f, 0.06f), Quaternion.Euler(-90f, 0f, 0f));
                    }
                    v.joints.Add(lower);
                    v.anim = FishPartVisual.Anim.Bite;
                    break;
                }
                case "snout":
                {
                    Piece(t, "snout", ConeMesh("snout", 8, 0.15f, 0.34f, 0.075f), c);
                    var lip = Pivot(t, "lip", new Vector3(0f, 0f, 0.33f), Vector3.zero);
                    Piece(lip, "m", ConeMesh("snoutLip", 8, 0.095f, 0.06f, 0.1f), Dark(c, 0.75f));
                    v.joints.Add(lip);
                    v.anim = FishPartVisual.Anim.Gulp;
                    break;
                }
                case "tailfin":
                {
                    var j = Pivot(t, "tail", new Vector3(0f, 0f, -0.04f), Vector3.zero);
                    FinWithRays(j, "tail", TailOutline, new[] { 2, 3, 5, 7, 8 }, c);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Tail;
                    break;
                }
                case "sidefins":
                {
                    var j = Pivot(t, "fin", Vector3.zero, Vector3.zero);
                    FinWithRays(j, "side", SideOutline, new[] { 3, 4, 5 }, c);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "burstfin":
                {
                    var j = Pivot(t, "fin", Vector3.zero, Vector3.zero);
                    FinWithRays(j, "frill", FrillOutline, new[] { 2, 4, 6, 8, 10, 12 }, c);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "backfin":
                {
                    var j = Pivot(t, "sail", Vector3.zero, Vector3.zero);
                    FinWithRays(j, "back", BackOutline, new[] { 2, 3, 4, 5, 6 }, c);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "spines":
                {
                    var spine = ConeMesh("spine", 5, 0.04f, 1f);
                    float[] h = { 0.3f, 0.4f, 0.26f };
                    for (int i = 0; i < 3; i++)
                    {
                        var s = Piece(t, "spine", spine, i == 1 ? c : Dark(c, 0.88f));
                        s.localPosition = new Vector3(0f, 0.16f - i * 0.16f, -0.01f);
                        s.localRotation = Quaternion.Euler(28f, 0f, 0f);
                        s.localScale = new Vector3(1f, 1f, h[i]);
                    }
                    break;
                }
                case "inksack":
                {
                    var sack = Pivot(t, "sack", new Vector3(0f, -0.04f, 0.02f), Vector3.zero);
                    Piece(sack, "m", Ball("ink", 9, 6), c).localScale = new Vector3(0.17f, 0.24f, 0.13f);
                    var noz = Piece(t, "nozzle", ConeMesh("inkNozzle", 6, 0.05f, 0.14f, 0.035f), Dark(c, 0.7f));
                    noz.localPosition = new Vector3(0f, -0.24f, 0.02f);
                    noz.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    v.joints.Add(sack);
                    v.anim = FishPartVisual.Anim.Ink;
                    break;
                }
                case "bulb":
                {
                    var j0 = Pivot(t, "stalk", Vector3.zero, new Vector3(-30f, 0f, 0f));
                    Piece(j0, "m", ConeMesh("bulbStalk0", 5, 0.03f, 0.3f, 0.022f), Dark(c, 0.55f));
                    var j1 = Pivot(j0, "stalk2", new Vector3(0f, 0f, 0.29f), new Vector3(-40f, 0f, 0f));
                    Piece(j1, "m", ConeMesh("bulbStalk1", 5, 0.022f, 0.26f, 0.015f), Dark(c, 0.55f));
                    var ball = Piece(j1, "bulb", Ball("bulb", 10, 6), c, CellAssets.glow);
                    ball.localScale = Vector3.one * 0.12f;
                    ball.localPosition = new Vector3(0f, 0f, 0.3f);
                    v.glow = ball.GetComponent<Renderer>();
                    v.glowColor = c;
                    v.joints.Add(j0);
                    v.joints.Add(j1);
                    v.anim = FishPartVisual.Anim.Bulb;
                    break;
                }
            }
            return root;
        }
    }
}
