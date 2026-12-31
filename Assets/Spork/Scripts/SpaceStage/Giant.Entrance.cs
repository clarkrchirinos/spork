using System.Collections.Generic;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// How a giant comes on (plans/boss-entrances.md). First the dread: while you walk toward it, the day goes dark, the ground thumps and small things stir.
    /// Then its opening scene: silence, the big moment, and a card with its name. What is here is what the three share.
    public abstract partial class Giant
    {
        /// The dread begins so far away from it (meters).
        public const float Stirs = 95f;

        /// The line under its name on the card, and what you are told on your way to it.
        public abstract string Under { get; }
        protected abstract string[] Omens { get; }
        /// In its opening scene: when the card with its name comes, and when the music breaks loose.
        protected abstract float CardAt { get; }
        protected abstract float LoudAt { get; }
        /// In its opening scene: from when to when there is nothing to be heard at all.
        protected abstract (float from, float till) Still { get; }

        /// The card with its name is to be seen.
        public bool Card => Scene && clock > CardAt && clock < NameAt - 0.35f;
        /// How silent it is: 1 no music, 2 nothing at all.
        public int Hush => Scene ? clock > Still.from && clock < Still.till ? 2 : clock < LoudAt ? 1 : 0 : state == State.Sleeps && near > 0.7f ? 1 : 0;
        /// How dark the day is because of it (0..1), and how near you are to waking it.
        public float dread;
        protected float near, dark;
        /// How often the ground has thumped. (For the checks.)
        public int thumped;
        float thumps = 2f;
        int told_;

        /// Every moment while it sleeps, and you walk about. stirs: something can wake it.
        protected void Stalk(float dt, Vector3 you, float far, float wakes, bool stirs)
        {
            near = stirs && x.CanAct ? Mathf.Clamp01(Mathf.InverseLerp(Stirs, wakes, far)) : 0f;
            dark = near > 0f ? Mathf.Lerp(0.2f, 0.75f, near) : 0f;
            if (near <= 0f) return;
            for (int i = 0; i < Omens.Length; i++) if (told_ == i && near > 0.03f + 0.38f * i) { told_++; if (!still) x.game.hud.events.Add(Omens[i], 6f); break; }
            Ash(dt, you, near);
            if ((thumps -= dt) <= 0f)
            {
                thumps = Mathf.Lerp(5f, 1.1f, near);
                thumped++;
                Thump(0.25f + 0.55f * near, you);
            }
            Stalks(dt, you);
        }
        /// What only this one does while you come nearer.
        protected abstract void Stalks(float dt, Vector3 you);

        /// The ground jumps once: a drum, a jolt, and dust round you.
        public virtual void Thump(float much, Vector3 you)
        {
            x.game.sounds.Once("Drum", much, 0.02f);
            x.visit.cam.Shake(0.1f + 0.35f * much);
            for (int i = 0; i < 7; i++) x.look.puffs.Burst(OnGround(you + Way(R(0f, 6.283f)) * R(1.5f, 7f)), 0.3f, 2, 1f + 2f * much, 0.8f, 0.5f, Earth(0.35f));
        }

        /// Black flakes that sink slowly round you.
        protected void Ash(float dt, Vector3 mid, float much)
        {
            if (Mathf.Repeat(all_, 0.12f) >= dt || R(0f, 1f) > much) return;
            x.look.puffs.Add(mid + new Vector3(R(-9f, 9f), R(3f, 8f), R(-9f, 9f)), new Vector3(R(-0.5f, 0.5f), -0.9f, R(-0.5f, 0.5f)), 5f, R(0.04f, 0.09f), 0.03f, new Color(0.03f, 0.02f, 0.03f, 0.9f));
        }

        /// The day gets darker or lighter again.
        protected void Dim(float dt)
        {
            float want = state == State.Sleeps || Scene ? dark : state == State.Dies ? 0f : dark = Mathf.Min(dark, 0.2f);
            dread = Mathf.MoveTowards(dread, want, dt * (Scene ? 0.9f : 0.3f));
            var sky = x.visit.sky;
            if (sky == null || Mathf.Abs(sky.dread - dread) < 0.02f && (dread > 0f || sky.dread == 0f)) return;
            sky.dread = dread;
            sky.Again();
        }

        // ---------- Its opening scene ----------

        /// (In the opening scene.) Was it just now?
        protected bool At(float when, float dt) => clock - dt < when && clock >= when;
        /// 0 before from, 1 after till, and softly in between.
        protected static float Soft(float t, float from, float till) => Mathf.SmoothStep(0f, 1f, (t - from) / (till - from));
        /// Another picture, at once.
        protected void Cut(Vector3 from, Vector3 to, float wide = 60f) { (view, viewTo) = (from, to); lens = wide; }
        /// How wide the view is in the scene (degrees).
        protected float lens = 60f;
        /// The view as it is, and how much it trembles.
        protected void Eye(float shake)
        {
            var cam = x.game.cam;
            cam.fieldOfView = lens;
            shake *= lens / 60f;
            view.y = Mathf.Max(view.y, x.site.land.Height(view.x, view.z) + 0.5f);
            cam.transform.SetPositionAndRotation(view, Quaternion.LookRotation(viewTo - view) * Quaternion.Euler(Mathf.Sin(all_ * 53f) * shake, Mathf.Sin(all_ * 41f + 1f) * shake * 0.8f, Mathf.Sin(all_ * 37f) * shake * 0.5f));
        }
        /// A place beside you: so far toward it (or away from it), to the side, and up. Nothing stands in between.
        protected Vector3 Beside(float ahead, float side, float up)
        {
            Vector3 you = x.Feet, d = Flat(C - you).normalized, right = Vector3.Cross(Vector3.up, d), best = you;
            foreach (float s in new[] { 1f, -1f, 2f, -2f, 0f })
            {
                best = you + d * ahead + right * side * s;
                best.y = x.site.HeightAt(best.x, best.z) + up;
                bool free = true;
                for (float t = 0f; t < 0.85f && free; t += 0.12f) free = !x.site.Blocked(Vector3.Lerp(best, you + Vector3.up * 1.4f, t), 0.3f);
                if (free) break;
            }
            return best;
        }
        /// Your creature turns to look at something.
        protected void Faces(Vector3 at, float quick, float dt)
        {
            var d = Flat(at - x.Feet);
            var t = x.visit.player.transform;
            if (d.sqrMagnitude > 0.01f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-quick * dt));
        }

        class Bolt { public Vector3[] on; public float age; }
        readonly List<Bolt> bolts = new List<Bolt>();
        /// Lightning strikes behind it, as one sees it.
        protected void Strike(float side)
        {
            var away = Flat(C - view).normalized;
            var foot = C + away * R(24f, 40f) + Vector3.Cross(Vector3.up, away) * side;
            foot.y = x.site.land.Height(foot.x, foot.z);
            var b = new Bolt { on = new Vector3[10] };
            for (int i = 0; i < 10; i++) b.on[i] = foot + new Vector3(i == 0 ? 0f : R(-3f, 3f), i * 8f, i == 0 ? 0f : R(-3f, 3f));
            bolts.Add(b);
        }
        protected void StepBolts(float dt)
        {
            for (int n = bolts.Count - 1; n >= 0; n--)
            {
                var b = bolts[n];
                b.age += dt;
                // (It flickers twice.)
                float k = b.age < 0.08f ? 1f : b.age < 0.13f ? 0.15f : Mathf.Clamp01((0.42f - b.age) / 0.29f);
                for (int i = 0; i < 9; i++) x.glow.Beam(b.on[i], b.on[i + 1], 0.55f, new Color(1f, 0.72f, 0.8f) * (1.6f * k));
                x.glow.Haze(b.on[2], 60f, new Color(0.9f, 0.4f, 0.5f) * (0.7f * k));
                if (b.age > 0.42f) bolts.RemoveAt(n);
            }
        }
        /// A light runs through the ground toward it: k from 0 (far out) to 1 (it is there).
        protected void Runs(float a, float k, float from, float bright, float half = 0.8f)
        {
            float r0 = Mathf.Lerp(from, 2f, k), r1 = Mathf.Min(from, r0 + 16f * (0.35f + 0.65f * k));
            x.glow.Lying(x.site, q => { float r = Mathf.Lerp(r1, r0, q); return C + Way(a + 0.16f * Mathf.Sin(r * 0.21f + a * 3f) + 0.03f * Mathf.Sin(r * 0.9f)) * r; }, 22, half, Rose * bright, true, 1.5f);
        }
        /// A ring of dust that runs out over the ground.
        protected void Shock(float r, float most)
        {
            if (r <= 0f || r >= most) return;
            Round_(C, r, 0.8f, 1.2f * (1f - r / most));
            Round_(C, r * 0.86f, 0.5f, 0.6f * (1f - r / most));
        }
    }
}
