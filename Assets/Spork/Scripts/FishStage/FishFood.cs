using System.Collections.Generic;
using Spork.Cell;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.FishStage
{
    /// One piece of fish food: a tuft of seaweed growing on the seabed, or a chunk of meat drifting down from a dead fish.
    public class FishFoodItem : MonoBehaviour
    {
        public bool plant;
        public float radius = 0.7f;
        /// Meat sinks to the seabed and rots away after a while; eaten seaweed grows back somewhere else.
        public float rotAt = float.MaxValue, regrowAt = float.MaxValue;
        public Vector3 sinkTo;
        public bool Active => gameObject.activeSelf;
    }

    /// Spawns seaweed tufts in beds on the seabed (they grow back after being eaten) and drops meat from dead fish.
    public class FishFood : MonoBehaviour
    {
        public const int PlantCount = 110, Beds = 22;
        public const float RegrowTime = 25f, RotTime = 60f, SinkSpeed = 0.6f;
        public readonly List<FishFoodItem> items = new List<FishFoodItem>();
        public readonly List<Vector3> beds = new List<Vector3>();
        Material plantMat;
        Bay bay;
        float clock;
        System.Random rnd = new System.Random(21);

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        public void Init(Bay b, Material plant, Material meat)
        {
            bay = b;
            plantMat = plant;
            // (Meat is a solid 3D chunk now, built from the part material, so its old drawing isn't needed.)
            for (int i = 0; i < Beds; i++)
            {
                Vector3 p;
                int tries = 0;
                do
                {
                    p = new Vector3(R(-Bay.HalfWidth + 12f, Bay.HalfWidth - 12f), 0f, R(Bay.DeepZ + 12f, Bay.ShoreZ - 16f));
                } while (tries++ < 30 && bay.Blocked(new Vector3(p.x, Bay.SeabedY(p.x, p.z) + 1f, p.z), 2f));
                beds.Add(p);
            }
            // One bed close to the start, so there is something to eat straight away.
            beds[0] = new Vector3(Bay.StartSpot.x + 8f, 0f, Bay.StartSpot.z + 10f);
            for (int i = 0; i < PlantCount; i++) GrowPlant(MakePlant(), i % Beds);
        }

        FishFoodItem MakePlant()
        {
            var go = new GameObject("seaweed tuft");
            go.transform.SetParent(transform, false);
            var f = go.AddComponent<FishFoodItem>();
            f.plant = true;
            f.radius = 0.75f;
            // Two crossed cards, so it looks right from every side.
            for (int i = 0; i < 2; i++)
            {
                var c = FoodSpawner.Card(go.transform, plantMat, 1.6f, R(0f, 6f));
                c.localPosition = new Vector3(0f, 0.75f, 0f);
                c.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
            }
            items.Add(f);
            return f;
        }

        void GrowPlant(FishFoodItem f, int bed)
        {
            var c = beds[bed % beds.Count];
            for (int tries = 0; tries < 20; tries++)
            {
                var x = c.x + R(-5f, 5f);
                var z = c.z + R(-5f, 5f);
                var p = new Vector3(x, Bay.SeabedY(x, z) - 0.05f, z);
                if (bay.Blocked(p + Vector3.up * 0.8f, 0.6f) || bay.InCave(p + Vector3.up)) continue;
                f.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, R(0f, 360f), 0f));
                f.transform.localScale = Vector3.one * R(0.85f, 1.25f);
                f.gameObject.SetActive(true);
                f.regrowAt = float.MaxValue;
                return;
            }
            f.gameObject.SetActive(false);
            f.regrowAt = clock + 5f;
        }

        /// Drops a chunk of meat at a spot (it sinks to the seabed and rots after a minute).
        public FishFoodItem DropMeat(Vector3 at)
        {
            var f = items.Find(x => !x.plant && !x.Active);
            if (f == null)
            {
                var go = new GameObject("meat");
                go.transform.SetParent(transform, false);
                f = go.AddComponent<FishFoodItem>();
                f.plant = false;
                f.radius = 0.6f;
                MakeMeatChunk(go.transform, items.Count);
                items.Add(f);
            }
            f.transform.position = at;
            f.sinkTo = new Vector3(at.x, Bay.SeabedY(at.x, at.z) + 0.4f, at.z);
            f.rotAt = clock + RotTime;
            f.gameObject.SetActive(true);
            return f;
        }

        /// The colours of a 3D chunk of meat, as the player drew it: cooked brown all round, the red cut face on top, and
        /// a little white bone showing in the cut.
        public static readonly Color Flesh = new Color(0.47f, 0.31f, 0.11f), Cut = new Color(0.84f, 0.27f, 0.23f),
            Bone = new Color(0.98f, 0.97f, 0.94f);
        /// The size of a chunk: across (x), front to back (z), and how tall. A chunky block, about as tall as it is wide.
        public const float MeatWide = 0.36f, MeatDeep = 0.31f, MeatThick = 0.58f;
        /// How far each chunk leans over (degrees), like in the drawing.
        public const float MeatLean = 22f;
        /// How many different chunks there are (so the pieces don't all look the same).
        public const int MeatShapes = 3;

        /// A chunky block of cooked meat like the player's drawing: brown sides and bottom with softly rounded corners,
        /// the red cut face on top with a little white bone in it near the edge, and leaning over to one side.
        public static void MakeMeatChunk(Transform parent, int seed)
        {
            int shape = seed % MeatShapes;
            var outline = MeatOutline(shape);
            var lean = Quaternion.Euler(0f, shape * 120f, MeatLean);
            Piece("flesh", MeshKit.CachedMesh("fishMeatSides" + shape, () => MeatEdge(outline)), Flesh);
            Piece("bottom", MeshKit.CachedMesh("fishMeatBottom" + shape, () => MeatFace(outline, -1f)), Flesh);
            Piece("cut", MeshKit.CachedMesh("fishMeatCut" + shape, () => MeatFace(outline, 1f)), Cut);
            // The bone: near the edge of the cut face, standing just proud of it.
            int at = (MeatRim / 8 + shape * 13) % MeatRim;
            var spot = outline[at] * (1f - MeatRound) * 0.72f;
            var bone = Piece("bone", MeshKit.CachedMesh("fishMeatBone", () => BoneRing()), Bone);
            var end = Piece("bone end", MeshKit.CachedMesh("fishMeatBoneEnd", () => Disc(0.056f, 0.038f)), Bone);
            foreach (var b in new[] { bone, end })
            {
                b.localPosition = lean * new Vector3(spot.x, MeatThick * 0.5f - 0.012f, spot.y);
                b.localScale = Vector3.one * 0.85f;
            }

            Transform Piece(string name, Mesh mesh, Color col)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localRotation = lean;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = CellAssets.part;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                CellAssets.Tint(r, col);
                return go.transform;
            }
        }

        const int MeatRim = 40;

        /// The chunk seen from above: a soft, rounded square, a little lopsided.
        static Vector2[] MeatOutline(int shape)
        {
            var o = new Vector2[MeatRim];
            float p = shape * 1.7f;
            for (int i = 0; i < MeatRim; i++)
            {
                float a = i * Mathf.PI * 2f / MeatRim + 0.4f;
                float c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
                float square = 1f / Mathf.Pow(Mathf.Pow(c, 4f) + Mathf.Pow(s, 4f), 0.25f);
                float r = Mathf.Lerp(1f, square, 0.7f) * (1f + 0.05f * Mathf.Sin(3f * a + p) + 0.03f * Mathf.Cos(5f * a + p * 1.3f));
                o[i] = new Vector2(Mathf.Cos(a) * MeatWide, Mathf.Sin(a) * MeatDeep) * r;
            }
            return o;
        }

        /// How far in from the sides the top and bottom faces start (the corners are rounded over).
        const float MeatRound = 0.16f;

        /// The top (side 1) or bottom (side -1) face, very gently domed.
        static Mesh MeatFace(Vector2[] o, float side)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            const int rings = 5;
            v.Add(new Vector3(0f, side * (MeatThick * 0.5f + 0.012f), 0f));
            for (int k = 1; k <= rings; k++)
            {
                float f = k / (float)rings;
                for (int i = 0; i < MeatRim; i++)
                {
                    var q = o[i] * f * (1f - MeatRound);
                    v.Add(new Vector3(q.x, side * (MeatThick * 0.5f + 0.012f * (1f - f * f)), q.y));
                }
            }
            for (int i = 0; i < MeatRim; i++)
            {
                int i2 = (i + 1) % MeatRim;
                Add(0, 1 + i, 1 + i2);
                for (int k = 1; k < rings; k++)
                {
                    int a = 1 + (k - 1) * MeatRim, b = a + MeatRim;
                    Add(a + i, b + i, b + i2);
                    Add(a + i, b + i2, a + i2);
                }
            }
            void Add(int a, int b, int c)
            {
                if (side > 0f) { t.Add(a); t.Add(c); t.Add(b); }
                else { t.Add(a); t.Add(b); t.Add(c); }
            }
            return Finish(side > 0f ? "fishMeatCut" : "fishMeatBottom", v, t);
        }

        /// The sides all round: straight up and down, with rounded corners where they meet the top and bottom, and
        /// gentle lumps so it looks like real meat.
        static Mesh MeatEdge(Vector2[] o)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            const int bands = 10;
            for (int k = 0; k <= bands; k++)
            {
                float a = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, k / (float)bands);
                // A squared-off profile: flat sides, round corners.
                float sa = Mathf.Sin(a), ca = Mathf.Cos(a);
                float y = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.35f) * MeatThick * 0.5f;
                float inset = (1f - Mathf.Pow(Mathf.Abs(ca), 0.35f)) * MeatRound;
                for (int i = 0; i < MeatRim; i++)
                {
                    float bump = 1f + 0.03f * Mathf.Sin(i * 2.3f + k * 0.9f) * ca;
                    var q = o[i] * (1f - inset) * bump;
                    v.Add(new Vector3(q.x, y, q.y));
                }
            }
            for (int k = 0; k < bands; k++)
                for (int i = 0; i < MeatRim; i++)
                {
                    int i2 = (i + 1) % MeatRim, a = k * MeatRim, b = a + MeatRim;
                    t.Add(a + i); t.Add(b + i); t.Add(b + i2);
                    t.Add(a + i); t.Add(b + i2); t.Add(a + i2);
                }
            return Finish("fishMeatSides", v, t);
        }

        /// The bone's round cross-section: a short white ring standing just proud of the top face.
        static Mesh BoneRing()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            const int n = 16;
            float r0 = 0.055f, r1 = 0.085f, y0 = -0.02f, y1 = 0.04f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * r1 + Vector3.up * y0); v.Add(d * r1 + Vector3.up * y1); v.Add(d * r0 + Vector3.up * y1);
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 3, b = ((i + 1) % n) * 3;
                t.Add(a); t.Add(a + 1); t.Add(b + 1); t.Add(a); t.Add(b + 1); t.Add(b);       // outside
                t.Add(a + 1); t.Add(a + 2); t.Add(b + 2); t.Add(a + 1); t.Add(b + 2); t.Add(b + 1); // top
            }
            return Finish("fishMeatBone", v, t);
        }

        /// A flat round disc facing up (the marrow in the middle of the bone).
        static Mesh Disc(float r, float y)
        {
            var v = new List<Vector3> { new Vector3(0f, y, 0f) };
            var t = new List<int>();
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
            for (int i = 0; i < n; i++) { t.Add(0); t.Add(1 + (i + 1) % n); t.Add(1 + i); }
            return Finish("fishMeatMarrow", v, t);
        }

        static Mesh Finish(string name, List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// Eats a piece: seaweed grows back somewhere in its bed later; meat is gone.
        public void Eat(FishFoodItem f)
        {
            f.gameObject.SetActive(false);
            if (f.plant) f.regrowAt = clock + RegrowTime;
        }

        /// The nearest piece of food a mouth can reach, or null. Herbivores only eat seaweed, carnivores only meat.
        public FishFoodItem Reachable(Vector3 mouth, float reach, bool plants, bool meat)
        {
            FishFoodItem best = null;
            float bestD = float.MaxValue;
            foreach (var f in items)
            {
                if (!f.Active || (f.plant ? !plants : !meat)) continue;
                var centre = f.transform.position + (f.plant ? Vector3.up * 0.75f * f.transform.localScale.y : Vector3.zero);
                float d = (centre - mouth).magnitude - f.radius * f.transform.localScale.x;
                if (d < reach && d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        /// How far a mouth is from the edge of a piece of food (negative when it's inside it).
        public float Gap(FishFoodItem f, Vector3 mouth)
        {
            var centre = f.transform.position + (f.plant ? Vector3.up * 0.75f * f.transform.localScale.y : Vector3.zero);
            return (centre - mouth).magnitude - f.radius * f.transform.localScale.x;
        }

        public FishFoodItem Nearest(Vector3 from, bool plants, bool meat, float within = float.MaxValue)
        {
            FishFoodItem best = null;
            float bestD = within;
            foreach (var f in items)
            {
                if (!f.Active || (f.plant ? !plants : !meat)) continue;
                float d = (f.transform.position - from).magnitude;
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        public void Step(float dt, Camera cam)
        {
            clock += dt;
            foreach (var f in items)
            {
                if (f.plant)
                {
                    if (!f.Active && clock >= f.regrowAt) GrowPlant(f, rnd.Next(beds.Count));
                    continue;
                }
                if (!f.Active) continue;
                if (clock >= f.rotAt) { f.gameObject.SetActive(false); continue; }
                f.transform.position = Vector3.MoveTowards(f.transform.position, f.sinkTo, SinkSpeed * dt);
                f.transform.Rotate(0f, 25f * dt, 0f);
            }
        }
    }
}
