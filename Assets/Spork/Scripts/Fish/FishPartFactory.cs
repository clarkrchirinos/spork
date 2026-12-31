using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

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
        float finPhase, lastFinTime = float.NegativeInfinity;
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
                    // Integrate the fin beat. Multiplying elapsed game time by a changing
                    // speed made the entire fin jump when the swimmer accelerated.
                    float rate = 2.2f + 3.5f * swim;
                    float dt = raw - lastFinTime;
                    finPhase = dt < 0f || dt > 0.5f ? t * rate : finPhase + dt * rate;
                    lastFinTime = raw;
                    for (int i = 0; i < joints.Count; i++)
                    {
                        float a = Mathf.Sin(finPhase + i * 0.5f) * (10f + 14f * swim);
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

    /// Builds the smooth, rounded models of the fish parts in code. Each part points out along its +Z (away from the body);
    /// for parts on the back and sides +Y points toward the head, and for the mouth and tail +Y points up.
    /// Flat fins lie in the part's Y-Z plane.
    public static class FishPartFactory
    {
        static Color Dark(Color c, float k = 0.6f) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static Color Light(Color c, float k = 0.35f) => Color.Lerp(c, Color.white, k);

        /// A sculpted piece (made once for each key): skin in the fish's own colours, and paint in colours of its own.
        static Transform Model(Transform parent, string name, string key, Material skin, System.Action<Sculpt> build)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Sculpt.Cached("fish " + key, build);
            go.AddComponent<MeshRenderer>().sharedMaterial = skin;
            return go.transform;
        }

        static Ink Paint(Color c, float shine = 0.6f) => Ink.Paint(c.linear, shine);
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 Q(float a, float b) => new Vector2(a, b);
        static readonly Color Ivory = new Color(0.98f, 0.95f, 0.86f), Gum = new Color(0.45f, 0.12f, 0.17f), Pink = new Color(0.93f, 0.5f, 0.52f), Night = new Color(0.1f, 0.04f, 0.07f);
        /// Rounded skin: pale below, the back's colour above.
        static System.Func<Vector3, Ink> Skin(float second = 0f) => d => Ink.Skin(Mathf.Clamp(-d.y * 1.1f, -0.6f, 0.9f), 0f, second);

        static void Tooth(Sculpt s, Vector3 at, Vector3 to, float r) =>
            s.Tube(new[] { at, Vector3.Lerp(at, to, 0.55f) + P(0f, 0f, r * 0.3f), to }, new[] { r, r * 0.72f, r * 0.08f }, (k, o) => Paint(Color.Lerp(Dark(Ivory, 0.88f), Ivory, k), 0.85f), 7, 3);

        /// A fin of skin stretched between ribs: the fish's second colour at the root, the fin's own colour toward the edge.
        static void FinModel(Transform parent, string key, Material skin, Color c, (Vector2, Vector2)[] ribs, float dip, float ribSize) =>
            Model(parent, "membrane", key, skin, s =>
            {
                // A little cupped, so the light plays across it.
                s.Fin(ribs, dip, c.linear, Light(c, 0.3f).linear, Paint(Dark(c, 0.62f), 0.5f), ribSize, 0.62f);
            });

        /// Ribs fanning from a line of roots (y from y0 to y1, at z = 0) out to the given tips.
        static (Vector2, Vector2)[] Ribs(float y0, float y1, params Vector2[] tips)
        {
            var r = new (Vector2, Vector2)[tips.Length];
            for (int i = 0; i < tips.Length; i++) r[i] = (new Vector2(Mathf.Lerp(y0, y1, i / (tips.Length - 1f)), -0.02f), tips[i]);
            return r;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }

        public static GameObject Build(FishPartDef def, Transform parent, bool mirrored = false, Color? bodyColor = null, BodyTexture texture = BodyTexture.Smooth)
        {
            var root = new GameObject(def.id);
            root.transform.SetParent(parent, false);
            var v = root.AddComponent<FishPartVisual>();
            v.phase = Random.value * 10f;
            v.mirrored = mirrored;
            // Mouths are the same colour as the body they grow from.
            var body = bodyColor ?? (def.group == FishPartGroup.Mouth ? def.color : new Color(0.45f, 0.86f, 0.74f));
            body.a = 1f;
            var skin = FishSkins.Of(body, texture);
            var c = def.color;
            var t = root.transform;

            if (def.cellModel != null)
            {
                var cellDef = PartCatalog.Get(def.cellModel);
                var model = PartFactory.Build(cellDef, t, mirrored, body);
                model.transform.localScale = Vector3.one * 0.85f;
                if (def.mount == FishPartDef.Mount.Side)
                {
                    // On the sides, up is +X on the right and -X on the left. Turned a little forward, to look where it's going,
                    // and sunk a little into the head.
                    model.transform.localRotation = Quaternion.LookRotation(Vector3.forward, mirrored ? Vector3.left : Vector3.right) * Quaternion.Euler(0f, mirrored ? 11f : -11f, 0f);
                    model.transform.localPosition = new Vector3(0f, 0f, -0.035f);
                }
                v.cellPart = model.GetComponent<PartVisual>();
                v.anim = FishPartVisual.Anim.CellPart;
                return root;
            }

            switch (def.id)
            {
                case "lips":
                {
                    // Two full, soft lips round a small mouth, on a rounded muzzle.
                    Model(t, "muzzle", "lipsMuzzle", skin, s =>
                    {
                        s.Ball(P(0f, 0f, -0.05f), P(0.2f, 0.13f, 0.12f), Skin(), 18, 11);
                        s.Ball(P(0f, -0.002f, 0.06f), P(0.12f, 0.03f, 0.03f), Paint(Night, 0.3f), 12, 8);
                    });
                    Mesh Lip(bool upper) => Sculpt.Cached("fish lip" + upper, s =>
                    {
                        float m = upper ? 1f : -1f, thick = upper ? 1f : 0.9f;
                        s.Tube(new[] { P(-0.17f, -0.045f * m, -0.02f), P(-0.11f, 0f, 0.07f), P(0f, 0.012f * m, 0.115f), P(0.11f, 0f, 0.07f), P(0.17f, -0.045f * m, -0.02f) },
                            new[] { 0.022f * thick, 0.05f * thick, 0.058f * thick, 0.05f * thick, 0.022f * thick }, (k, o) => Ink.Skin(upper ? -0.2f : 0.3f, 0f, upper ? 0.5f : 0.4f), 14, 6, 0.95f);
                    });
                    var top = Pivot(t, "top lip", new Vector3(0f, 0.045f, 0.01f), Vector3.zero);
                    CellAssets.Tint(Mouthful(top, Lip(true), skin), body);
                    var bot = Pivot(t, "bottom lip", new Vector3(0f, -0.048f, 0f), Vector3.zero);
                    CellAssets.Tint(Mouthful(bot, Lip(false), skin), body);
                    v.joints.Add(top);
                    v.joints.Add(bot);
                    v.anim = FishPartVisual.Anim.Gulp;
                    break;
                }
                case "fangs":
                {
                    Model(t, "upper jaw", "fangsUp", skin, s =>
                    {
                        s.Ball(P(0f, 0.045f, 0.03f), P(0.215f, 0.1f, 0.215f), Skin(), 20, 12);
                        s.Ball(P(0f, 0.0f, 0.03f), P(0.18f, 0.045f, 0.185f), Paint(Gum, 0.6f), 16, 9);
                        foreach (float m in new[] { -1f, 1f }) s.Ball(P(0.06f * m, 0.115f, 0.19f), P(0.014f, 0.014f, 0.014f), Paint(Night, 0.1f), 8, 6);
                        for (int i = 0; i < 7; i++)
                        {
                            float a = Mathf.Lerp(-74f, 74f, i / 6f) * Mathf.Deg2Rad;
                            bool fang = i == 1 || i == 5;
                            var at = P(Mathf.Sin(a) * 0.17f, -0.002f, 0.035f + Mathf.Cos(a) * 0.165f);
                            Tooth(s, at, at + P(0f, fang ? -0.105f : -0.06f, 0.008f), fang ? 0.023f : 0.017f);
                        }
                    });
                    var lower = Pivot(t, "lower jaw", new Vector3(0f, -0.02f, -0.06f), Vector3.zero);
                    CellAssets.Tint(Mouthful(lower, Sculpt.Cached("fish fangsLow", s =>
                    {
                        s.Ball(P(0f, -0.05f, 0.1f), P(0.2f, 0.075f, 0.22f), Skin(0.1f), 20, 12);
                        s.Ball(P(0f, 0f, 0.1f), P(0.165f, 0.035f, 0.185f), Paint(Gum, 0.6f), 16, 9);
                        s.Ball(P(0f, 0.02f, 0.13f), P(0.075f, 0.024f, 0.13f), Paint(Pink, 0.8f), 12, 8);
                        for (int i = 0; i < 6; i++)
                        {
                            float a = Mathf.Lerp(-62f, 62f, i / 5f) * Mathf.Deg2Rad;
                            var at = P(Mathf.Sin(a) * 0.16f, 0.004f, 0.1f + Mathf.Cos(a) * 0.17f);
                            Tooth(s, at, at + P(0f, i == 0 || i == 5 ? 0.09f : 0.055f, 0.004f), 0.017f);
                        }
                    }), skin), body);
                    v.joints.Add(lower);
                    v.anim = FishPartVisual.Anim.Bite;
                    break;
                }
                case "snout":
                {
                    Model(t, "snout", "snoutTrunk", skin, s =>
                    {
                        s.Tube(new[] { P(0f, 0f, -0.09f), P(0f, 0f, 0.06f), P(0f, 0f, 0.2f), P(0f, 0f, 0.345f) }, new[] { 0.185f, 0.135f, 0.09f, 0.078f }, (k, o) =>
                            Ink.Skin(Mathf.Clamp(-o.y * 1.1f, -0.6f, 0.9f), 0f, 0.35f * Mathf.SmoothStep(0f, 1f, k) + (Mathf.Repeat(k * 7f, 1f) < 0.3f && k > 0.35f ? 0.25f : 0f)), 18, 7, 1f, false);
                    });
                    var lip = Pivot(t, "lip", new Vector3(0f, 0f, 0.33f), Vector3.zero);
                    CellAssets.Tint(Mouthful(lip, Sculpt.Cached("fish snoutLip", s => s.Lathe(new[] { Q(-0.03f, 0.075f), Q(0.01f, 0.085f), Q(0.045f, 0.108f), Q(0.066f, 0.1f), Q(0.055f, 0.072f), Q(0.01f, 0.05f), Q(0f, 0f) },
                        k => k < 0.62f ? Ink.Skin(-0.1f, 0f, 0.35f + 0.25f * k) : Paint(Night, 0.3f), 20)), skin), body);
                    v.joints.Add(lip);
                    v.anim = FishPartVisual.Anim.Gulp;
                    break;
                }
                case "tailfin":
                {
                    var j = Pivot(t, "tail", new Vector3(0f, 0f, -0.04f), Vector3.zero);
                    FinModel(j, "tailfin", skin, c, Ribs(0.075f, -0.075f, Q(0.6f, 0.68f), Q(0.47f, 0.62f), Q(0.31f, 0.51f), Q(0.15f, 0.42f), Q(0f, 0.385f), Q(-0.15f, 0.42f), Q(-0.31f, 0.51f), Q(-0.47f, 0.62f), Q(-0.6f, 0.68f)), 0.07f, 0.013f);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Tail;
                    break;
                }
                case "sidefins":
                {
                    var j = Pivot(t, "fin", Vector3.zero, Vector3.zero);
                    FinModel(j, "sidefin", skin, c, Ribs(0.1f, -0.1f, Q(0.1f, 0.2f), Q(0.02f, 0.34f), Q(-0.1f, 0.43f), Q(-0.23f, 0.44f), Q(-0.33f, 0.36f), Q(-0.32f, 0.2f)), 0.09f, 0.011f);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "burstfin":
                {
                    var j = Pivot(t, "fin", Vector3.zero, Vector3.zero);
                    var tips = new Vector2[8];
                    for (int i = 0; i < tips.Length; i++)
                    {
                        float a = Mathf.Lerp(28f, -125f, i / 7f) * Mathf.Deg2Rad;
                        tips[i] = new Vector2(Mathf.Sin(a) * 0.42f, Mathf.Max(0.05f, 0.08f + Mathf.Cos(a) * 0.38f));
                    }
                    FinModel(j, "burstfin", skin, c, Ribs(0.09f, -0.1f, tips), 0.24f, 0.014f);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "backfin":
                {
                    var j = Pivot(t, "sail", Vector3.zero, Vector3.zero);
                    FinModel(j, "backfin", skin, c, Ribs(0.3f, -0.36f, Q(0.24f, 0.2f), Q(0.14f, 0.38f), Q(-0.01f, 0.48f), Q(-0.15f, 0.49f), Q(-0.28f, 0.4f), Q(-0.4f, 0.26f), Q(-0.48f, 0.12f)), 0.1f, 0.014f);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "spines":
                {
                    Model(t, "spines", "spines", skin, s =>
                    {
                        float[] h = { 0.32f, 0.42f, 0.28f };
                        for (int i = 0; i < 3; i++)
                        {
                            float y = 0.16f - i * 0.16f, l = h[i];
                            s.Ball(P(0f, y, 0f), P(0.06f, 0.07f, 0.04f), Ink.Skin(-0.4f, 0f, 0.5f), 12, 8);
                            // Curving back toward the tail, warm at the root and pale at the point.
                            s.Tube(new[] { P(0f, y, -0.02f), P(0f, y - l * 0.1f, l * 0.4f), P(0f, y - l * 0.3f, l * 0.75f), P(0f, y - l * 0.6f, l) }, new[] { 0.045f, 0.034f, 0.02f, 0.004f },
                                (k, o) => Paint(Color.Lerp(new Color(0.8f, 0.6f, 0.45f), c, Mathf.SmoothStep(0f, 1f, k * 1.6f)), 0.8f), 10, 4);
                        }
                    });
                    break;
                }
                case "inksack":
                {
                    var sack = Pivot(t, "sack", new Vector3(0f, -0.04f, 0.02f), Vector3.zero);
                    Model(sack, "m", "inkSack", skin, s =>
                    {
                        s.Ball(P(0f, 0f, 0f), P(0.17f, 0.24f, 0.13f), d => Paint(Color.Lerp(Dark(c, 0.55f), Light(c, 0.12f), d.z * 0.5f + 0.45f), 0.95f), 20, 13);
                        foreach (var (x, y, r) in new[] { (0.05f, 0.1f, 0.03f), (-0.06f, 0.03f, 0.024f), (0.07f, -0.05f, 0.022f), (-0.03f, -0.12f, 0.028f), (-0.04f, 0.15f, 0.018f) })
                            s.Ball(P(x, y, 0.13f * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / 0.0289f - y * y / 0.0576f))), P(r, r, r * 0.4f), Paint(Light(c, 0.4f), 0.9f), 10, 7);
                    });
                    Model(t, "nozzle", "inkNozzle", skin, s =>
                    {
                        s.at = Matrix4x4.TRS(P(0f, -0.23f, 0.02f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                        s.Lathe(new[] { Q(-0.03f, 0.075f), Q(0.05f, 0.045f), Q(0.12f, 0.036f), Q(0.15f, 0.05f), Q(0.148f, 0.034f), Q(0.12f, 0f) }, k => Paint(k > 0.8f ? Night : Dark(c, 0.75f)), 14);
                    });
                    v.joints.Add(sack);
                    v.anim = FishPartVisual.Anim.Ink;
                    break;
                }
                case "bulb":
                {
                    var j0 = Pivot(t, "stalk", Vector3.zero, new Vector3(-30f, 0f, 0f));
                    Model(j0, "m", "bulbStalk0", skin, s =>
                    {
                        s.Ball(Vector3.zero, P(0.06f, 0.06f, 0.045f), Ink.Skin(-0.4f, 0f, 0.4f), 12, 8);
                        s.Tube(new[] { Vector3.zero, P(0f, 0f, 0.15f), P(0f, 0f, 0.295f) }, new[] { 0.036f, 0.026f, 0.021f }, (k, o) => Ink.Skin(-0.4f, 0f, 0.4f + 0.4f * k), 10, 3);
                    });
                    var j1 = Pivot(j0, "stalk2", new Vector3(0f, 0f, 0.29f), new Vector3(-40f, 0f, 0f));
                    Model(j1, "m", "bulbStalk1", skin, s =>
                    {
                        s.Ball(Vector3.zero, 0.021f, Ink.Skin(-0.4f, 0f, 0.8f), 10, 7);
                        s.Tube(new[] { Vector3.zero, P(0f, 0f, 0.12f), P(0f, 0f, 0.22f) }, new[] { 0.021f, 0.016f, 0.024f }, (k, o) => Ink.Skin(-0.4f, 0f, 0.8f), 10, 3);
                        // A little cup holding the light.
                        s.Lathe(new[] { Q(0.18f, 0.02f), Q(0.22f, 0.07f), Q(0.27f, 0.105f), Q(0.265f, 0.085f), Q(0.22f, 0f) }, k => Ink.Skin(-0.4f, 0f, 0.8f), 16);
                    });
                    var ball = Model(j1, "bulb", "bulbBall", CellAssets.glow, s => s.Ball(Vector3.zero, 1f, Ink.Paint(Color.white), 18, 12));
                    ball.localScale = Vector3.one * 0.12f;
                    ball.localPosition = new Vector3(0f, 0f, 0.3f);
                    v.glow = ball.GetComponent<Renderer>();
                    v.glowColor = c;
                    CellAssets.Tint(v.glow, c * 1.4f);
                    v.joints.Add(j0);
                    v.joints.Add(j1);
                    v.anim = FishPartVisual.Anim.Bulb;
                    break;
                }
            }
            return root;
        }

        /// The piece of a mouth that moves.
        static Renderer Mouthful(Transform parent, Mesh mesh, Material skin)
        {
            var go = new GameObject("m");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = skin;
            return r;
        }
    }
}
