using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// A feast on the square of a city: its people and some of yours dance in a ring round the hall, with lanterns of light going up.
    public class Feast : MonoBehaviour
    {
        const float Lasts = 26f, Ring = 7.6f, Tempo = 2f;
        class One { public CreatureBody body; public float turn; public int which; }
        readonly List<One> all = new List<One>();
        ModernWarGame game;
        Vector3 mid;
        float clock, beat;
        /// (For the checks: how many there are now, and how many dance.)
        public static int On;
        public int Dancers => all.Count;

        public static Feast Hold(ModernWarGame g, Town t, CreatureDesign theirs)
        {
            var f = new GameObject("Feast in " + t.place.called).AddComponent<Feast>();
            (f.game, f.mid) = (g, t.At);
            On++;
            CellAssets.shareTints = true;
            try
            {
                for (int i = 0; i < 9; i++)
                {
                    var b = new GameObject("dancer").AddComponent<CreatureBody>();
                    b.transform.SetParent(f.transform, false);
                    b.Build(i % 3 == 2 ? g.data.creature : theirs);
                    b.transform.localScale = Vector3.one * Mathf.Min(1f, Townsfolk.Tall / Mathf.Max(0.2f, b.Height));
                    b.groundAt = p => g.world.Height(p.x, p.z);
                    f.all.Add(new One { body = b, turn = i * 40f, which = i * 7 % Dances.Count });
                }
            }
            finally { CellAssets.shareTints = false; }
            f.Lay(g.pretend.ColourOf(t.Owner), t.At, t.isle);
            g.sounds.War("Cheer", t.At, 0.6f, 1f);
            g.sounds.War("Horn", t.At, 0.25f, 1f);
            f.Step(0f);
            return f;
        }

        /// Poles with garlands of lanterns between them, and tables full of food.
        void Lay(Color theirs, Vector3 at, IslandCopy isle)
        {
            const int poles = 10;
            var w = new Works();
            Vector3 On(float turn, float far) { var p = at + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far; p.y = isle.Height(p.x, p.z); return p - at; }
            Color[] lights = { new Color(1f, 0.72f, 0.3f), new Color(1f, 0.5f, 0.42f), new Color(0.6f, 0.9f, 0.6f), new Color(0.55f, 0.8f, 1f) };
            Color wood = new Color(0.5f, 0.33f, 0.2f), rope = new Color(0.75f, 0.65f, 0.48f), white = new Color(0.95f, 0.92f, 0.84f);
            Color[] fruit = { new Color(0.86f, 0.25f, 0.2f), new Color(0.95f, 0.7f, 0.2f), new Color(0.5f, 0.7f, 0.25f), new Color(0.6f, 0.3f, 0.6f) };
            for (int i = 0; i < poles; i++)
            {
                float turn = i * 360f / poles;
                Vector3 foot = On(turn, 10.4f), top = foot + Vector3.up * 3.5f, next = On(turn + 360f / poles, 10.4f) + Vector3.up * 3.5f;
                w.Of(Craft.Kind.Wood, wood).Rod(foot - Vector3.up * 0.3f, top + Vector3.up * 0.15f, 0.09f, 0.07f);
                w.Of(Craft.Kind.Painted, theirs).Ball(top + Vector3.up * 0.25f, Vector3.one * 0.17f, 8, 6);
                var before = top;
                for (int k = 1; k <= 8; k++)
                {
                    float a = k / 8f;
                    var p = Vector3.Lerp(top, next, a) - Vector3.up * 4f * a * (1f - a) * 0.8f;
                    w.Of(Craft.Kind.Cloth, rope).Rod(before, p, 0.025f, -1f, 4);
                    before = p;
                    if (k % 2 == 0 && k < 8) { var c = lights[(i + k / 2) % 4]; w.Of(Craft.Kind.Painted, Color.Lerp(c, Color.white, 0.2f), true).Ball(p - Vector3.up * 0.24f, new Vector3(0.17f, 0.21f, 0.17f), 8, 6); }
                }
                if (i % 2 != 0) continue;
                // A table, along the ring.
                float half = turn + 180f / poles;
                var mid_ = On(half, 11.6f);
                var along = Quaternion.Euler(0f, half + 90f, 0f) * Vector3.forward;
                w.Of(Craft.Kind.Wood, wood);
                foreach (float s in new[] { -1.2f, 1.2f }) w.Box(mid_ + along * s - Vector3.up * 0.3f, 0.5f, 1.02f, 0.14f, half + 90f);
                w.Of(Craft.Kind.Cloth, white).Box(mid_ + Vector3.up * 0.72f, 0.95f, 0.08f, 3.2f, half + 90f);
                w.Of(Craft.Kind.Cloth, theirs).Box(mid_ + Vector3.up * 0.8f, 0.36f, 0.015f, 3.25f, half + 90f);
                for (int k = 0; k < 5; k++)
                {
                    var p = mid_ + along * (k - 2) * 0.62f + Vector3.up * 0.81f;
                    w.Of(Craft.Kind.Wood, new Color(0.72f, 0.52f, 0.32f)).Round(p, 10, (0f, 0.12f), (0.1f, 0.24f), (0.1f, 0.2f), (0.05f, 0f));
                    for (int m = 0; m < 5; m++) w.Of(Craft.Kind.Painted, fruit[(k + i / 2 + (m > 3 ? 1 : 0)) % 4]).Ball(p + (m == 4 ? Vector3.up * 0.24f : Quaternion.Euler(0f, m * 90f, 0f) * Vector3.forward * 0.1f + Vector3.up * 0.13f), Vector3.one * 0.095f, 7, 5);
                }
            }
            var go = new GameObject("garlands");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = shape = w.Build("garlands");
            go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
        }
        Mesh shape;
        void OnDestroy() { if (shape != null) CellAssets.Kill(shape); }

        void Update() { if (game != null && !game.Paused && !game.Making && !game.mornings.CardShowing) Step(Mathf.Min(Time.deltaTime, 0.1f)); }

        public void Step(float dt)
        {
            clock += dt;
            int was = Mathf.FloorToInt(beat);
            beat += dt * Tempo;
            // (Now on the spot, now round and round.)
            float pace = Mathf.FloorToInt(beat / 16f) % 2 == 1 ? 9f : 0f, size = Mathf.SmoothStep(0f, 1f, Mathf.Min(clock * 1.5f + 0.01f, (Lasts - clock) * 1.5f));
            foreach (var o in all)
            {
                o.turn += pace * dt;
                var out_ = Quaternion.Euler(0f, o.turn, 0f) * Vector3.forward;
                var p = mid + out_ * Ring;
                p.y = game.world.Height(p.x, p.z) + 0.14f;
                var b = o.body;
                b.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-out_));
                (b.move, b.dance, b.moveTime, b.carried) = (CreatureBody.Together, o.which, beat, pace > 0f);
                b.Tick(dt, 0f);
                b.Animate(clock + o.which);
                b.transform.localScale = Vector3.one * Mathf.Min(1f, Townsfolk.Tall / Mathf.Max(0.2f, b.Height)) * size;
            }
            if (Mathf.FloorToInt(beat) != was && game.look != null)
            {
                var puffs = game.look.puffs;
                for (int i = 0; i < 3; i++) puffs.Add(mid + Quaternion.Euler(0f, puffs.R(0f, 360f), 0f) * Vector3.forward * puffs.R(5f, 9f) + Vector3.up * 1f, Vector3.up * puffs.R(1f, 2f), 3f, 0.16f, 0.24f, i == 0 ? new Color(1f, 0.75f, 0.3f, 0.9f) : i == 1 ? new Color(1f, 0.55f, 0.5f, 0.9f) : new Color(1f, 0.92f, 0.6f, 0.9f));
            }
            if (clock < Lasts) return;
            On--;
            game = null;
            CellAssets.Kill(gameObject);
        }
    }
}
