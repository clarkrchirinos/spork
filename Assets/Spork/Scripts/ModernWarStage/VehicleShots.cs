using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Whatever flies through the air: stones, small shot, nets and presents. It flies to where it was aimed at; who has driven on isn't hit.
    public class VehicleShots
    {
        class Shot { public Arm arm; public Vector3 from, to; public Target target; public Target by; public float hit, age, time, arc; public Transform body; public bool misses, falls; }
        readonly List<Shot> flying = new List<Shot>();
        readonly Dictionary<Arm, Stack<Transform>> rest = new Dictionary<Arm, Stack<Transform>>();
        readonly Dictionary<Arm, Mesh> shapes = new Dictionary<Arm, Mesh>();
        readonly Transform root;
        readonly Fleet fleet;
        /// How near to where it lands somebody has to be to be hit.
        const float Near = 1.5f;
        public int Flying => flying.Count;

        public VehicleShots(Fleet f) { fleet = f; root = new GameObject("Shots").transform; root.SetParent(f.transform, false); }

        Mesh Shape(Arm a)
        {
            if (shapes.TryGetValue(a, out var m) && m != null) return m;
            var w = new Works();
            switch (a)
            {
                case Arm.Rattler: w.Of(Craft.Kind.Iron, new Color(1f, 0.75f, 0.3f)).Ball(Vector3.zero, new Vector3(0.06f, 0.06f, 0.24f), 6, 4); break;
                case Arm.Net:
                    w.Of(Craft.Kind.Reeds, new Color(0.95f, 0.88f, 0.72f));
                    for (int i = -2; i <= 2; i++) { w.Rod(new Vector3(i * 0.3f, -0.6f, 0f), new Vector3(i * 0.3f, 0.6f, 0f), 0.025f, -1f, 4); w.Rod(new Vector3(-0.6f, i * 0.3f, 0f), new Vector3(0.6f, i * 0.3f, 0f), 0.025f, -1f, 4); }
                    w.Of(Craft.Kind.Stone, new Color(0.5f, 0.46f, 0.44f));
                    for (int i = 0; i < 4; i++) w.Ball(new Vector3(i % 2 * 1.2f - 0.6f, i / 2 * 1.2f - 0.6f, 0f), Vector3.one * 0.1f, 6, 4);
                    break;
                case Arm.Gifts:
                    w.Of(Craft.Kind.Painted, new Color(0.96f, 0.42f, 0.36f)).Ball(Vector3.zero, Vector3.one * 0.2f, 10, 7);
                    w.Of(Craft.Kind.Cloth, new Color(1f, 0.85f, 0.5f)).Ball(new Vector3(0.1f, 0.2f, 0f), new Vector3(0.12f, 0.07f, 0.05f), 7, 5);
                    w.Ball(new Vector3(-0.1f, 0.2f, 0f), new Vector3(0.12f, 0.07f, 0.05f), 7, 5);
                    break;
                default: w.Of(Craft.Kind.Stone, new Color(0.42f, 0.38f, 0.38f)).Ball(Vector3.zero, new Vector3(0.21f, 0.19f, 0.2f), 9, 7); break;
            }
            return shapes[a] = w.Build("shot " + a);
        }

        /// by: who shoots. misses: it goes wide (somebody stands in the smoke).
        public void Fire(Arm arm, Vector3 from, Target target, float hit, Target by, bool misses, float speed)
        {
            var to = target.Middle;
            float far = (to - from).magnitude, time = Mathf.Max(0.08f, far / speed);
            // (Where it will be by then, if it goes on like this.)
            if (target is Vehicle v && v.Moving) to += v.Ahead * v.pace * time * 0.9f;
            if (misses) { var off = fleet.Turn() * Vector3.forward * fleet.R(2.6f, 4.5f); to = new Vector3(to.x + off.x, target is Vehicle { Air: true } ? to.y : target.At.y, to.z + off.z); }
            if (!rest.TryGetValue(arm, out var free)) rest[arm] = free = new Stack<Transform>();
            Transform t;
            if (free.Count > 0) { t = free.Pop(); t.gameObject.SetActive(true); }
            else
            {
                t = new GameObject("shot").transform;
                t.SetParent(root, false);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = Shape(arm);
                var r = t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = Sea.Look("Works");
                r.shadowCastingMode = arm == Arm.Rattler ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            var s = new Shot { arm = arm, from = from, to = to, target = target, by = by, hit = hit, time = time, arc = arm == Arm.Rattler ? 0.1f : far * (arm == Arm.Thrower ? 0.2f : 0.16f), body = t, misses = misses };
            flying.Add(s);
            Pose(s);
        }

        static void Pose(Shot s)
        {
            float k = Mathf.Clamp01(s.age / s.time);
            Vector3 On(float t) => Vector3.Lerp(s.from, s.to, t) + Vector3.up * s.arc * 4f * t * (1f - t);
            var p = On(k);
            var way = On(Mathf.Min(1f, k + 0.02f)) - On(Mathf.Max(0f, k - 0.02f));
            s.body.SetPositionAndRotation(p, way.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(way) * Quaternion.Euler(s.arm == Arm.Thrower ? s.age * 400f : 0f, 0f, s.arm == Arm.Net || s.arm == Arm.Gifts ? s.age * 420f : 0f) : Quaternion.identity);
            s.body.localScale = Vector3.one * (s.arm == Arm.Net ? Mathf.Lerp(0.3f, 1.25f, k) : 1f);
        }

        public void Step(float dt)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var s = flying[i];
                s.age += dt;
                if (s.age < s.time) { Pose(s); continue; }
                bool there = !s.misses && s.target.Stands && Vector3.ProjectOnPlane(s.target.Middle - s.to, Vector3.up).magnitude < s.target.Room + Near && Mathf.Abs(s.target.Middle.y - s.to.y) < 5f;
                // What misses in the air falls down behind it.
                if (!there && !s.falls && s.target is Vehicle { Air: true, down: false })
                {
                    var way = Vector3.ProjectOnPlane(s.to - s.from, Vector3.up);
                    var ground = fleet.game.world.On(s.to + way * 0.45f);
                    (s.falls, s.misses, s.from, s.age, s.arc) = (true, true, s.to, 0f, 0f);
                    s.to = ground;
                    s.time = Mathf.Clamp((ground - s.from).magnitude / 20f, 0.2f, 1.4f);
                    Pose(s);
                    continue;
                }
                flying.RemoveAt(i);
                s.body.gameObject.SetActive(false);
                rest[s.arm].Push(s.body);

                fleet.Land(s.arm, s.to, (s.to - s.from).normalized, there ? s.target : null, s.hit, s.by);
            }
        }

        public void Clear() { foreach (var m in shapes.Values) if (m != null) CellAssets.Kill(m); shapes.Clear(); }
    }
}
