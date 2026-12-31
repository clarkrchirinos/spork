using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.ModernWarStage;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// Inside the great ship: a round room of planks in the ship's own colors, a round window, a wheel, a lever for the speed, lamps for shield and
    /// hull, and the limbs of your own creature on the wheel. Its eyes are at the room's middle, looking along z; the room is the same size for every ship.
    public class Cockpit : MonoBehaviour
    {
        public enum Grip { Arms, FrontFeet, Straps }
        public const int Lamps = 5;
        const float Front = 1.75f, Pane = 1.02f, Wall = 1.5f, Floor = -1.25f, Round = 0.27f;

        public Grip grip;
        public CreatureBody body;
        public Transform wheel;
        Transform lever, column;
        readonly Transform[] arms = new Transform[2];
        CreatureLeg[] feet;
        readonly List<Renderer> shieldLamps = new List<Renderer>(), hullLamps = new List<Renderer>();
        readonly List<Mesh> made = new List<Mesh>();
        readonly List<Vector4> lights = new List<Vector4>();
        Vector3 middle;
        float size, clock;
        Vector2 turned;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Color Brass = new Color(0.92f, 0.68f, 0.28f), Dark = new Color(0.2f, 0.15f, 0.13f), Pale = new Color(0.74f, 0.55f, 0.35f), Cream = new Color(0.97f, 0.91f, 0.78f);
        /// Where the two hands belong on the wheel (right, left).
        public Vector3 Place(int i) => wheel.TransformPoint(Quaternion.Euler(0f, 0f, i == 0 ? 14f : 166f) * Vector3.right * Round);
        /// Where they are, for the checks.
        public Vector3 Hand(int i) => grip == Grip.Arms ? arms[i].Find("hand").position : grip == Grip.FrontFeet ? body.LegJoints(feet[i].uid).foot : Place(i);

        public static Cockpit Make(Transform parent, Design ship, CreatureDesign pilot)
        {
            var c = new GameObject("Cockpit").AddComponent<Cockpit>();
            c.transform.SetParent(parent, false);
            c.Room(ship);
            c.Limbs(pilot, ship.main);
            foreach (var r in c.GetComponentsInChildren<Renderer>(true)) if (r.shadowCastingMode != ShadowCastingMode.Off) r.shadowCastingMode = ShadowCastingMode.TwoSided;
            return c;
        }

        Transform Put(string name, Transform parent, Vector3 at, System.Action<Works> draw)
        {
            var w = new Works();
            draw(w);
            var m = w.Build("cockpit " + name);
            made.Add(m);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            return t;
        }

        /// A bent piece that is seen from the inside of the room.
        static void Inner(Works w, float from, float to, int across, int along, System.Func<float, float, Vector3> on)
        {
            float mid = (from + to) * 0.5f * Mathf.PI * 2f;
            var out_ = V(Mathf.Cos(mid), Mathf.Sin(mid), 0f) * 60f;
            w.Skin(across, along, (u, v) => on(Mathf.Lerp(from, to, u) * Mathf.PI * 2f, v), _ => out_);
        }
        static Vector3 Dir(float a, float r, float z) => V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
        static void Hoop(Works w, float r, float z, float thick, int sides = 9, int round = 56)
        {
            for (int i = 0; i < round; i++)
            {
                float from = i * 2f * Mathf.PI / round, step = 2f * Mathf.PI / round;
                w.Skin(1, sides, (u, v) => { float b = v * 2f * Mathf.PI; return Dir(from + u * step, r + Mathf.Cos(b) * thick, z + Mathf.Sin(b) * thick); }, _ => Dir(from + step * 0.5f, r, z));
            }
        }

        void Room(Design ship)
        {
            Color main = ship.main, second = ship.second, wood = Color.Lerp(second, Pale, 0.45f), wall = Color.Lerp(main, Cream, 0.62f);
            Put("room", transform, Vector3.zero, w =>
            {
                // Planks all round, a little lighter and darker, and the wall round the window.
                const int planks = 22;
                // (Behind their joints it is dark, not open.)
                w.Of(Craft.Kind.Wood, Dark);
                for (int i = 0; i < 8; i++) Inner(w, i / 8f, (i + 1) / 8f, 8, 6, (x, v) => Dir(x, Wall + 0.03f + 0.06f * Mathf.Sin(v * Mathf.PI), Mathf.Lerp(1.2f, -1.75f, v)));
                for (int i = 0; i < planks; i++)
                {
                    float a = i / (float)planks, b = (i + 0.985f) / planks;
                    w.Of(Craft.Kind.Wood, Color.Lerp(wood, i % 3 == 0 ? Dark : Pale, i % 3 == 0 ? 0.12f : i % 3 == 1 ? 0.05f : 0.2f));
                    Inner(w, a, b, 2, 6, (x, v) => Dir(x, Wall + 0.06f * Mathf.Sin(v * Mathf.PI), Mathf.Lerp(1.15f, -1.7f, v)));
                    w.Of(Craft.Kind.Painted, wall);
                    Inner(w, a, a + 1f / planks, 2, 6, (x, v) => { float k = v * Mathf.PI * 0.5f; return Dir(x, Mathf.Lerp(Pane, Wall, Mathf.Sin(k)), Mathf.Lerp(Front, 1.15f, 1f - Mathf.Cos(k))); });
                    w.Of(Craft.Kind.Painted, wall);
                    Inner(w, a, a + 1f / planks, 2, 3, (x, v) => Dir(x, Mathf.Lerp(Wall, 0.001f, v), -1.7f - 0.2f * Mathf.Sin(v * Mathf.PI * 0.5f)));
                }
                w.Of(Craft.Kind.Wood, Color.Lerp(second, Dark, 0.35f));
                foreach (float z in new[] { 1.13f, 0.2f, -0.75f, -1.66f }) Hoop(w, Wall + 0.02f, z, 0.06f);
                // The window's frame, with bolts, and a cross of thin bars that doesn't hide much.
                w.Of(Craft.Kind.Iron, Brass);
                Hoop(w, Pane + 0.03f, Front - 0.02f, 0.055f, 10, 72);
                Hoop(w, Pane + 0.16f, Front - 0.1f, 0.018f, 6, 72);
                for (int i = 0; i < 16; i++) { float a = (i + 0.5f) / 16f * 2f * Mathf.PI; w.Ball(Dir(a, Pane + 0.1f, Front - 0.075f), Vector3.one * 0.022f, 8, 5); }
                w.Of(Craft.Kind.Iron, Color.Lerp(Brass, Dark, 0.35f));
                for (int i = 0; i < 4; i++) { float a = (i * 90f + 45f) * Mathf.Deg2Rad; w.Rod(Dir(a, Pane, Front), Dir(a, Pane * 0.8f, Front), 0.022f, 0.007f, 6); }
                // The floor.
                for (int i = 0; i < 9; i++) w.Of(Craft.Kind.Wood, Color.Lerp(wood, Dark, 0.2f + 0.12f * (i % 2))).Box(V((i - 4f) * 0.24f, Floor - 0.05f, -0.3f), 0.232f, 0.05f, 2.9f);

                // The board under the window, bent round the seat.
                w.Of(Craft.Kind.Wood, Color.Lerp(second, Pale, 0.18f));
                Vector3 Desk(float u, float z, float y) { float a = Mathf.Lerp(-58f, 58f, u) * Mathf.Deg2Rad; return V(Mathf.Sin(a) * z, y, Mathf.Cos(a) * z); }
                w.Skin(26, 3, (u, v) => Desk(u, Mathf.Lerp(0.86f, 1.3f, v), Mathf.Lerp(-0.72f, -0.56f, v)), _ => V(0f, -30f, 0f));
                w.Skin(26, 3, (u, v) => Desk(u, Mathf.Lerp(0.86f, 0.98f, v), Mathf.Lerp(-0.72f, -1.25f, v)), _ => V(0f, -0.9f, 40f));
                w.Skin(26, 2, (u, v) => Desk(u, Mathf.Lerp(1.3f, 1.42f, v), Mathf.Lerp(-0.56f, -1f, v)), _ => V(0f, -0.9f, 0f));
                w.Of(Craft.Kind.Iron, Brass);
                for (int i = 0; i < 26; i++) w.Rod(Desk(i / 26f, 0.86f, -0.715f), Desk((i + 1) / 26f, 0.86f, -0.715f), 0.017f, -1f, 7);
                for (int i = 0; i < 26; i++) w.Rod(Desk(i / 26f, 1.3f, -0.555f), Desk((i + 1) / 26f, 1.3f, -0.555f), 0.012f, -1f, 6);
                // Signs by the lamps: a shield, and a ship's hull.
                foreach (float side in new[] { -1f, 1f })
                {
                    w.at = Matrix4x4.TRS(OnDesk(side * 32f, 1.2f, 0.006f), Quaternion.Euler(-20f, side * 32f, 0f), Vector3.one * 0.045f);
                    w.Of(Craft.Kind.Painted, Cream);
                    w.Flat(V(0f, -9f, 0f), side < 0f ? new[] { V(-0.8f, 0.05f, 0.9f), V(0.8f, 0.05f, 0.9f), V(0.8f, 0.05f, -0.1f), V(0f, 0.05f, -1.1f), V(-0.8f, 0.05f, -0.1f) }
                        : new[] { V(-1.2f, 0.05f, 0.5f), V(1.2f, 0.05f, 0.5f), V(0.75f, 0.05f, -0.6f), V(-0.75f, 0.05f, -0.6f) });
                    w.at = Matrix4x4.identity;
                }
                // Things of somebody who lives here: a lantern on each side, and a plant in a pot.
                foreach (float side in new[] { -1f, 1f })
                {
                    var at = V(side * 1.12f, 0.62f, 0.95f);
                    w.Of(Craft.Kind.Iron, Brass).Rod(at + V(side * 0.12f, 0.24f, 0f), at + V(0f, 0.17f, 0f), 0.012f, -1f, 6);
                    w.Rod(at + V(0f, 0.17f, 0f), at + V(0f, 0.09f, 0f), 0.008f, -1f, 6);
                    w.Of(Craft.Kind.Iron, Brass).Round(at + V(0f, 0.05f, 0f), 10, (0f, 0.055f), (0.05f, 0.012f));
                    w.Of(Craft.Kind.Painted, new Color(1f, 0.8f, 0.42f), true).Ball(at, V(0.045f, 0.06f, 0.045f), 12, 8);
                    w.Of(Craft.Kind.Iron, Brass).Round(at + V(0f, -0.075f, 0f), 10, (0f, 0.03f), (0.025f, 0.05f));
                }
                var pot = OnDesk(-47f, 1.14f, 0f);
                w.Of(Craft.Kind.Painted, main).Round(pot, 12, (0f, 0.045f), (0.08f, 0.062f), (0.095f, 0.066f));
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.4f, high = 0.12f + 0.05f * (i % 3);
                    var tip = pot + V(Mathf.Cos(a) * 0.085f, 0.08f + high, Mathf.Sin(a) * 0.07f);
                    w.Of(Craft.Kind.Painted, new Color(0.4f, 0.68f, 0.3f)).Rod(pot + V(0f, 0.08f, 0f), tip, 0.006f, 0.003f, 5);
                    w.Of(Craft.Kind.Cloth, Color.Lerp(new Color(0.4f, 0.68f, 0.3f), Cream, 0.1f * (i % 3))).Ball(tip, V(0.03f, 0.009f, 0.02f), 8, 5);
                }
            });
            foreach (float side in new[] { -1f, 1f }) lights.Add(side * 1.12f * V(1f, 0f, 0f) + V(0f, 0.62f, 0.95f));

            // The wheel on its post, and the lever for the speed.
            column = new GameObject("post").transform;
            column.SetParent(transform, false);
            column.localPosition = V(0f, -0.95f, 0.98f);
            Put("post", column, Vector3.zero, w =>
            {
                w.Of(Craft.Kind.Iron, Color.Lerp(Brass, Dark, 0.3f)).Rod(V(0f, -0.3f, 0f), V(0f, 0.53f, -0.24f), 0.035f, 0.024f, 10);
                w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 0.53f, -0.24f), Vector3.one * 0.045f, 12, 8);
            });
            wheel = Put("wheel", column, V(0f, 0.55f, -0.275f), w =>
            {
                w.Of(Craft.Kind.Wood, Color.Lerp(second, Dark, 0.2f));
                Hoop(w, Round, 0f, 0.021f, 10, 48);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    w.Of(Craft.Kind.Wood, Color.Lerp(second, Pale, 0.2f)).Rod(Dir(a, 0.04f, 0f), Dir(a, Round, 0f), 0.013f, 0.011f, 8);
                    w.Of(Craft.Kind.Wood, i == 2 ? main : Color.Lerp(second, Pale, 0.35f)).Rod(Dir(a, Round, 0f), Dir(a, Round + 0.075f, 0f), 0.011f, 0.017f, 8);
                    w.Ball(Dir(a, Round + 0.078f, 0f), Vector3.one * 0.017f, 8, 6);
                }
                w.Of(Craft.Kind.Iron, Brass).Ball(Vector3.zero, V(0.058f, 0.058f, 0.035f), 16, 8);
                Hoop(w, Round, -0.012f, 0.012f, 6, 48);
            });
            var foot = OnDesk(47f, 1.05f, 0f);
            Put("slot", transform, foot, w =>
            {
                w.at = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 47f, 0f), Vector3.one);
                w.Of(Craft.Kind.Iron, Color.Lerp(Brass, Dark, 0.5f)).Ball(Vector3.zero, V(0.05f, 0.03f, 0.085f), 14, 7);
            });
            lever = Put("lever", transform, foot, w =>
            {
                w.Of(Craft.Kind.Iron, Brass).Rod(Vector3.zero, V(0f, 0.17f, 0f), 0.011f, -1f, 8);
                w.Of(Craft.Kind.Painted, main).Ball(V(0f, 0.19f, 0f), Vector3.one * 0.034f, 14, 9);
            });

            // The lamps: shield on the left, hull on the right.
            var bulb = Put("bulb", transform, Vector3.zero, w => w.Of(Craft.Kind.Painted, Color.white).Ball(Vector3.zero, Vector3.one, 14, 9));
            var ball = bulb.GetComponent<MeshFilter>().sharedMesh;
            CellAssets.Kill(bulb.gameObject);
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < Lamps; i++)
                {
                    var t = new GameObject(side < 0f ? "shield lamp" : "hull lamp").transform;
                    t.SetParent(transform, false);
                    t.localPosition = OnDesk(side * (17.5f - i * 3f), 1.215f, 0.012f);
                    t.localScale = Vector3.one * 0.023f;
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh = ball;
                    var r = t.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial = CellAssets.glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    (side < 0f ? shieldLamps : hullLamps).Add(r);
                }
        }

        /// A place on the board: so many degrees to the right, that far off, and that much above it.
        static Vector3 OnDesk(float right, float far, float over)
        {
            float a = right * Mathf.Deg2Rad;
            return V(Mathf.Sin(a) * far, Mathf.Lerp(-0.72f, -0.56f, Mathf.InverseLerp(0.86f, 1.3f, far)) + over, Mathf.Cos(a) * far);
        }

        // ---------- Whose limbs ----------

        /// Your creature's arms, or without arms its front feet, or without those just the straps it holds the wheel with. Nothing else of it is drawn.
        void Limbs(CreatureDesign d, Color colour)
        {
            var go = new GameObject("limbs");
            go.transform.SetParent(transform, false);
            body = go.AddComponent<CreatureBody>();
            body.Build(d);
            foreach (var p in d.parts)
                if (CreaturePartCatalog.Get(p.id)?.grab == true && Mathf.Abs(Mathf.DeltaAngle(0f, p.around)) is > 5f and < 175f)
                {
                    int k = Mathf.DeltaAngle(0f, p.around) > 0f ? 0 : 1;
                    if (arms[k] == null) arms[k] = body.PartModel(p.uid).Find("swing");
                }
            var pairs = d.legs.Where(l => !l.Left && d.FindLeg(l.pairUid) != null).OrderByDescending(l => l.along).ToList();
            var keep = new List<Transform>();
            body.Animate(0f);
            var t = body.transform;
            size = 0.4f;
            if (arms[0] != null && arms[1] != null)
            {
                grip = Grip.Arms;
                keep.AddRange(arms);
                middle = t.InverseTransformPoint((arms[0].position + arms[1].position) * 0.5f);
                size = 0.56f / Mathf.Max(0.05f, Vector3.Distance(arms[0].position, arms[0].Find("hand").position));
            }
            else if (pairs.Count >= 1)
            {
                grip = Grip.FrontFeet;
                feet = new[] { pairs[0], d.FindLeg(pairs[0].pairUid) };
                foreach (var l in feet) keep.AddRange(body.LegModels(l.uid));
                middle = t.InverseTransformPoint((body.LegJoints(feet[0].uid).hip + body.LegJoints(feet[1].uid).hip) * 0.5f);
                size = 0.62f / Mathf.Max(0.05f, feet[0].Reach);
                body.holds = l =>
                {
                    int i = l.uid == feet[0].uid ? 0 : l.uid == feet[1].uid ? 1 : -1;
                    if (i < 0) return null;
                    // (The soles lie against the wheel.)
                    return (Place(i), wheel.rotation * Quaternion.Euler(-62f, 0f, i == 0 ? 24f : -24f));
                };
            }
            else
            {
                grip = Grip.Straps;
                Put("straps", wheel, Vector3.zero, w =>
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float a = side > 0f ? 14f * Mathf.Deg2Rad : 166f * Mathf.Deg2Rad;
                        var knot = Dir(a, Round, 0f);
                        w.Of(Craft.Kind.Cloth, colour);
                        // Wound round the wheel, and a flat band to the seat, with a buckle.
                        for (int i = 0; i < 4; i++) { float b = a + (i - 1.5f) * 0.11f; w.Rod(Dir(b - 0.045f, Round, 0f), Dir(b + 0.045f, Round, 0f), 0.031f, -1f, 10); }
                        for (int i = 0; i < 12; i++)
                        {
                            Vector3 On(float k) => knot + V(side * 0.16f * k, -0.26f * k * k, -0.03f - 0.56f * k);
                            Vector3 p = On(i / 12f), q = On((i + 1.1f) / 12f);
                            w.at = Matrix4x4.TRS(p, Quaternion.LookRotation(q - p, Vector3.up), Vector3.one);
                            w.Of(i == 4 ? Craft.Kind.Iron : Craft.Kind.Cloth, i == 4 ? Brass : colour).Box(V(0f, -0.004f, (q - p).magnitude * 0.5f), i == 4 ? 0.075f : 0.055f, i == 4 ? 0.016f : 0.009f, (q - p).magnitude);
                        }
                        w.at = Matrix4x4.identity;
                    }
                });
            }
            size = Mathf.Clamp(size, 0.2f, 1.8f);
            t.localScale = Vector3.one * size;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { r.enabled = keep.Exists(k => r.transform.IsChildOf(k)); r.shadowCastingMode = ShadowCastingMode.Off; }
            go.SetActive(grip != Grip.Straps);
        }

        void Reach(int i)
        {
            var arm = arms[i];
            var hand = arm.Find("hand");
            arm.localScale = Vector3.one;
            // (From the lower corners of what you see, so that the wheel is free.)
            arm.position = transform.TransformPoint(V(i == 0 ? 0.46f : -0.46f, -0.74f, 0.08f));
            Vector3 now = hand.position - arm.position, want = Place(i) - arm.position;
            arm.rotation = Quaternion.FromToRotation(now, want) * arm.rotation;
            float k = Mathf.Clamp(want.magnitude / Mathf.Max(0.01f, now.magnitude), 0.4f, 2.6f);
            arm.localScale = Vector3.one * k;
            hand.localScale = Vector3.one * (1.25f / Mathf.Max(0.1f, k * size * body.PartSize));
            float side = i == 0 ? 1f : -1f;
            hand.rotation = wheel.rotation * Quaternion.LookRotation(V(-side * 0.25f, 1f, 0.35f), V(-side * 0.55f, -0.1f, 0.8f));
        }

        // ---------- Every moment ----------

        /// shield, hull: how whole they are (0..1).
        public void Step(float dt, ShipFlight flight, float shield, float hull)
        {
            clock += dt;
            var want = new Vector2(flight.turning.x / ShipFlight.TurnRate - flight.turning.z / ShipFlight.RollRate * -0.6f, flight.turning.y / ShipFlight.TurnRate);
            turned = Vector2.Lerp(turned, want, 1f - Mathf.Exp(-9f * dt));
            wheel.localRotation = Quaternion.Euler(24f, 0f, 0f) * Quaternion.Euler(0f, 0f, -Mathf.Clamp(turned.x, -1.3f, 1.3f) * 38f);
            // (Pulled for up, pushed for down.)
            column.localRotation = Quaternion.Euler(-turned.y * 9f, 0f, 0f);
            float gas = Mathf.Max(flight.throttle, flight.boosting * 1.25f);
            lever.localRotation = Quaternion.Euler(0f, 47f, 0f) * Quaternion.Euler(Mathf.Lerp(-42f, 38f, gas), 0f, 0f);
            Shine(shieldLamps, shield, new Color(0.25f, 0.95f, 1.6f));
            Shine(hullLamps, hull, new Color(1.6f, 0.75f, 0.2f));
            if (grip != Grip.Straps)
            {
                var bt = body.transform;
                bt.localRotation = Quaternion.identity;
                // Its shoulders are under your eyes, whatever its shape.
                bt.localPosition = V(0f, grip == Grip.Arms ? -0.52f : -0.6f, 0.08f) - middle * size;
                body.Animate(0f);
                if (grip == Grip.Arms) for (int i = 0; i < 2; i++) Reach(i);
            }
            Firelight.Lamps(lights.ConvertAll(l => { var p = transform.TransformPoint(l); return new Vector4(p.x, p.y, p.z, 3.4f); }), 1f);
            // (Whiter than a campfire: in here colors should look like themselves.)
            Shader.SetGlobalColor(LampColorId, new Color(1f, 0.8f, 0.6f).linear * (0.95f + 0.04f * Mathf.Sin(clock * 7f)));
        }
        static readonly int LampColorId = Shader.PropertyToID("_SporkLampColor");

        void Shine(List<Renderer> all, float much, Color c)
        {
            int on = Mathf.CeilToInt(Mathf.Clamp01(much) * all.Count - 0.001f);
            for (int i = 0; i < all.Count; i++)
                // (The last one blinks.)
                PowderHut.Paint(all[i], i < on ? c * (on == 1 ? 0.6f + 0.6f * Mathf.Abs(Mathf.Sin(clock * 4f)) : 1f) : new Color(0.05f, 0.05f, 0.06f));
        }
        /// How many lamps are lit, for the checks.
        public static int Lit(float much) => Mathf.CeilToInt(Mathf.Clamp01(much) * Lamps - 0.001f);

        void OnDestroy() { foreach (var m in made) if (m != null) CellAssets.Kill(m); }
    }
}
