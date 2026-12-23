using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The wall round your village: a ring of piled stones with (nearly always) two gates. Where it goes is worked out from the
    /// ground and the buildings that stand there; nobody has to point.
    public class VillageWall
    {
        public const float Nearest = 18f, Farthest = 44f, Thick = 1f, GateWidth = 7f, High = 1.25f;
        public Vector3 at;
        public float radius;
        /// The gates, as angles (radians).
        public List<float> gates = new List<float>();

        static Vector3 Dir(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        static float Between(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg));

        /// The smallest ring round all the buildings that has a gate one can walk through. Null if the ground is too rough.
        public static VillageWall Plan(Village v)
        {
            float from = Nearest;
            foreach (var b in v.buildings)
                if (b.kind != BuildingKind.Bridge && b.kind != BuildingKind.Wall) from = Mathf.Max(from, Flat(b.at, v.at) + Buildings.Of(b.kind).radius + 3f);
            for (float r = from; r <= Mathf.Max(from, Farthest); r += 1.5f)
            {
                var w = new VillageWall { at = v.at, radius = r };
                w.FindGates(v.finder);
                if (w.gates.Count == 2) return w;
            }
            // One gate will do, if there is no room for two anywhere.
            var one = new VillageWall { at = v.at, radius = from };
            one.FindGates(v.finder);
            return one.gates.Count > 0 ? one : null;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// Where one can walk straight out, with room beside: one gate on the side the view starts from, one across from it.
        void FindGates(WayFinder finder)
        {
            const int turns = 48;
            var open = new List<float>();
            for (int i = 0; i < turns; i++)
            {
                float a = i * 2f * Mathf.PI / turns;
                var side = Dir(a + Mathf.PI / 2f);
                bool clear = true;
                foreach (float off in new[] { 0f, -2f, 2f })
                {
                    Vector3 In = at + Dir(a) * (radius - 5f) + side * off, Out = at + Dir(a) * (radius + 6f) + side * off;
                    if (!finder.Straight(In, Out)) { clear = false; break; }
                }
                if (clear && finder.Snap(at + Dir(a) * (radius + 6f), 3f, out _) && finder.Snap(at + Dir(a) * (radius - 5f), 3f, out _)) open.Add(a);
            }
            if (open.Count == 0) return;
            open.Sort((x, y) => Between(x, -Mathf.PI / 2f).CompareTo(Between(y, -Mathf.PI / 2f)));
            float first = open[0];
            gates.Add(first);
            open.RemoveAll(a => Between(a, first) < 100f);
            if (open.Count == 0) return;
            open.Sort((x, y) => Between(y, first).CompareTo(Between(x, first)));
            gates.Add(open[0]);
        }

        bool InGate(float a)
        {
            foreach (float g in gates) if (Between(a, g) * Mathf.Deg2Rad * radius < GateWidth * 0.5f) return true;
            return false;
        }

        /// The straight pieces nobody can walk through.
        public List<WayFinder.Strip> Strips()
        {
            var list = new List<WayFinder.Strip>();
            // (Short enough that the ends at the gates come out about right.)
            int n = Mathf.CeilToInt(2f * Mathf.PI * radius / 1.5f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                if (InGate(a) || InGate(b)) continue;
                // Longer ones where there is no gate near: fewer to look at.
                int more = 1;
                while (more < 3 && i + more < n && !InGate((i + more + 1) * 2f * Mathf.PI / n)) more++;
                b = (i + more) * 2f * Mathf.PI / n;
                i += more - 1;
                list.Add(new WayFinder.Strip { a = at + Dir(a) * radius, b = at + Dir(b) * radius, width = Thick });
            }
            return list;
        }

        /// It stands (with its middle at the parent's): stones piled up along the ground, and two painted posts at each gate.
        public void Model(Transform root, Color colour)
        {
            string key = " " + Island.Map + " " + radius.ToString("0.0") + " " + string.Join(" ", gates.ConvertAll(g => g.ToString("0.00")));
            Vector3 On(float a, float r) { var p = at + Dir(a) * r; return new Vector3(p.x - at.x, Island.Height(p.x, p.z) - at.y, p.z - at.z); }
            void Row(string name, float y, float step, float size, float shift, Color c) => Village.Piece(root, name, MeshKit.Cached("wall " + name + key, b =>
            {
                int n = Mathf.RoundToInt(2f * Mathf.PI * radius / step);
                for (int i = 0; i < n; i++)
                {
                    float a = (i + shift) * 2f * Mathf.PI / n;
                    if (InGate(a)) continue;
                    var p = On(a, radius + 0.1f * Mathf.Sin(i * 2.3f));
                    if (Island.Depth(p.x + at.x, p.z + at.z) > 1.6f) continue;
                    float s = size * (1f + 0.16f * Mathf.Sin(i * 1.7f));
                    MeshKit.Sphere(b, Matrix4x4.TRS(p + Vector3.up * y, Quaternion.Euler(i * 31f % 24f - 12f, -a * Mathf.Rad2Deg + 90f + i * 47f % 20f - 10f, 0f), new Vector3(step * 0.62f, 0.36f, 0.46f) * s), 8, 5, 0.16f, i % 13 + 1);
                }
            }), CellAssets.part, c);
            Row("stones", 0.2f, 1.05f, 1.15f, 0f, Island.RockColor);
            Row("more stones", 0.66f, 0.95f, 0.98f, 0.5f, Color.Lerp(Island.RockColor, Color.white, 0.14f));
            Row("top stones", 1.05f, 0.9f, 0.76f, 0.2f, Color.Lerp(Island.RockColor, Color.white, 0.26f));
            void Posts(string name, Color c, System.Action<MeshKit.Builder, Vector3> one) => Village.Piece(root, name, MeshKit.Cached("wall " + name + key, b =>
            {
                foreach (float g in gates) foreach (float s in new[] { -1f, 1f }) one(b, On(g + s * GateWidth * 0.5f / radius, radius));
            }), CellAssets.part, c);
            var up = Quaternion.Euler(-90f, 0f, 0f);
            Posts("posts", Island.Bark, (b, p) => MeshKit.Cone(b, Matrix4x4.TRS(p + Vector3.down * 0.4f, up, Vector3.one), 8, 0.24f, 3.2f, 0.17f));
            Posts("rings", colour, (b, p) => { foreach (float y in new[] { 1.5f, 2.05f }) MeshKit.Cone(b, Matrix4x4.TRS(p + Vector3.up * y, up, Vector3.one), 10, 0.27f, 0.24f, 0.26f); });
            Posts("knobs", colour, (b, p) => MeshKit.Sphere(b, Matrix4x4.TRS(p + Vector3.up * 2.95f, Quaternion.identity, new Vector3(0.3f, 0.34f, 0.3f)), 10, 7));
        }
    }
}
