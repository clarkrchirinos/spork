using System.Collections.Generic;
using Spork.Fish;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.Creature
{
    /// Builds the models of the land creature's parts in code: smooth, rounded shapes that share the creature's skin.
    /// Each part points out along its +Z (away from the body); for parts on the back, sides and belly +Y points toward the
    /// head, and for the mouth and tail +Y points up. Flat pieces lie in the part's Y-Z plane.
    public static class CreaturePartFactory
    {
        static Color Dark(Color c, float k = 0.6f) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static Color Light(Color c, float k = 0.35f) => Color.Lerp(c, Color.white, k);
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        static readonly Color Ivory = new Color(0.97f, 0.94f, 0.84f), Gum = new Color(0.32f, 0.08f, 0.12f), Pink = new Color(0.93f, 0.47f, 0.52f), Night = new Color(0.05f, 0.04f, 0.06f);
        static readonly Ink Skin = Ink.Skin(), Under = Ink.Skin(0.8f), Second = Ink.Skin(0f, 0f, 0.75f);

        static Transform Piece(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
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

        // ---------- Limbs ----------

        /// The upper half of a leg: one unit long along +Z, stretched to fit. Full at the hip, slimmer at the knee.
        public static Mesh Thigh => Sculpt.Cached("thigh", s =>
        {
            s.patternScale = new Vector3(0.12f, 0.12f, 0.35f);
            s.Tube(new[] { P(0, 0, 0), P(0, 0, 0.25f), P(0, 0, 0.6f), P(0, 0, 1f) }, new[] { 1.05f, 1.16f, 0.93f, 0.72f }, (k, o) => Ink.Skin(-0.2f, 0.8f * Mathf.SmoothStep(0f, 1f, k * 3f) * Mathf.SmoothStep(0f, 1f, (1f - k) * 4f), k * 0.15f), 14, 4, 1f, false);
        });

        /// The lower half: a calf, then a slim ankle, in the second colour toward the foot.
        public static Mesh Shin => Sculpt.Cached("shin", s =>
        {
            s.patternScale = new Vector3(0.12f, 0.12f, 0.35f);
            s.Tube(new[] { P(0, 0, 0), P(0, 0, 0.22f), P(0, 0, 0.6f), P(0, 0, 1f) }, new[] { 0.8f, 0.9f, 0.7f, 0.55f }, (k, o) => Ink.Skin(-0.2f, 0f, 0.15f + 0.6f * Mathf.SmoothStep(0f, 1f, k * 1.3f - 0.3f)), 14, 4, 1f, false);
        });

        /// The two halves of an arm that was given another shape: one unit long along +Z, stretched to fit.
        public static Mesh UpperArm => Sculpt.Cached("upperArm", s =>
        {
            s.patternScale = new Vector3(0.8f, 0.8f, 0.25f);
            s.Tube(new[] { P(0, 0, 0.03f), P(0, 0, 0.5f), P(0, 0, 1f) }, new[] { 0.07f, 0.068f, 0.05f }, (k, o) => Ink.Skin(-0.2f, 0.5f), 12, 4, 1f, false);
        });

        public static Mesh Forearm => Sculpt.Cached("forearm", s =>
        {
            s.patternScale = new Vector3(0.8f, 0.8f, 0.25f);
            s.Tube(new[] { P(0, 0, 0), P(0, 0, 0.4f), P(0, 0, 1f) }, new[] { 0.05f, 0.056f, 0.036f }, (k, o) => Ink.Skin(-0.2f, 0f, k * 0.7f), 12, 4, 1f, false);
        });

        static Mesh ArmHand => Sculpt.Cached("hand", s =>
        {
            var col = Ink.Skin(0f, 0f, 0.7f);
            s.Ball(P(0, 0.02f, 0), P(0.045f, 0.06f, 0.055f), col, 12, 8);
            foreach (float z in new[] { -0.036f, 0f, 0.036f })
                s.Tube(new[] { P(0, 0.05f, z), P(-0.012f, 0.1f, z * 1.35f), P(0.012f, 0.145f, z * 1.4f) }, new[] { 0.02f, 0.017f, 0.015f }, (k, o) => col, 8, 3);
        });

        public static Mesh Joint => Sculpt.Cached("joint", s => s.Ball(Vector3.zero, 1f, Ink.Skin(-0.2f, 0f, 0.15f), 14, 9));
        public static Mesh Hip => Sculpt.Cached("hip", s => s.Ball(Vector3.zero, 1f, Ink.Skin(-0.2f, 0f, 0f), 14, 9));

        // ---------- Mouths ----------

        static void Tooth(Sculpt s, Vector3 at, Vector3 to, float r) =>
            s.Tube(new[] { at, Vector3.Lerp(at, to, 0.55f) + P(0, 0, r * 0.35f), to }, new[] { r, r * 0.72f, r * 0.08f }, (k, o) => Ink.Paint(Color.Lerp(Dark(Ivory, 0.86f), Ivory, k), 0.75f), 7, 3);

        static void Maw(Transform t, FishPartVisual v, Material skin, bool howler)
        {
            Piece(t, "upper jaw", Sculpt.Cached("mawUp" + howler, s =>
            {
                s.Ball(P(0, 0.045f, 0.04f), P(0.2f, 0.1f, 0.23f), d => Ink.Skin(-0.4f, 0f, howler && d.y > 0.35f ? 0.55f : 0f), 18, 11);
                s.Ball(P(0, -0.005f, 0.03f), P(0.165f, 0.05f, 0.2f), Ink.Paint(Gum, 0.5f), 14, 8);
                for (int i = 0; i < 7; i++)
                {
                    float a = Mathf.Lerp(-72f, 72f, i / 6f) * Mathf.Deg2Rad;
                    bool fang = i == 1 || i == 5;
                    var at = P(Mathf.Sin(a) * 0.155f, -0.005f, 0.05f + Mathf.Cos(a) * 0.175f);
                    Tooth(s, at, at + P(0, fang ? -0.1f : -0.055f, 0.005f), fang ? 0.024f : 0.018f);
                }
            }), skin);
            var lower = Pivot(t, "lower jaw", P(0, -0.03f, -0.09f), Vector3.zero);
            Piece(lower, "m", Sculpt.Cached("mawLow" + howler, s =>
            {
                s.Ball(P(0, -0.035f, 0.13f), P(0.18f, 0.07f, 0.215f), d => Ink.Skin(Mathf.Lerp(0.2f, 0.9f, 0.5f - d.y * 0.5f)), 18, 11);
                s.Ball(P(0, 0.008f, 0.12f), P(0.15f, 0.035f, 0.185f), Ink.Paint(Gum, 0.5f), 14, 8);
                s.Ball(P(0, 0.032f, 0.15f), P(0.07f, 0.022f, 0.14f), Ink.Paint(Pink, 0.7f), 12, 8);
                for (int i = 0; i < 6; i++)
                {
                    float a = Mathf.Lerp(-60f, 60f, i / 5f) * Mathf.Deg2Rad;
                    bool tusk = howler && (i == 0 || i == 5);
                    var at = P(Mathf.Sin(a) * 0.15f, 0.015f, 0.13f + Mathf.Cos(a) * 0.17f);
                    Tooth(s, at, at + P(tusk ? Mathf.Sign(at.x) * 0.05f : 0f, tusk ? 0.17f : 0.05f, tusk ? 0.03f : 0f), tusk ? 0.03f : 0.016f);
                }
            }), skin);
            v.joints.Add(lower);
        }

        static void Snout(Transform t, FishPartVisual v, Material skin, bool crooner, Color c)
        {
            Piece(t, "snout", Sculpt.Cached("snout" + crooner, s =>
            {
                float z = crooner ? 0.4f : 0.28f, y = crooner ? 0.1f : 0.03f, r = crooner ? 0.082f : 0.105f;
                s.Tube(new[] { P(0, 0.02f, -0.1f), P(0, 0.03f, 0.06f), P(0, crooner ? 0.02f : 0.035f, z * 0.62f), P(0, y, z) }, new[] { 0.19f, 0.165f, r * 1.08f, r }, (k, o) => Ink.Skin(-0.5f * o.y, 0f, 0f), 16, 5, 0.88f);
                // Rounded off at the end.
                s.Ball(P(0, y, z), P(r, r * 0.88f, 0.05f), d => Ink.Skin(-0.5f * d.y, 0f, 0f), 16, 9);
                s.Ball(P(0, -0.075f, 0.07f), P(0.12f, 0.03f, 0.15f), Ink.Paint(Gum, 0.4f), 12, 8);
            }), skin);
            var lower = Pivot(t, "lower jaw", P(0, -0.075f, -0.05f), Vector3.zero);
            Piece(lower, "m", Sculpt.Cached("snoutLow", s =>
            {
                s.Ball(P(0, -0.025f, 0.12f), P(0.125f, 0.05f, 0.155f), d => Ink.Skin(0.8f), 16, 9);
                s.Ball(P(0, 0.012f, 0.13f), P(0.06f, 0.018f, 0.11f), Ink.Paint(Pink, 0.7f), 10, 7);
            }), skin);
            v.joints.Add(lower);
        }

        static void Beak(Transform t, FishPartVisual v, Material skin, bool singer, Color c)
        {
            var tip = Dark(c, singer ? 0.45f : 0.62f);
            Piece(t, "upper beak", Sculpt.Cached("beakUp" + singer, s =>
            {
                s.Ball(P(0, 0.01f, -0.03f), P(0.175f, 0.145f, 0.11f), Ink.Skin(-0.2f, 0f, 0.25f), 16, 9);
                s.Tube(new[] { P(0, 0.045f, 0f), P(0, 0.055f, 0.12f), P(0, 0.02f, singer ? 0.27f : 0.23f), P(0, -0.055f, singer ? 0.33f : 0.28f) }, new[] { 0.135f, 0.112f, 0.062f, 0.012f },
                    (k, o) => Ink.Paint(singer && k > 0.42f && k < 0.62f ? Light(c, 0.65f) : Color.Lerp(c, tip, Mathf.SmoothStep(0f, 1f, k * 1.6f - 0.7f)), 0.65f), 14, 5, 0.8f);
            }), skin);
            var lower = Pivot(t, "lower beak", P(0, -0.035f, -0.03f), Vector3.zero);
            Piece(lower, "m", Sculpt.Cached("beakLow" + singer, s =>
            {
                s.Tube(new[] { P(0, 0, 0), P(0, -0.012f, 0.12f), P(0, 0.0f, 0.215f) }, new[] { 0.112f, 0.085f, 0.014f }, (k, o) => Ink.Paint(Color.Lerp(Dark(c, 0.86f), tip, k * k), 0.6f), 14, 5, 0.62f);
                s.Ball(P(0, 0.03f, 0.09f), P(0.05f, 0.014f, 0.09f), Ink.Paint(Pink, 0.6f), 10, 7);
            }), skin);
            v.joints.Add(lower);
        }

        // ---------- Eyes ----------

        const float EyeR = 0.15f;

        static Mesh Eyeball(string id, Color iris, bool slit) => Sculpt.Cached("eyeball " + id, s =>
        {
            var white = Ink.Paint(new Color(0.97f, 0.96f, 0.93f), 0.95f);
            var rim = Ink.Paint(Dark(iris, 0.35f), 0.95f);
            var night = Ink.Paint(Night, 0.95f);
            float pupil = slit ? 3f : 21f;
            s.Rings(EyeR, new[]
            {
                (0f, slit ? Ink.Paint(iris, 0.95f) : night), (pupil * 0.33f, slit ? Ink.Paint(iris, 0.95f) : night), (pupil * 0.67f, slit ? Ink.Paint(iris, 0.95f) : night), (pupil, slit ? Ink.Paint(iris, 0.95f) : night), (pupil + 1.5f, Ink.Paint(Dark(iris, 0.7f), 0.95f)), (32f, Ink.Paint(Light(iris, 0.22f), 0.95f)),
                (40f, Ink.Paint(iris, 0.95f)), (45f, rim), (47.5f, rim), (50f, white), (64f, white), (82f, white), (102f, white), (126f, white), (152f, white), (179f, white),
            });
            if (slit) s.Ball(P(0, 0, EyeR * 0.93f), P(0.02f, 0.088f, 0.0145f), night, 14, 9);
            // Two little lights, so the eye looks wet and alive.
            var shine = Ink.Paint(new Color(1.25f, 1.25f, 1.25f), 0f);
            var up = Quaternion.Euler(-21f, 17f, 0f);
            s.Ball(up * Vector3.forward * EyeR * 0.985f, 0.024f, shine, 10, 7);
            s.Ball(Quaternion.Euler(16f, -15f, 0f) * Vector3.forward * EyeR * 0.99f, 0.011f, shine, 8, 6);
        });

        /// An eyelid: half a shell over the ball, with a rounded edge. The upper one covers +Y.
        static Mesh Lid(bool upper) => Sculpt.Cached("lid" + upper, s =>
        {
            float r = EyeR * 1.09f;
            float m = upper ? 1f : -1f;
            // Rings from the top of the shell to its edge, then tucked in.
            var rings = new[] { (0f, r), (22f, r), (45f, r), (66f, r), (81f, r * 1.015f), (88f, r * 1.045f), (92f, r * 1.03f), (94f, r * 0.96f) };
            s.at = Matrix4x4.Rotate(Quaternion.Euler(-90f * m, 0f, 0f));
            var list = new List<(float, float)>(rings);
            s.Shell(list, a => Ink.Skin(upper ? -0.4f : 0.2f, 0f, upper ? Mathf.Lerp(0.18f, 0.6f, Mathf.InverseLerp(60f, 90f, a)) : 0.1f), 20);
        });

        /// Builds an eye looking along the parent's +Z, with up as its top. front: which side of it (-1 or 1) the head's front is on.
        /// Also used by cells and fish, so an eye stays the same eye from the cell to the land.
        public static CreatureEye Eye(Transform parent, string id, Color iris, bool slit, Material skin, Vector3 pos, Quaternion turn, float front, float size = 1f)
        {
            var frame = Pivot(parent, "eye", pos, Vector3.zero);
            frame.localRotation = turn;
            frame.localScale = Vector3.one * size;
            var e = parent.gameObject.AddComponent<CreatureEye>();
            e.frame = frame;
            e.front = front;
            e.ball = Piece(frame, "ball", Eyeball(id, iris, slit), skin);
            e.upper = Piece(frame, "upper lid", Lid(true), skin);
            e.lower = Piece(frame, "lower lid", Lid(false), skin);
            return e;
        }

        // ---------- All the parts ----------

        /// Builds a part in a creature's skin (null: the starter creature's).
        /// part: the arm to build (its length, bend and thickness), or nothing for one as it comes.
        public static GameObject Build(CreaturePartDef def, Transform parent, bool mirrored = false, Material skin = null, CreaturePart part = null)
        {
            if (skin == null) skin = CreatureSkins.Of(new CreatureDesign());
            var root = new GameObject(def.id);
            root.transform.SetParent(parent, false);
            var v = root.AddComponent<FishPartVisual>();
            v.phase = Random.value * 10f;
            v.mirrored = mirrored;
            var c = def.color;
            var t = root.transform;
            // On the sides, up is +X on the right and -X on the left.
            var up = mirrored ? Vector3.left : Vector3.right;
            switch (def.id)
            {
                case "beak":
                case "beak_song":
                    Beak(t, v, skin, def.id == "beak_song", c);
                    v.anim = FishPartVisual.Anim.Bite;
                    break;
                case "maw":
                case "maw_howl":
                    Maw(t, v, skin, def.id == "maw_howl");
                    v.anim = FishPartVisual.Anim.Bite;
                    break;
                case "snout_land":
                case "snout_croon":
                    Snout(t, v, skin, def.id == "snout_croon", c);
                    v.anim = FishPartVisual.Anim.Bite;
                    break;
                case "eye_blue":
                case "eye_brown":
                case "eye_green":
                case "eye_reptile":
                {
                    // Turned a little toward the front, so it looks where it's going.
                    float front = mirrored ? 1f : -1f;
                    var look = Quaternion.LookRotation(Vector3.forward, up) * Quaternion.Euler(0f, front * 24f, 0f);
                    Eye(t, def.id, c, def.slit, skin, P(0, 0, 0.005f), look, front).phase = v.phase;
                    break;
                }
                case "eye_stalk":
                {
                    var j = Pivot(t, "stalk", Vector3.zero, Vector3.zero);
                    Piece(j, "m", Sculpt.Cached("eyeStalk", s => s.Tube(new[] { P(0, 0, -0.05f), P(0, -0.015f, 0.1f), P(0, 0.0f, 0.24f), P(0, 0.05f, 0.36f) }, new[] { 0.085f, 0.055f, 0.045f, 0.06f }, (k, o) => Ink.Skin(-0.2f, 0f, k * 0.5f), 12, 4)), skin);
                    Eye(t, def.id, new Color(0.85f, 0.55f, 0.15f), false, skin, P(0, 0.07f, 0.42f), Quaternion.LookRotation(Vector3.up, Vector3.forward), mirrored ? 1f : -1f, 0.72f).phase = v.phase;
                    break;
                }
                case "horn":
                    // Points up off the back and curls forward toward the head (+Y).
                    Piece(t, "horn", Sculpt.Cached("horn", s =>
                    {
                        s.Ball(P(0, 0, 0), P(0.115f, 0.115f, 0.06f), Second, 14, 8);
                        var path = new Vector3[9];
                        var r = new float[9];
                        var p = P(0, 0, -0.02f);
                        for (int i = 0; i < 9; i++)
                        {
                            float k = i / 8f, a = 70f * k * Mathf.Deg2Rad;
                            path[i] = p;
                            p += P(0, Mathf.Sin(a), Mathf.Cos(a)) * 0.06f;
                            r[i] = Mathf.Lerp(0.082f, 0.008f, k) * (i % 2 == 0 ? 1.04f : 0.95f);
                        }
                        s.Tube(path, r, (k, o) => Ink.Paint(Color.Lerp(new Color(0.55f, 0.42f, 0.3f), c, Mathf.Clamp01(k * 1.7f)), 0.55f), 12, 3);
                    }), skin);
                    break;
                case "backspikes":
                    Piece(t, "spikes", Sculpt.Cached("backspikes", s =>
                    {
                        float[] h = { 0.2f, 0.32f, 0.38f, 0.28f, 0.18f };
                        for (int i = 0; i < 5; i++)
                        {
                            float y = 0.26f - i * 0.13f;
                            s.Ball(P(0, y, 0), P(0.06f, 0.07f, 0.045f), Second, 10, 7);
                            s.Tube(new[] { P(0, y, 0), P(0, y - 0.03f, h[i] * 0.5f), P(0, y - 0.13f, h[i]) }, new[] { 0.045f, 0.03f, 0.004f }, (k, o) => Ink.Paint(Color.Lerp(Dark(c, 0.62f), c, Mathf.Clamp01(k * 1.8f)), 0.6f), 9, 4);
                        }
                    }), skin);
                    break;
                case "tailclub":
                    Piece(t, "club", Sculpt.Cached("tailclub", s =>
                    {
                        s.Tube(new[] { P(0, 0, -0.1f), P(0, 0, 0.08f), P(0, 0, 0.22f) }, new[] { 0.1f, 0.072f, 0.08f }, (k, o) => Ink.Skin(-0.2f, 0f, k * 0.6f), 12, 4);
                        var ball = P(0, 0, 0.32f);
                        s.Ball(ball, P(0.175f, 0.155f, 0.16f), d => Ink.Paint(Color.Lerp(Dark(c, 0.6f), c, d.y * 0.5f + 0.5f), 0.35f), 16, 10);
                        foreach (var d in new[] { P(1, 0.2f, 0.1f), P(-1, 0.2f, 0.1f), P(0, 1, 0.1f), P(0, -1, 0.1f), P(0.6f, 0.5f, 0.8f), P(-0.6f, 0.5f, 0.8f), P(0, -0.5f, 0.9f) })
                        {
                            var n = d.normalized;
                            s.Tube(new[] { ball + n * 0.12f, ball + n * 0.19f, ball + n * 0.25f }, new[] { 0.045f, 0.03f, 0.005f }, (k, o) => Ink.Paint(Color.Lerp(Light(c, 0.2f), Ivory, k), 0.55f), 8, 3);
                        }
                    }), skin);
                    break;
                case "crest":
                {
                    var j = Pivot(t, "crest", Vector3.zero, Vector3.zero);
                    Piece(j, "m", Sculpt.Cached("crest", s => s.Fin(new[]
                    {
                        (new Vector2(0.21f, -0.04f), new Vector2(0.3f, 0.24f)), (new Vector2(0.13f, -0.03f), new Vector2(0.17f, 0.42f)), (new Vector2(0.04f, -0.03f), new Vector2(0.0f, 0.52f)),
                        (new Vector2(-0.05f, -0.03f), new Vector2(-0.17f, 0.5f)), (new Vector2(-0.14f, -0.03f), new Vector2(-0.31f, 0.38f)), (new Vector2(-0.23f, -0.04f), new Vector2(-0.42f, 0.2f)),
                    }, 0.13f, Dark(c, 0.62f), Light(c, 0.18f), Second)), skin);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Bulb;
                    break;
                }
                case "frill":
                {
                    // Stands up across the neck (turned a quarter round from the fins' usual flat plane).
                    var j = Pivot(t, "frill", Vector3.zero, new Vector3(0f, 0f, 90f));
                    Piece(j, "m", Sculpt.Cached("frill", s =>
                    {
                        var ribs = new (Vector2, Vector2)[8];
                        for (int i = 0; i < 8; i++)
                        {
                            float a = Mathf.Lerp(74f, -74f, i / 7f) * Mathf.Deg2Rad;
                            var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                            ribs[i] = (d * 0.05f + new Vector2(0f, -0.05f), d * (0.36f + 0.08f * Mathf.Cos(a)));
                        }
                        s.Fin(ribs, 0.12f, Dark(c, 0.6f), Light(c, 0.2f), Second);
                    }), skin);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "plume":
                    // Long feathers fanning up and back off the tail, each with a bright eye near its tip.
                    for (int i = 0; i < 5; i++)
                    {
                        var j = Pivot(t, "feather", Vector3.zero, new Vector3(-8f - i * 17f, 0f, 0f));
                        Piece(j, "m", Sculpt.Cached("feather", s =>
                        {
                            const float len = 0.72f;
                            Vector3 Mid(float k) => P(0, 0.1f * k * k, len * k - 0.03f);
                            s.Sheet(8, 14, (u, k) => Mid(k) + P(0, (u - 0.5f) * 2f * 0.095f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 0.93f + 0.04f)), 0.8f) * Mathf.Lerp(0.35f, 1.15f, k), 0),
                                (u, k) =>
                                {
                                    float d = new Vector2((u - 0.5f) * 1.5f, (k - 0.8f) * 4.6f).magnitude;
                                    var col = Color.Lerp(Dark(c, 0.55f), c, k * 1.4f);
                                    if (d < 0.28f) col = Dark(c, 0.3f);
                                    else if (d < 0.62f) col = new Color(1f, 0.85f, 0.45f);
                                    return Ink.Paint(col, 0.35f);
                                });
                            s.Tube(new[] { Mid(0f), Mid(0.5f), Mid(0.94f) }, new[] { 0.016f, 0.01f, 0.004f }, (k, o) => Ink.Paint(Light(c, 0.55f), 0.4f), 6, 5);
                        }), skin);
                        j.localScale = Vector3.one * (i == 2 ? 1.1f : i == 1 || i == 3 ? 1f : 0.84f);
                        v.joints.Add(j);
                    }
                    v.anim = FishPartVisual.Anim.Tail;
                    break;
                case "wings_small":
                case "wings_big":
                {
                    bool big = def.id == "wings_big";
                    // Raised and swept back, so they read as wings from the side (a left wing is the mirror image).
                    var j = Pivot(t, "wing", Vector3.zero, new Vector3(24f, mirrored ? -58f : 58f, 0f));
                    Piece(j, "m", Sculpt.Cached("wing" + big, s =>
                    {
                        float k = big ? 1.75f : 1f;
                        Vector2 T(float y, float z) => new Vector2(y, z) * k;
                        s.Fin(new[]
                        {
                            (new Vector2(0.07f, -0.04f), T(0.13f, 0.6f)), (new Vector2(0.05f, -0.03f), T(-0.09f, 0.62f)), (new Vector2(0.02f, -0.03f), T(-0.25f, 0.51f)),
                            (new Vector2(-0.02f, -0.03f), T(-0.33f, 0.35f)), (new Vector2(-0.06f, -0.03f), T(-0.34f, 0.18f)), (new Vector2(-0.1f, -0.04f), T(-0.27f, 0.03f)),
                        }, 0.17f, Dark(c, 0.7f), Light(c, 0.3f), Ink.Skin(-0.2f, 0f, 0.35f), big ? 0.021f : 0.015f);
                        s.Ball(P(0, 0, -0.01f), P(0.06f, 0.11f, 0.06f), Skin, 12, 8);
                    }), skin);
                    v.joints.Add(j);
                    v.anim = FishPartVisual.Anim.Fin;
                    break;
                }
                case "stink":
                {
                    var sack = Pivot(t, "sack", P(0, 0, 0.02f), Vector3.zero);
                    Piece(sack, "m", Sculpt.Cached("stink", s =>
                    {
                        s.Ball(P(0, 0, 0), P(0.15f, 0.18f, 0.12f), d => Ink.Paint(Color.Lerp(Dark(c, 0.6f), c, d.z), 0.6f), 16, 10);
                        foreach (var p in new[] { P(0.08f, 0.09f, 0.07f), P(-0.07f, 0.05f, 0.09f), P(0.03f, -0.1f, 0.085f), P(-0.08f, -0.07f, 0.06f) }) s.Ball(p, 0.045f, Ink.Paint(Light(c, 0.3f), 0.7f), 10, 7);
                        s.Tube(new[] { P(0, 0.01f, 0.08f), P(0, 0.01f, 0.15f), P(0, 0.01f, 0.185f) }, new[] { 0.05f, 0.036f, 0.045f }, (k, o) => Ink.Paint(Dark(c, 0.5f), 0.4f), 12, 3);
                        s.Ball(P(0, 0.01f, 0.2f), P(0.03f, 0.03f, 0.016f), Ink.Paint(Night, 0f), 10, 6);
                    }), skin);
                    v.joints.Add(sack);
                    v.anim = FishPartVisual.Anim.Ink;
                    break;
                }
                case "nose_button":
                    Piece(t, "nose", Sculpt.Cached("noseButton", s =>
                    {
                        s.Ball(P(0, 0, 0f), P(0.075f, 0.075f, 0.045f), Ink.Skin(-0.2f, 0f, 0.2f), 14, 9);
                        s.Ball(P(0, 0, 0.065f), 0.082f, Ink.Paint(c, 0.85f), 18, 12);
                    }), skin);
                    break;
                case "nose_snuffle":
                    // A broad, soft nose; its nostrils open toward the front.
                    Piece(t, "nose", Sculpt.Cached("noseSnuffle", s =>
                    {
                        s.Ball(P(0, 0, 0.02f), P(0.125f, 0.1f, 0.075f), Ink.Skin(-0.2f, 0f, 0.35f), 18, 11);
                        s.Ball(P(0, 0.045f, 0.06f), P(0.112f, 0.062f, 0.06f), Ink.Paint(c, 0.6f), 18, 11);
                        foreach (float m in new[] { -1f, 1f }) s.Ball(P(0.048f * m, 0.088f, 0.085f), P(0.02f, 0.02f, 0.026f), Ink.Paint(Night, 0.1f), 10, 7);
                    }), skin);
                    break;
                case "nostrils":
                    Piece(t, "nose", Sculpt.Cached("nostrils", s =>
                    {
                        foreach (float m in new[] { -1f, 1f })
                        {
                            s.Ball(P(0.052f * m, 0f, 0.01f), P(0.04f, 0.048f, 0.034f), Ink.Skin(-0.2f, 0f, 0.4f), 14, 9);
                            s.Ball(P(0.052f * m, 0.012f, 0.034f), P(0.02f, 0.026f, 0.016f), Ink.Paint(Night, 0.1f), 10, 7);
                        }
                    }), skin);
                    break;
                case "bulb_land":
                {
                    var j0 = Pivot(t, "stalk", Vector3.zero, new Vector3(-30f, 0f, 0f));
                    Piece(j0, "m", Sculpt.Cached("bulbLow", s => s.Tube(new[] { P(0, 0, -0.04f), P(0, 0, 0.12f), P(0, 0, 0.29f) }, new[] { 0.05f, 0.028f, 0.022f }, (k, o) => Ink.Skin(-0.2f, 0f, k * 0.7f), 9, 3)), skin);
                    var j1 = Pivot(j0, "stalk2", P(0, 0, 0.28f), new Vector3(-40f, 0f, 0f));
                    Piece(j1, "m", Sculpt.Cached("bulbHigh", s => s.Tube(new[] { P(0, 0, 0f), P(0, 0.02f, 0.12f), P(0, 0, 0.25f) }, new[] { 0.022f, 0.018f, 0.03f }, (k, o) => Ink.Skin(-0.2f, 0f, 0.7f), 9, 3)), skin);
                    var ball = Piece(j1, "bulb", Sculpt.Cached("bulbBall", s => s.Ball(Vector3.zero, 1f, Ink.Paint(Color.white), 16, 10)), Spork.Cell.CellAssets.glow);
                    Spork.Cell.CellAssets.Tint(ball.GetComponent<Renderer>(), c);
                    ball.localScale = Vector3.one * 0.105f;
                    ball.localPosition = P(0, 0, 0.32f);
                    v.glow = ball.GetComponent<Renderer>();
                    v.glowColor = c;
                    v.joints.Add(j0);
                    v.joints.Add(j1);
                    v.anim = FishPartVisual.Anim.Bulb;
                    break;
                }
                case "arms":
                {
                    // An arm hanging down from the shoulder with its hand reaching forward. "swing" turns the whole
                    // arm up and forward to pick fruit.
                    var swing = Pivot(t, "swing", Vector3.zero, Vector3.zero);
                    float m = mirrored ? 1f : -1f;
                    Vector3 Mine(Vector3 v) => P(-v.x * m, v.y, v.z);
                    var elbow = Mine(CreaturePart.PlainElbow);
                    var wrist = Mine(CreaturePart.PlainHand);
                    bool shaped = part != null && part.Shaped;
                    if (shaped)
                    {
                        // An arm that was made longer, thicker or bent: its halves are stretched to fit, like a leg's.
                        var plain = wrist - elbow;
                        float w = part.Thickness;
                        elbow = Mine(part.Elbow);
                        wrist = Mine(part.Hand);
                        void Half(string name, Mesh mesh, Vector3 a, Vector3 b)
                        {
                            var h = Piece(swing, name, mesh, skin);
                            h.SetLocalPositionAndRotation(a, Quaternion.LookRotation(b - a, Vector3.forward));
                            h.localScale = P(w, w, (b - a).magnitude);
                        }
                        Piece(swing, "shoulder", Sculpt.Cached("armShoulder", s => { s.patternScale = Vector3.one * 0.8f; s.Ball(P(0, 0, 0.005f), P(0.1f, 0.095f, 0.08f), Skin, 14, 9); }), skin).localScale = Vector3.one * Mathf.Lerp(1f, w, 0.8f);
                        Half("upper arm", UpperArm, Vector3.zero, elbow);
                        var joint = Piece(swing, "elbow", Joint, skin);
                        joint.localPosition = elbow;
                        joint.localScale = Vector3.one * 0.052f * w;
                        Half("forearm", Forearm, elbow, wrist);
                        // The hand goes on the way the forearm points, and grows a little with a thicker arm.
                        var end = Pivot(swing, "hand", wrist, Vector3.zero);
                        end.localRotation = Quaternion.FromToRotation(plain, wrist - elbow);
                        end.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.6f, Mathf.InverseLerp(CreaturePart.Thinnest, CreaturePart.Thickest, w)) / Mathf.Lerp(0.8f, 1.6f, Mathf.InverseLerp(CreaturePart.Thinnest, CreaturePart.Thickest, 1f));
                        Piece(end, "m", ArmHand, skin);
                        break;
                    }
                    Piece(swing, "arm", Sculpt.Cached("arm" + mirrored, s =>
                    {
                        s.patternScale = Vector3.one * 0.8f;
                        s.Ball(P(0, 0, 0.005f), P(0.1f, 0.095f, 0.08f), Skin, 14, 9);
                        s.Tube(new[] { P(0, 0, 0.02f), P(0.1f * m, -0.03f, 0.075f), elbow }, new[] { 0.07f, 0.068f, 0.05f }, (k, o) => Ink.Skin(-0.2f, 0.5f), 12, 4);
                        s.Ball(elbow, 0.052f, Skin, 12, 8);
                        s.Tube(new[] { elbow, Vector3.Lerp(elbow, wrist, 0.4f), wrist }, new[] { 0.05f, 0.056f, 0.036f }, (k, o) => Ink.Skin(-0.2f, 0f, k * 0.7f), 12, 4);
                    }), skin);
                    var hand = Pivot(swing, "hand", wrist, Vector3.zero);
                    Piece(hand, "m", ArmHand, skin);
                    break;
                }
                default:
                    Piece(t, "blob", Sculpt.Cached("blob", s => s.Ball(Vector3.zero, 0.12f, Skin)), skin);
                    break;
            }
            return root;
        }

        /// A bent leg on its own (hip, thigh, knee, shin and a plain foot), for the editor's list and while one is being dragged.
        public static GameObject LegModel(Transform parent, Material skin)
        {
            if (skin == null) skin = CreatureSkins.Of(new CreatureDesign());
            var root = new GameObject("leg");
            root.transform.SetParent(parent, false);
            Vector3 hip = P(0, 0.62f, 0), knee = P(0, 0.34f, 0.12f), foot = P(0, 0.02f, 0);
            const float r = 0.08f;
            void Bone(string name, Mesh mesh, Vector3 a, Vector3 b, float w)
            {
                var p = Piece(root.transform, name, mesh, skin);
                p.SetLocalPositionAndRotation(a, Quaternion.LookRotation(b - a));
                p.localScale = P(w, w, (b - a).magnitude);
            }
            var h = Piece(root.transform, "hip", Hip, skin);
            h.localPosition = hip;
            h.localScale = Vector3.one * r * HipSize;
            Bone("thigh", Thigh, hip, knee, r * ThighSize);
            var n = Piece(root.transform, "knee", Joint, skin);
            n.localPosition = knee;
            n.localScale = Vector3.one * r * KneeSize;
            Bone("shin", Shin, knee, foot + P(0, 0.05f, 0), r * ShinSize);
            Foot("foot_plain", root.transform, skin, 1.1f).transform.localPosition = foot;
            return root;
        }

        /// How thick each bit of a leg is, times the leg's own thickness.
        public const float HipSize = 1.57f, ThighSize = 1.5f, KneeSize = 1.08f, ShinSize = 1.36f;

        /// The foot on the end of a leg. +Z points forward (the way the creature walks), +Y up; the sole is at y = 0.
        public static GameObject Foot(string footId, Transform parent, Material skin, float size)
        {
            var def = CreaturePartCatalog.Get(footId) ?? CreaturePartCatalog.Get("foot_plain");
            if (skin == null) skin = CreatureSkins.Of(new CreatureDesign());
            var root = new GameObject(def.id);
            root.transform.SetParent(parent, false);
            var t = Pivot(root.transform, "size", Vector3.zero, Vector3.zero);
            t.localScale = Vector3.one * size;
            var c = def.color;
            Piece(t, "m", Sculpt.Cached("foot " + def.id, s =>
            {
                var col = Ink.Skin(0f, 0f, 0.75f);
                // The ankle runs up into the shin.
                s.Tube(new[] { P(0, 0.05f, 0.0f), P(0, 0.09f, -0.005f), P(0, 0.14f, -0.005f) }, new[] { 0.062f, 0.052f, 0.044f }, (k, o) => col, 12, 3);
                switch (def.id)
                {
                    case "foot_hoof":
                        s.Ball(P(0, 0.1f, 0), P(0.075f, 0.045f, 0.075f), col, 12, 8);
                        foreach (float x in new[] { -0.042f, 0.042f })
                            s.Tube(new[] { P(x * 0.8f, 0.1f, 0.0f), P(x, 0.05f, 0.025f), P(x, 0.012f, 0.045f) }, new[] { 0.045f, 0.052f, 0.056f }, (k, o) => Ink.Paint(Color.Lerp(Light(c, 0.12f), Dark(c, 0.7f), k), 0.7f), 10, 3, 1.25f);
                        break;
                    case "foot_spring":
                        // A frog's foot: long toes with round, bouncy pads.
                        s.Ball(P(0, 0.05f, 0.03f), P(0.07f, 0.045f, 0.1f), col, 12, 8);
                        for (int i = -1; i <= 1; i++)
                        {
                            var d = Quaternion.Euler(0f, i * 32f, 0f) * Vector3.forward;
                            var end = d * 0.24f + P(0, 0.035f, 0.02f);
                            s.Tube(new[] { P(0, 0.045f, 0.06f), d * 0.15f + P(0, 0.055f, 0.02f), end }, new[] { 0.034f, 0.024f, 0.022f }, (k, o) => col, 9, 3);
                            s.Ball(end, P(0.046f, 0.034f, 0.046f), Ink.Paint(c, 0.6f), 12, 8);
                        }
                        s.Ball(P(0, 0.035f, -0.07f), P(0.04f, 0.033f, 0.045f), Ink.Paint(c, 0.6f), 10, 7);
                        break;
                    case "foot_claw":
                        s.Ball(P(0, 0.055f, 0.02f), P(0.085f, 0.055f, 0.095f), col, 14, 9);
                        for (int i = -1; i <= 1; i++)
                        {
                            var d = Quaternion.Euler(0f, i * 27f, 0f) * Vector3.forward;
                            var knuckle = d * 0.13f + P(0, 0.05f, 0);
                            s.Ball(knuckle, P(0.036f, 0.036f, 0.045f), col, 10, 7);
                            s.Tube(new[] { knuckle, knuckle + d * 0.07f + P(0, 0.012f, 0), knuckle + d * 0.14f + P(0, -0.042f, 0) }, new[] { 0.026f, 0.019f, 0.003f }, (k, o) => Ink.Paint(Color.Lerp(Dark(c, 0.6f), c, k * 1.5f), 0.7f), 9, 4);
                        }
                        break;
                    default:
                        s.Ball(P(0, 0.052f, 0.025f), P(0.085f, 0.052f, 0.105f), col, 14, 9);
                        for (int i = -1; i <= 1; i++)
                        {
                            var toe = P(i * 0.056f, 0.036f, 0.122f - Mathf.Abs(i) * 0.018f);
                            s.Ball(toe, P(0.035f, 0.035f, 0.045f), col, 11, 7);
                            s.Ball(toe + P(0, 0.008f, 0.036f), P(0.02f, 0.015f, 0.016f), Ink.Paint(Ivory, 0.7f), 8, 6);
                        }
                        break;
                }
            }), skin);
            return root;
        }
    }
}
