using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// White birds that sail round over the shore and over you, flapping now and then. A shot makes them fly up.
    public class Gulls
    {
        public const int Flocks = 3, Each = 5;
        public class Bird { public Transform root, left, right; public float turn, far, high, pace, clock, scared, stroke; public int flock; }
        public readonly List<Bird> birds = new List<Bird>();
        readonly WarStageGame game;
        readonly Vector3[] middle = new Vector3[Flocks];
        int heard;
        float clock;

        public Gulls(WarStageGame g)
        {
            game = g;
            var dice = new System.Random(g.data.map + 3);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            Color white = new Color(0.97f, 0.97f, 1f), dark = new Color(0.32f, 0.34f, 0.46f);
            for (int i = 0; i < Flocks * Each; i++)
            {
                var b = new Bird { flock = i / Each, turn = R(0f, 360f), far = R(9f, 26f), high = R(13f, 24f), pace = R(5f, 7.5f), clock = R(0f, 20f) };
                b.root = new GameObject("gull").transform;
                b.root.SetParent(g.transform, false);
                b.root.localScale = Vector3.one * R(0.8f, 1.15f);
                void Part(Transform t, string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(t, name, MeshKit.Cached("gull " + name, build), CellAssets.part, c);
                Part(b.root, "gull body", white, m => { MeshKit.Sphere(m, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.13f, 0.12f, 0.36f)), 10, 7); MeshKit.Sphere(m, MeshKit.TRS(new Vector3(0f, 0.05f, 0.36f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.11f)), 8, 6); });
                Part(b.root, "gull beak", new Color(1f, 0.66f, 0.2f), m => MeshKit.Cone(m, MeshKit.TRS(new Vector3(0f, 0.04f, 0.44f), Vector3.zero, Vector3.one), 6, 0.035f, 0.13f, 0.004f));
                Transform Wing(float s)
                {
                    var t = new GameObject("wing").transform;
                    t.SetParent(b.root, false);
                    t.localPosition = new Vector3(s * 0.08f, 0.04f, 0.04f);
                    // (Bent back at the wrist, and thin at the tip.)
                    Vector3 On(float u, float v) => new Vector3(s * u * 1.02f, 0.1f * Mathf.Sin(u * 2.6f), 0.14f * Mathf.Sin(u * 3f) - 0.3f * u * u + (0.5f - v) * 0.34f * (1f - 0.75f * u * u));
                    Part(t, s < 0f ? "gull wing left" : "gull wing right", white, m => StrangerHuts.Sheet(m, 8, 3, (u, v) => On(u * 0.8f, v)));
                    Part(t, s < 0f ? "gull tip left" : "gull tip right", dark, m => StrangerHuts.Sheet(m, 3, 3, (u, v) => On(0.8f + u * 0.2f, v)));
                    return t;
                }
                b.left = Wing(-1f);
                b.right = Wing(1f);
                foreach (var r in b.root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                birds.Add(b);
            }
            for (int i = 0; i < Flocks; i++) middle[i] = Place(i);
            heard = g.shooting.fired;
        }

        /// One flock over the boat, the others out over the shore on either side of you.
        Vector3 Place(int flock)
        {
            var p = flock == 0 ? game.boat.beach : game.player.transform.position + Quaternion.Euler(0f, flock * 150f + 40f, 0f) * Vector3.forward * 42f;
            return new Vector3(p.x, 0f, p.z);
        }

        public void Step(float dt)
        {
            clock += dt;
            bool bang = game.shooting.fired != heard;
            heard = game.shooting.fired;
            var you = game.player.transform.position;
            // (They come along, slowly.)
            for (int i = 0; i < Flocks; i++) middle[i] = Vector3.MoveTowards(middle[i], Place(i), dt * 3f);
            foreach (var b in birds)
            {
                if (bang && (b.root.position - you).magnitude < 60f) b.scared = 1f;
                b.scared = Mathf.MoveTowards(b.scared, 0f, dt / 6f);
                b.clock += dt;
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, b.scared * 1.6f)), far = b.far + 14f * up;
                float pace = b.pace * (1f + 0.9f * up);
                b.turn += dt * pace / far * Mathf.Rad2Deg;
                var at = middle[b.flock] + Quaternion.Euler(0f, b.turn, 0f) * Vector3.forward * far;
                float ground = Mathf.Max(0f, Island.Height(at.x, at.z));
                at.y = Mathf.Lerp(b.root.position.y, ground + b.high + 9f * up + 1.6f * Mathf.Sin(b.clock * 0.6f), dt <= 0f || b.root.position == Vector3.zero ? 1f : 1f - Mathf.Exp(-1.4f * dt));
                // Four strokes, then it glides again.
                bool flaps = b.scared > 0.25f || Mathf.Repeat(b.clock, 5.5f) < 1.7f;
                b.stroke = Mathf.MoveTowards(b.stroke, flaps ? 1f : 0f, dt * 3f);
                float beat = Mathf.Lerp(7f, 24f * b.stroke * Mathf.Sin(b.clock * (9f + 5f * up)), b.stroke);
                b.root.SetPositionAndRotation(at, Quaternion.Euler(0f, b.turn + 90f, -18f));
                b.left.localRotation = Quaternion.Euler(0f, 0f, -beat);
                b.right.localRotation = Quaternion.Euler(0f, 0f, beat);
            }
        }
    }
}
