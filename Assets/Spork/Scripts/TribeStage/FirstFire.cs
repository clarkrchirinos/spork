using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.TribeStage
{
    /// How the tribe stage begins: at night the creature carries its burning branch home and lays it down, a campfire flares
    /// up, four others like it (and the pack) come out of the dark and sit round it. Then the sun comes up while the view rises
    /// to the one from above. Holding any key skips it.
    public class FirstFire : MonoBehaviour
    {
        public enum Phase { None, Carry, Lay, Flare, Gather, Dawn }

        public const float FadeTime = 1.2f, LayTime = 0.6f, FlareTime = 1.3f, GatherTime = 5f, GatherLimit = 9f, DawnTime = 6f;
        /// How far off the creature starts out, and the others.
        public const float ChiefFrom = 11f, OthersFrom = 21f;
        const float CarryLimit = 9f;
        public const string Hint = "This is your tribe. To give everyone a job, click Tribe at the top left.";

        public Phase phase;
        public float clock;
        public Canvas canvas;
        public Image fade;
        public HoldToSkip skip;
        public Transform branch;
        Transform flames;
        TribeStageGame game;
        Village home;
        float all;
        Vector3 layFrom;

        public void Init(TribeStageGame g)
        {
            game = g;
            // (On its own object: what is on a canvas's is stretched to the screen, and the branch would be too.)
            var host = new GameObject("First fire screen");
            host.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            skip = new HoldToSkip(canvas.transform);
            canvas.enabled = false;
        }

        IEnumerable<Member> Others()
        {
            foreach (var m in home.members) if (!m.chief) yield return m;
            if (game.pack != null) foreach (var m in game.pack.members) yield return m;
        }

        public void Begin()
        {
            home = game.home;
            game.mode = TribeStageGame.Mode.FirstFire;
            game.hud.Canvas.enabled = false;
            canvas.enabled = true;
            skip.Reset();
            home.burning = 0f;
            Bare(true);
            game.day.time = DayCycle.MidnightAt;
            var chief = home.Chief;
            branch = Firelight.Branch(transform, out flames);
            Put(chief, Quaternion.Euler(0f, -60f, 0f) * Vector3.forward, ChiefFrom);
            if (home.finder.Snap(home.at + Quaternion.Euler(0f, -75f, 0f) * Vector3.forward * (1.3f + Reach(chief)), 2f, out var by)) chief.Order(by);
            foreach (var m in Others())
            {
                home.Seat(m, out var seat);
                Put(m, seat - home.at, OthersFrom);
            }
            Next(Phase.Carry);
            all = 0f;
            home.Flicker(0f);
            PlaceCamera();
        }

        /// Nobody is a chief yet and nothing has been gathered: no headdress and no heaps of goods, until the game begins.
        void Bare(bool on)
        {
            home.Chief.headdress.gameObject.SetActive(!on);
            home.ShowHeaps(!on);
        }

        /// How far its mouth is from its middle.
        static float Reach(Member m)
        {
            var d = m.body.MouthPoint - m.Position;
            return Mathf.Max(0.5f, new Vector2(d.x, d.z).magnitude);
        }

        /// Stands it this far from the fire on that side (or nearer, where it can't stand that far off), looking at the fire.
        void Put(Member m, Vector3 side, float far)
        {
            side.y = 0f;
            side = side.sqrMagnitude < 0.01f ? Vector3.forward : side.normalized;
            var spot = home.at;
            for (float r = far; r > 3f; r -= 2f) if (home.finder.Snap(home.at + side * r, 1.5f, out spot)) break;
            var look = home.at - spot;
            look.y = 0f;
            m.transform.SetPositionAndRotation(spot, look.sqrMagnitude < 0.01f ? Quaternion.identity : Quaternion.LookRotation(look));
            m.goal = spot;
        }

        void Next(Phase p) { phase = p; clock = 0f; }

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        public void Step(float dt, bool held)
        {
            if (phase == Phase.None) return;
            clock += dt;
            all += dt;
            if (skip.Step(dt, held)) { Finish(); return; }
            fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - all / FadeTime));
            var chief = home.Chief;
            switch (phase)
            {
                case Phase.Carry:
                    Firelight.Hold(branch, flames, chief.body, chief.size, all);
                    home.torch = flames.position + Vector3.up * 0.5f;
                    if (clock > 1f && !chief.Walking && chief.velocity == Vector3.zero || clock > CarryLimit) { layFrom = branch.position; Next(Phase.Lay); }
                    break;
                case Phase.Lay:
                    chief.Face(home.at, dt);
                    branch.position = Vector3.Lerp(layFrom, home.at + Vector3.up * 0.45f, Mathf.SmoothStep(0f, 1f, clock / LayTime));
                    Firelight.Burn(branch, flames, all);
                    home.torch = flames.position + Vector3.up * 0.5f;
                    if (clock >= LayTime) { home.torch = null; Next(Phase.Flare); CallOthers(); }
                    break;
                case Phase.Flare:
                    // Up high, then down to a good fire.
                    float k = clock / FlareTime;
                    home.burning = k < 0.35f ? Mathf.SmoothStep(0f, 1.6f, k / 0.35f) : Mathf.SmoothStep(1.6f, 1f, (k - 0.35f) / 0.65f);
                    if (k >= 1f) { home.burning = 1f; DropBranch(); Next(Phase.Gather); }
                    break;
                case Phase.Gather:
                    bool here = true;
                    foreach (var m in Others())
                    {
                        here &= !m.Walking;
                        if (!m.Walking) m.Face(home.at, dt);
                    }
                    if (clock >= GatherTime && here || clock >= GatherLimit) Next(Phase.Dawn);
                    break;
                case Phase.Dawn:
                    game.day.time = Mathf.Repeat(Mathf.Lerp(DayCycle.MidnightAt, 1f + DayCycle.StartAt, Mathf.Clamp01(clock / DawnTime)), 1f);
                    if (clock >= DawnTime) { Finish(); return; }
                    break;
            }
            if (phase == Phase.Lay || phase == Phase.Flare) chief.Face(home.at, dt);
            game.day.Step(0f, home.at);
            home.Flicker(dt);
            PlaceCamera();
        }

        void CallOthers()
        {
            foreach (var m in Others()) if (m.village.Seat(m, out var seat)) m.Order(seat);
        }

        void DropBranch()
        {
            if (branch != null) CellAssets.Kill(branch.gameObject);
            branch = null;
        }

        /// Low by the fire at first; at dawn up to where the view from above begins.
        void PlaceCamera()
        {
            game.view.Snap();
            var cam = game.view.Cam.transform;
            float near = Mathf.Clamp01(all / 14f);
            var from = home.at + new Vector3(-2.2f, Mathf.Lerp(3.6f, 3f, near), Mathf.Lerp(-12.5f, -10.5f, near));
            from.y = Mathf.Max(from.y, Island.Height(from.x, from.z) + 1.6f);
            var turn = Quaternion.LookRotation(home.at + Vector3.up * 1f - from);
            float k = phase == Phase.Dawn ? Mathf.SmoothStep(0f, 1f, clock / DawnTime) : 0f;
            cam.SetPositionAndRotation(Vector3.Lerp(from, cam.position, k), Quaternion.Slerp(turn, cam.rotation, k));
        }

        /// The first morning: everyone is by the fire and the game begins. (Also when it is skipped.)
        public void Finish()
        {
            if (phase == Phase.None) return;
            bool early = phase < Phase.Dawn;
            DropBranch();
            home.torch = null;
            home.burning = 1f;
            Bare(false);
            if (early)
            {
                Put(home.Chief, Quaternion.Euler(0f, -75f, 0f) * Vector3.forward, 1.3f + Reach(home.Chief) + 2f);
                home.Chief.Order(home.Chief.Position);
                foreach (var m in Others())
                    if (m.village.Seat(m, out var seat)) { m.transform.position = seat; m.Order(seat); }
            }
            phase = Phase.None;
            canvas.enabled = false;
            skip.Reset();
            game.day.time = DayCycle.StartAt;
            game.view.Snap();
            game.hud.Canvas.enabled = true;
            game.mode = TribeStageGame.Mode.Playing;
            game.autoSave.Soon();
            game.hud.Toast(Hint, 9f);
        }
    }
}
