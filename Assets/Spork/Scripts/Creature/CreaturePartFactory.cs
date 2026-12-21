using System.Collections.Generic;
using Spork.Cell;
using Spork.Fish;
using UnityEngine;

namespace Spork.Creature
{
    /// Builds the low-poly models of the land creature's parts in code, in the same look as the fish parts. Each part
    /// points out along its +Z (away from the body); for parts on the back, sides and belly +Y points toward the head,
    /// and for the mouth and tail +Y points up. Flat pieces lie in the part's Y-Z plane. Parts that came from the fish
    /// (eyes, snout, fangs, spines, ink sack, bulb) reuse the fish models.
    public static class CreaturePartFactory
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

        public static Mesh Ball(string key, int lon = 8, int lat = 5) => MeshKit.Cached("cball" + key, b => MeshKit.Sphere(b, Matrix4x4.identity, lon, lat));
        public static Mesh ConeMesh(string key, int sides, float r0, float h, float r1 = 0f) => MeshKit.Cached("ccone" + key, b => MeshKit.Cone(b, Matrix4x4.identity, sides, r0, h, r1));

        /// A horn-like cone that curls toward +Y as it goes out along +Z.
        static Mesh Curl(string key, int rings, float r0, float length, float bend) => MeshKit.Cached("ccurl" + key, b =>
        {
            const int sides = 6;
            var centres = new Vector3[rings + 1];
            var dirs = new Vector3[rings + 1];
            var p = Vector3.zero;
            for (int i = 0; i <= rings; i++)
            {
                float k = i / (float)rings;
                float a = bend * k * Mathf.Deg2Rad;
                dirs[i] = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a));
                centres[i] = p;
                p += dirs[i] * length / rings;
            }
            Vector3[] Ring(int i)
            {
                float r = r0 * (1f - i / (float)rings) + 0.004f;
                var d = dirs[i];
                var side = Vector3.right;
                var up = Vector3.Cross(d, side).normalized;
                var ring = new Vector3[sides];
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides;
                    ring[j] = centres[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
                }
                return ring;
            }
            var prev = Ring(0);
            for (int i = 1; i <= rings; i++)
            {
                var cur = Ring(i);
                var inside = (centres[i] + centres[i - 1]) * 0.5f;
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    b.TriOut(prev[j], cur[j], cur[j1], inside);
                    b.TriOut(prev[j], cur[j1], prev[j1], inside);
                }
                prev = cur;
            }
            var tip = centres[rings] + dirs[rings] * 0.02f;
            for (int j = 0; j < sides; j++) b.TriOut(prev[j], prev[(j + 1) % sides], tip, centres[rings]);
        });

        static readonly Vector2[] CrestOutline =
        {
            new Vector2(0f, 0f), new Vector2(0.22f, 0f), new Vector2(0.2f, 0.2f), new Vector2(0.1f, 0.42f), new Vector2(0.02f, 0.3f),
            new Vector2(-0.06f, 0.5f), new Vector2(-0.12f, 0.34f), new Vector2(-0.2f, 0.42f), new Vector2(-0.26f, 0.2f), new Vector2(-0.3f, 0f),
        };
        static readonly Vector2[] WingSmall =
        {
            new Vector2(0f, 0f), new Vector2(0.14f, 0f), new Vector2(0.12f, 0.3f), new Vector2(0.02f, 0.52f), new Vector2(-0.12f, 0.46f),
            new Vector2(-0.16f, 0.3f), new Vector2(-0.18f, 0.12f), new Vector2(-0.12f, 0f),
        };
        static readonly Vector2[] WingBig =
        {
            new Vector2(0f, 0f), new Vector2(0.2f, 0f), new Vector2(0.2f, 0.4f), new Vector2(0.1f, 0.8f), new Vector2(0f, 0.98f),
            new Vector2(-0.12f, 0.8f), new Vector2(-0.2f, 0.62f), new Vector2(-0.3f, 0.42f), new Vector2(-0.34f, 0.2f), new Vector2(-0.22f, 0f),
        };
        static readonly Vector2[] Feather =
        {
            new Vector2(0f, 0f), new Vector2(0.03f, 0.05f), new Vector2(0.07f, 0.3f), new Vector2(0.05f, 0.56f), new Vector2(0f, 0.66f),
            new Vector2(-0.05f, 0.56f), new Vector2(-0.07f, 0.3f), new Vector2(-0.03f, 0.05f),
        };

        static Vector2[] Fan(int scallops, float r0, float r1, float from, float to)
        {
            var pts = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.06f, 0f) };
            int n = scallops * 2;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? r0 : r1;
                pts.Add(new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r));
            }
            pts.Add(new Vector2(-0.06f, 0f));
            return pts.ToArray();
        }
        static readonly Vector2[] FrillOutline = Fan(4, 0.4f, 0.31f, 60f, -60f);

        static void Flat(Transform parent, string key, Vector2[] outline, Color c, int[] rays = null)
        {
            Piece(parent, "membrane", FishPartFactory.Fin("c" + key, outline), Light(c, 0.12f));
            if (rays == null) return;
            var mesh = MeshKit.Cached("crays" + key, b =>
            {
                var o = outline[0];
                foreach (int i in rays)
                {
                    var tip = outline[i];
                    var dir = (tip - o).normalized;
                    var side = new Vector2(-dir.y, dir.x) * 0.012f;
                    foreach (float x in new[] { 0.004f, -0.004f })
                    {
                        var a = new Vector3(x, o.x + side.x, o.y + side.y);
                        var cc = new Vector3(x, o.x - side.x, o.y - side.y);
                        var t = new Vector3(x, tip.x * 0.94f, tip.y * 0.94f);
                        b.Tri(a, t, cc);
                        b.Tri(a, cc, t);
                    }
                }
            });
            Piece(parent, "rays", mesh, Dark(c, 0.62f));
        }

        /// A copy of a fish part's model, in this part's colour.
        static GameObject FromFish(CreaturePartDef def, Transform parent, bool mirrored, Color body)
        {
            var f = FishPartCatalog.Get(def.fishModel);
            var copy = new FishPartDef { id = f.id, name = f.name, group = f.group, cellModel = f.cellModel, color = def.color, mount = f.mount };
            var go = FishPartFactory.Build(copy, parent, mirrored, body);
            go.name = def.id;
            return go;
        }

        public static GameObject Build(CreaturePartDef def, Transform parent, bool mirrored = false, Color? bodyColor = null)
        {
            var body = bodyColor ?? def.color;
            body.a = 1f;
            if (def.fishModel != null) return FromFish(def, parent, mirrored, body);

            var root = new GameObject(def.id);
            root.transform.SetParent(parent, false);
            var v = root.AddComponent<FishPartVisual>();
            v.phase = Random.value * 10f;
            v.mirrored = mirrored;
            var c = def.color;
            var t = root.transform;
            switch (def.model ?? def.id)
            {
                case "beak":
                {
                    var upper = Piece(t, "upper beak", ConeMesh("beakUp", 6, 0.13f, 0.3f, 0.02f), c);
                    upper.localPosition = new Vector3(0f, 0.03f, -0.02f);
                    upper.localRotation = Quaternion.Euler(8f, 0f, 0f);
                    upper.localScale = new Vector3(1.15f, 0.7f, 1f);
                    var lower = Pivot(t, "lower beak", new Vector3(0f, -0.03f, -0.02f), Vector3.zero);
                    var lb = Piece(lower, "m", ConeMesh("beakLow", 6, 0.11f, 0.24f, 0.02f), Dark(c, 0.78f));
                    lb.localRotation = Quaternion.Euler(-6f, 0f, 0f);
                    lb.localScale = new Vector3(1.1f, 0.6f, 1f);
                    v.joints.Add(lower);
                    v.anim = FishPartVisual.Anim.Bite;
                    break;
                }
                case "horn":
                {
                    // Points up off the back and curls forward toward the head (+Y).
                    var h = Piece(t, "horn", Curl("horn", 6, 0.08f, 0.42f, 55f), c);
                    h.localPosition = new Vector3(0f, 0f, -0.02f);
                    Piece(t, "base", Ball("hornBase", 7, 4), Dark(c, 0.8f)).localScale = new Vector3(0.11f, 0.11f, 0.05f);
                    break;
                }
                case "tailclub":
                {
                    Piece(t, "handle", ConeMesh("clubHandle", 6, 0.07f, 0.2f, 0.06f), Dark(c, 0.85f));
                    var knob = Piece(t, "knob", MeshKit.Cached("clubKnob", b => MeshKit.Sphere(b, Matrix4x4.identity, 8, 5, 0.16f, 7)), c);
                    knob.localPosition = new Vector3(0f, 0f, 0.27f);
                    knob.localScale = new Vector3(0.17f, 0.15f, 0.15f);
                    var stud = ConeMesh("clubStud", 4, 0.035f, 0.08f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f;
                        var dir = Quaternion.Euler(0f, 0f, a) * Quaternion.Euler(-60f, 0f, 0f) * Vector3.forward;
                        Piece(t, "stud", stud, Light(c, 0.4f)).SetLocalPositionAndRotation(new Vector3(0f, 0f, 0.27f) + dir * 0.13f, Quaternion.LookRotation(dir));
                    }
                    break;
                }
                case "crest":
                {
                    var j = Pivot(t, "crest", Vector3.zero, Vector3.zero);
                    Flat(j, "crest", CrestOutline, c, new[] { 3, 5, 7 });
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Bulb;
                    break;
                }
                case "frill":
                {
                    // Stands up across the neck (turned a quarter round from the fins' usual flat plane).
                    var j = Pivot(t, "frill", Vector3.zero, new Vector3(0f, 0f, 90f));
                    Flat(j, "frill", FrillOutline, c, new[] { 2, 4, 6, 8, 10 });
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "plume":
                {
                    // Three long feathers fanning up and back off the tail.
                    for (int i = 0; i < 3; i++)
                    {
                        var j = Pivot(t, "feather", Vector3.zero, new Vector3(-28f - i * 18f, 0f, 0f));
                        Flat(j, "feather", Feather, i == 1 ? c : Dark(c, 0.85f), new[] { 4 });
                        j.localScale = Vector3.one * (i == 1 ? 1.15f : 0.95f);
                        v.joints.Add(j);
                    }
                    v.anim = FishPartVisual.Anim.Tail;
                    break;
                }
                case "wings_small":
                case "wings_big":
                {
                    bool big = def.id == "wings_big";
                    // Raised and swept back, so they read as wings from the side (a left wing is the mirror image).
                    var j = Pivot(t, "wing", Vector3.zero, new Vector3(28f, mirrored ? -38f : 38f, 0f));
                    Flat(j, def.id, big ? WingBig : WingSmall, c, big ? new[] { 3, 4, 5, 7 } : new[] { 3, 4, 5 });
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "eye_green":
                case "eye_reptile":
                {
                    // A white ball with a coloured iris, and a round or slit pupil, looking out along +Z.
                    var white = Piece(t, "white", Ball("eyeWhite", 10, 6), new Color(0.97f, 0.97f, 0.94f));
                    white.localScale = Vector3.one * 0.17f;
                    var iris = Piece(t, "iris", Ball("eyeIris", 8, 5), c);
                    iris.localScale = new Vector3(0.11f, 0.11f, 0.05f);
                    iris.localPosition = new Vector3(0f, 0f, 0.135f);
                    // The slit stands upright: across the body's length (+Y is toward the head, so it runs along X).
                    var pupil = Piece(t, "pupil", Ball("eyePupil", 8, 5), new Color(0.03f, 0.04f, 0.05f));
                    pupil.localScale = def.slit ? new Vector3(0.085f, 0.022f, 0.03f) : new Vector3(0.06f, 0.06f, 0.03f);
                    pupil.localPosition = new Vector3(0f, 0f, 0.17f);
                    var shine = Piece(t, "shine", Ball("eyeShine", 6, 4), Color.white, CellAssets.glow);
                    shine.localScale = Vector3.one * 0.022f;
                    shine.localPosition = new Vector3(-0.03f, 0.04f, 0.185f);
                    CellAssets.Tint(shine.GetComponent<Renderer>(), new Color(1.4f, 1.4f, 1.4f));
                    break;
                }
                case "arms":
                {
                    // An arm hanging down from the shoulder with its hand reaching forward. "swing" turns the whole
                    // arm up and forward to pick fruit. Down is -X on the right side and +X on the left (mirrored).
                    var down = mirrored ? Vector3.right : Vector3.left;
                    var swing = Pivot(t, "swing", Vector3.zero, Vector3.zero);
                    var col = Dark(body, 0.92f);
                    var bone = MeshKit.Cached("legBone", b => MeshKit.Cone(b, Matrix4x4.identity, 7, 1f, 1f, 0.75f));
                    var shoulder = new Vector3(0f, 0f, 0.02f);
                    var elbow = shoulder + Vector3.forward * 0.06f + down * 0.24f - Vector3.up * 0.04f;
                    var wrist = elbow + down * 0.06f + Vector3.up * 0.22f;
                    void Bone(Vector3 a, Vector3 b2, float r)
                    {
                        var p = Piece(swing, "bone", bone, col);
                        p.SetLocalPositionAndRotation(a, Quaternion.LookRotation(b2 - a, Vector3.forward));
                        p.localScale = new Vector3(r, r, (b2 - a).magnitude);
                    }
                    Piece(swing, "shoulder", Ball("joint", 8, 5), col).localScale = Vector3.one * 0.075f;
                    Bone(shoulder, elbow, 0.05f);
                    var el = Piece(swing, "elbow", Ball("joint", 8, 5), Dark(col, 0.88f));
                    el.localPosition = elbow;
                    el.localScale = Vector3.one * 0.05f;
                    Bone(elbow, wrist, 0.04f);
                    var hand = Pivot(swing, "hand", wrist, Vector3.zero);
                    Piece(hand, "palm", Ball("palm", 8, 5), col).localScale = new Vector3(0.07f, 0.06f, 0.05f);
                    for (int i = -1; i <= 1; i++)
                    {
                        var finger = Piece(hand, "finger", ConeMesh("finger", 5, 0.018f, 0.08f, 0.008f), Light(col, 0.15f));
                        finger.SetLocalPositionAndRotation(new Vector3(0f, 0.03f, i * 0.025f), Quaternion.LookRotation(Vector3.up + new Vector3(0f, 0f, i * 0.35f), Vector3.forward));
                    }
                    break;
                }
                default:
                    Piece(t, "blob", Ball("blob"), c).localScale = Vector3.one * 0.12f;
                    break;
            }
            return root;
        }

        /// A bent leg on its own (hip ball, thigh, knee, shin and a plain foot), for the editor's list and while one is being dragged.
        public static GameObject LegModel(Transform parent, Color legColor)
        {
            var root = new GameObject("leg");
            root.transform.SetParent(parent, false);
            var hip = new Vector3(0f, 0.62f, 0f);
            var knee = new Vector3(0f, 0.34f, 0.12f);
            var foot = new Vector3(0f, 0.02f, 0f);
            var bone = MeshKit.Cached("legBone", b => MeshKit.Cone(b, Matrix4x4.identity, 7, 1f, 1f, 0.75f));
            Piece(root.transform, "hip", Ball("joint", 8, 5), legColor).SetLocalPositionAndRotation(hip, Quaternion.identity);
            root.transform.GetChild(0).localScale = Vector3.one * 0.11f;
            var thigh = Piece(root.transform, "thigh", bone, legColor);
            thigh.SetLocalPositionAndRotation(hip, Quaternion.LookRotation(knee - hip));
            thigh.localScale = new Vector3(0.09f, 0.09f, (knee - hip).magnitude);
            var k = Piece(root.transform, "knee", Ball("joint", 8, 5), Dark(legColor, 0.85f));
            k.localPosition = knee;
            k.localScale = Vector3.one * 0.085f;
            var shin = Piece(root.transform, "shin", bone, legColor);
            shin.SetLocalPositionAndRotation(knee, Quaternion.LookRotation(foot - knee));
            shin.localScale = new Vector3(0.07f, 0.07f, (foot - knee).magnitude);
            Foot("foot_plain", root.transform, legColor, 1.1f).transform.localPosition = foot;
            return root;
        }

        /// The foot on the end of a leg. +Z points forward (the way the creature walks), +Y up; the sole is at y = 0.
        public static GameObject Foot(string footId, Transform parent, Color legColor, float size)
        {
            var def = CreaturePartCatalog.Get(footId) ?? CreaturePartCatalog.Get("foot_plain");
            var root = new GameObject(def.id);
            root.transform.SetParent(parent, false);
            var t = Pivot(root.transform, "size", Vector3.zero, Vector3.zero);
            t.localScale = Vector3.one * size;
            var c = def.color;
            switch (def.id)
            {
                case "foot_hoof":
                {
                    var hoof = Piece(t, "hoof", ConeMesh("hoof", 7, 0.1f, 0.12f, 0.075f), c);
                    hoof.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                    Piece(t, "split", ConeMesh("hoofSplit", 3, 0.012f, 0.1f), Dark(c, 0.5f)).SetLocalPositionAndRotation(new Vector3(0f, 0.005f, 0.095f), Quaternion.Euler(-90f, 0f, 0f));
                    break;
                }
                case "foot_spring":
                {
                    var pad = Piece(t, "pad", Ball("springPad", 8, 4), Dark(legColor, 0.8f));
                    pad.localScale = new Vector3(0.12f, 0.04f, 0.15f);
                    pad.localPosition = new Vector3(0f, 0.035f, 0.03f);
                    var ring = ConeMesh("springRing", 8, 0.075f, 0.025f, 0.075f);
                    for (int i = 0; i < 3; i++)
                    {
                        var r = Piece(t, "coil", ring, i % 2 == 0 ? c : Light(c, 0.3f));
                        r.SetLocalPositionAndRotation(new Vector3(0f, 0.08f + i * 0.04f, 0f), Quaternion.Euler(-90f + (i % 2 == 0 ? 8f : -8f), 0f, 0f));
                    }
                    break;
                }
                case "foot_claw":
                {
                    var pad = Piece(t, "pad", Ball("clawPad", 8, 4), Dark(legColor, 0.85f));
                    pad.localScale = new Vector3(0.11f, 0.05f, 0.12f);
                    pad.localPosition = new Vector3(0f, 0.045f, 0f);
                    var talon = Curl("talon", 4, 0.03f, 0.14f, -70f);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (i - 1) * 25f;
                        var tl = Piece(t, "talon", talon, c);
                        tl.SetLocalPositionAndRotation(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.06f, 0.08f), Quaternion.Euler(-20f, a, 0f));
                    }
                    break;
                }
                default:
                {
                    var pad = Piece(t, "pad", Ball("plainFoot", 8, 4), Dark(legColor, 0.85f));
                    pad.localScale = new Vector3(0.1f, 0.05f, 0.14f);
                    pad.localPosition = new Vector3(0f, 0.045f, 0.03f);
                    for (int i = 0; i < 3; i++)
                    {
                        var toe = Piece(t, "toe", Ball("toe", 6, 4), Dark(legColor, 0.75f));
                        toe.localScale = Vector3.one * 0.035f;
                        toe.localPosition = new Vector3((i - 1) * 0.05f, 0.03f, 0.15f);
                    }
                    break;
                }
            }
            return root;
        }
    }
}
