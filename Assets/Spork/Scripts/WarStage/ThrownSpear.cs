using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// A spear on its way: slow enough to step aside. It sticks in whatever it meets, and is gone after a while.
    public class ThrownSpear
    {
        public const float Pace = 15f, Falls = 9f, Hurts = 16f, StaysFor = 8f;

        readonly Camps camps;
        readonly Soldier from;
        readonly Vector3 start;
        public readonly Transform model;
        readonly float size;
        public Vector3 at, velocity;
        /// Since it stuck (below 0: it still flies); whom it hit.
        public float stuck = -1f;
        public IFoe hit;
        float clock;
        public bool Gone { get; private set; }

        public ThrownSpear(Camps c, Soldier s, Vector3 where, Vector3 to, float scale)
        {
            camps = c;
            from = s;
            at = start = where;
            size = scale;
            model = new GameObject("thrown spear").transform;
            model.SetParent(c.game.transform, false);
            Soldier.SpearModel(model, s.camp.colour);
            // As high as it needs to be to come down there.
            float t = Mathf.Max(0.15f, Vector3.Distance(at, to) / Pace);
            velocity = (to - at) / t + Vector3.up * (0.5f * Falls * t);
            c.game.noises.Play(Noise.Throw, at);
            Show();
        }

        void Show()
        {
            float small = stuck < 0f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (stuck - StaysFor + 0.5f) / 0.5f);
            // (It trembles when it has just stuck.)
            var shake = stuck < 0f ? Quaternion.identity : Quaternion.Euler(5f * Mathf.Exp(-stuck * 7f) * Mathf.Sin(stuck * 55f), 0f, 0f);
            model.SetPositionAndRotation(at, Quaternion.LookRotation(velocity) * shake);
            model.localScale = Vector3.one * Mathf.Max(0.01f, size * small);
        }

        public void Step(float dt)
        {
            if (Gone || dt <= 0f) return;
            if (stuck >= 0f)
            {
                stuck += dt;
                if (stuck > StaysFor) { End(); return; }
                Show();
                return;
            }
            clock += dt;
            velocity += Vector3.down * Falls * dt;
            Vector3 was = at, to = at + velocity * dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - was).magnitude / 0.15f));
            for (int i = 1; i <= steps; i++)
            {
                at = Vector3.Lerp(was, to, i / (float)steps);
                // (Its tip is in front of its middle.)
                var tip = at + velocity.normalized * size * 0.9f;
                foreach (var f in camps.FoesOf(from))
                {
                    var feet = f.Feet;
                    var on = new Vector3(feet.x, Mathf.Clamp(tip.y, feet.y + 0.1f, Mathf.Max(feet.y + 0.2f, f.Eye.y + 0.1f)), feet.z);
                    if ((tip - on).sqrMagnitude > (f.Wide + 0.1f) * (f.Wide + 0.1f)) continue;
                    hit = f;
                    from.struck++;
                    f.Hurt(Hurts, start);
                    End();
                    return;
                }
                if (!Shooting.Solid(camps.game, tip) || clock < 0.08f) continue;
                at = tip - velocity.normalized * size * 0.7f;
                stuck = 0f;
                camps.game.noises.Play(Noise.Stick, tip);
                if (Island.Depth(tip.x, tip.z) <= 0f) camps.game.look.puffs.Burst(tip, 0.08f, 6, 1.1f, 0.5f, 0.16f, LandLook.Dust(tip, 0.5f), 4f);
                break;
            }
            if (clock > 6f) { End(); return; }
            Show();
        }

        public void End()
        {
            if (Gone) return;
            Gone = true;
            CellAssets.Kill(model.gameObject);
        }
    }
}
