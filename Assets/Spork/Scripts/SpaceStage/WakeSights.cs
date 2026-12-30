using Spork.Cell;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// What one sees on the ground while a world wakes: the air tree, the mirror in the sky, the ice rock that comes down, the long rain, and the first green.
    public class WakeSights : MonoBehaviour
    {
        Explore x;
        Transform tree, sail;
        float clock, shaken, drift;
        int stamp = -1;
        static readonly int GreenId = Shader.PropertyToID("_SporkGreen");

        public bool Raining { get; private set; }
        public Transform Tree => tree;

        public static WakeSights Make(Explore x)
        {
            var w = new GameObject("Waking").AddComponent<WakeSights>();
            w.transform.SetParent(x.transform, false);
            w.x = x;
            return w;
        }
        void OnDestroy() => Shader.SetGlobalVector(GreenId, Vector4.zero);

        public void Step(float dt, Vector3 eye)
        {
            clock += dt;
            var v = x.visit;
            var p = v.plan;
            var c = x.game.worlds.Of(p);
            Raining = false;
            if (c == null) return;
            // The sky as it is now.
            // (While the long rain falls it is darker.)
            float rain = c.doing == (int)Waking.Step.Water ? c.water * Waking.Takes[2] : 0f, gloom = Mathf.Clamp01((rain - Worlds.Falls - 1f) / 6f) * Mathf.Clamp01((Waking.Takes[2] - rain) / 8f);
            if (stamp != p.stamp || Mathf.Abs(gloom - v.sky.gloom) > 0.02f) { bool first = stamp < 0 && gloom <= 0f; stamp = p.stamp; v.sky.gloom = gloom; if (!first) v.Resky(); }
            var glow = x.glow;
            if (c.air > 0f && !Waking.Had(p, Waking.Step.Air)) Tree_(c, eye, dt);
            if (c.warmth > 0f && !Waking.Had(p, Waking.Step.Warmth)) Sail_(p, c);
            if (c.doing == (int)Waking.Step.Water) Water(c.water * Waking.Takes[2], eye, dt);
            // The first green, over the ground as it was.
            float g = c.doing == (int)Waking.Step.Life ? Mathf.SmoothStep(0f, 1f, c.life) * 0.85f : 0f;
            var leaf = p.mid.linear;
            Shader.SetGlobalVector(GreenId, new Vector4(leaf.r, leaf.g, leaf.b, g));
            if (g > 0f) for (int i = 0; i < 3; i++) if (x.R(0f, 1f) < dt * 22f)
            {
                float a = x.R(0f, 6.283f), r = x.R(2f, 26f);
                var at = new Vector3(x.Feet.x + Mathf.Cos(a) * r, 0f, x.Feet.z + Mathf.Sin(a) * r);
                at.y = x.site.HeightAt(at.x, at.z) + 0.1f;
                var bright = Color.Lerp(p.high, Color.white, 0.4f);
                bright.a = 0.9f;
                x.look.puffs.Add(at, new Vector3(x.R(-0.3f, 0.3f), x.R(0.7f, 1.7f), x.R(-0.3f, 0.3f)), 2.6f, 0.09f, 0.02f, bright);
            }
        }

        void Tree_(Change c, Vector3 eye, float dt)
        {
            if (tree == null)
            {
                tree = x.Thing("air tree", Waking.Tree, transform);
                tree.position = new Vector3(c.tree.x, x.site.land.Height(c.tree.x, c.tree.y), c.tree.y);
                tree.rotation = Quaternion.Euler(0f, c.key * 53f, 0f);
                if (!x.site.land.rocks.Exists(r => (r.at - c.tree).sqrMagnitude < 0.01f)) x.site.land.Add(new Landforms.Rock { at = c.tree, radius = 0.55f, top = tree.position.y + 9f, foot = tree.position.y - 1f });
            }
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c.air * 1.15f)), big = Mathf.Lerp(0.1f, 1f, k);
            tree.localScale = new Vector3(big, big * (1f + 0.012f * Mathf.Sin(clock * 1.6f)), big);
            if ((tree.position - eye).sqrMagnitude > 160f * 160f) return;
            var pale = new Color(0.45f, 1f, 0.85f);
            foreach (float t in new[] { 0.52f, 0.76f, 1f }) x.glow.Orb(tree.position + Vector3.up * t * 8.6f * big, 3.2f * big, pale * (0.14f + 0.05f * Mathf.Sin(clock * 1.7f + t * 9f)));
            // It breathes out.
            if (c.doing == (int)Waking.Step.Air && x.R(0f, 1f) < dt * 14f)
                x.look.puffs.Add(tree.position + Vector3.up * big * 8f + new Vector3(x.R(-2f, 2f), x.R(-3f, 1f), x.R(-2f, 2f)) * big, new Vector3(x.R(-1f, 1f), x.R(1f, 2.4f), x.R(-1f, 1f)), 3f, 0.25f, 1.5f, new Color(0.8f, 1f, 0.95f, 0.3f));
        }

        void Sail_(PlanetPlan p, Change c)
        {
            bool shade = Waking.TooHot(p);
            if (sail == null) { sail = x.Thing("sail", Waking.Sail(shade), transform); sail.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            // (It climbs up over the land, not before the sun.)
            var sun = -x.game.system.sunlight.transform.forward;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c.warmth * 1.4f)), up = Mathf.Lerp(4f, 34f, k);
            var way = Quaternion.LookRotation(new Vector3(sun.x, 0f, sun.z)) * Quaternion.Euler(0f, 42f, 0f) * Quaternion.Euler(-up, 0f, 0f) * Vector3.forward;
            sail.position = x.game.cam.transform.position + way * 330f;
            sail.localScale = Vector3.one * Mathf.Lerp(8f, 34f, k);
            sail.rotation = Quaternion.FromToRotation(Vector3.up, (-way + sun * 0.7f).normalized) * Quaternion.Euler(0f, clock * 2.2f, 0f);
            if (!shade) { x.glow.Star(sail.position, 26f * k + 3f * Mathf.Sin(clock * 1.1f), new Color(1f, 0.86f, 0.5f) * 0.9f); x.glow.Orb(sail.position, 40f * k, new Color(1f, 0.8f, 0.45f) * 0.2f); }
        }

        void Water(float t, Vector3 eye, float dt)
        {
            // Behind the hills, where the view goes when one walks out of the ship.
            var foot = new Vector3(-190f, -10f, -470f);
            var from = foot + new Vector3(430f, 330f, -160f);
            if (t < Worlds.Falls)
            {
                float k = Mathf.Clamp01(t / Worlds.Falls);
                var at = Vector3.Lerp(from, foot, k * k);
                var back = (from - foot).normalized;
                x.glow.Orb(at, 24f, new Color(1f, 1.05f, 1.1f) * 1.5f);
                x.glow.Star(at, 52f, new Color(0.6f, 0.85f, 1f));
                x.glow.Beam(at + back * (90f + 280f * k), at, 17f, Color.black, new Color(0.6f, 0.9f, 1.1f) * 1.4f);
                // (Bits of it stay behind as a trail of mist.)
                if (x.R(0f, 1f) < dt * 26f) x.look.puffs.Add(at + back * 14f, back * 6f, 3.2f, 8f, 26f, new Color(0.93f, 0.97f, 1f, 0.55f));
            }
            else if (t < Worlds.Falls + 4f)
            {
                float k = (t - Worlds.Falls) / 4f, o = 1f - k;
                x.glow.Orb(foot + Vector3.up * 30f, 160f + 220f * k, new Color(0.85f, 0.95f, 1f) * o * o);
                x.glow.Ring(foot + Vector3.up * 30f, Vector3.up, 420f * Mathf.Sqrt(k), 14f * o, new Color(0.6f, 0.85f, 1f) * o, 48);
                if (shaken <= 0f) { shaken = 1f; x.visit.cam.Shake(1.1f); x.game.sounds.Once("IceRock"); }
            }
            if (t < Worlds.Falls + 3f) return;
            // The long rain: threads that fall round you.
            Raining = true;
            float much = Mathf.Clamp01((t - Worlds.Falls - 3f) / 5f) * Mathf.Clamp01((Waking.Takes[2] - t) / 5f);
            drift += dt;
            var c = new Color(0.62f, 0.74f, 0.85f) * 0.55f * much;
            var dice = new System.Random(3);
            for (int i = 0; i < 420; i++)
            {
                float a = (float)dice.NextDouble(), b = (float)dice.NextDouble(), h = (float)dice.NextDouble();
                const float box = 26f, high = 15f;
                // (They stay where they are while you walk through them.)
                float px = eye.x + Mathf.Repeat(a * box - eye.x, box) - box * 0.5f, pz = eye.z + Mathf.Repeat(b * box - eye.z, box) - box * 0.5f, py = eye.y + 9f - Mathf.Repeat(h * high + drift * 19f + eye.y, high);
                if (py < x.site.HeightAt(px, pz)) continue;
                x.glow.Beam(new Vector3(px + 0.05f, py + 0.75f, pz), new Vector3(px, py, pz), 0.021f, Color.black, c);
            }
            // Where they hit the ground it splashes, and mist hangs over the land.
            if (much < 0.1f) return;
            for (int i = 0; i < 4; i++) if (x.R(0f, 1f) < dt * 24f)
            {
                float a = x.R(0f, 6.283f), r = x.R(1.5f, 15f);
                var at = new Vector3(eye.x + Mathf.Cos(a) * r, 0f, eye.z + Mathf.Sin(a) * r);
                at.y = Mathf.Max(x.site.HeightAt(at.x, at.z), x.site.land.water ? 0f : -99f) + 0.05f;
                x.look.puffs.Add(at, new Vector3(0f, 0.9f, 0f), 0.35f, 0.05f, 0.26f, new Color(0.9f, 0.95f, 1f, 0.4f * much));
            }
        }
    }
}
