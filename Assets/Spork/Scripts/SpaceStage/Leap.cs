using Spork.Cell;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// From one star to another: Shift is held with a course set, the ship turns there, light stretches round it, and behind that light the
    /// other star is put up.
    public class Leap : MonoBehaviour
    {
        public enum Part { None, Stretch, Through, Out }
        public const float HoldsFor = 0.55f, StretchTakes = 0.8f, ThroughTakes = 1.9f, OutTakes = 1f;

        public SpaceStageGame game;
        public Part part;
        public float clock;
        /// How long Shift has been held toward the other star (0..1).
        public float charge;
        float held, run, much;
        bool there;
        Transform tube;
        Material light;
        Vector3 end;
        Quaternion look;

        public bool On => part != Part.None;
        public float Covered => much;
        public float Takes => StretchTakes + ThroughTakes + OutTakes;

        public static Leap Make(SpaceStageGame g)
        {
            var l = new GameObject("Leap").AddComponent<Leap>();
            l.game = g;
            l.light = new Material(Sea.Look("SpaceLeap")) { hideFlags = HideFlags.DontSave };
            l.tube = new GameObject("stretched light").transform;
            l.tube.SetParent(l.transform, false);
            l.tube.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshKit.CachedMesh("leap tube", () =>
            {
                const int round = 96, rows = 24;
                var v = new Vector3[(round + 1) * (rows + 1)];
                var t = new int[round * rows * 6];
                for (int j = 0, k = 0; j <= rows; j++)
                    for (int i = 0; i <= round; i++)
                    {
                        // (Narrower and narrower toward its end.)
                        float z = j * 2f / rows - 1f, a = i * 2f * Mathf.PI / round, r = j == rows ? 0f : z < 0f ? 1f : 1f - z * z * 0.8f;
                        v[j * (round + 1) + i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
                        if (j == rows || i == round) continue;
                        int c = j * (round + 1) + i, d = c + round + 1;
                        foreach (int x in new[] { c, c + 1, d, c + 1, d + 1, d }) t[k++] = x;
                    }
                var m = new Mesh { vertices = v, triangles = t };
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f);
                return m;
            });
            var r_ = l.tube.gameObject.AddComponent<MeshRenderer>();
            r_.sharedMaterial = l.light;
            r_.shadowCastingMode = ShadowCastingMode.Off;
            r_.receiveShadows = false;
            l.tube.gameObject.SetActive(false);
            return l;
        }

        /// Which way another star lies from this one.
        public static Vector3 Way(Star from, Star to) => (to.at - from.at).normalized;

        /// While Shift is held with a course set: turns the ship there. True while it does.
        public bool Ask(float dt)
        {
            var to = game.Course;
            if (to == null || !game.flight.boost) { held = charge = 0f; return false; }
            var f = game.flight;
            var way = Way(game.system.star, to);
            f.steer = Vector2.zero;
            f.roll = 0f;
            var up = Vector3.ProjectOnPlane(Vector3.Slerp(f.Up, Vector3.up, 0.3f), way);
            if (up.sqrMagnitude < 0.01f) up = f.Up;
            f.turn = Quaternion.RotateTowards(f.turn, Quaternion.LookRotation(way, up), 110f * dt);
            held += dt;
            float off = Vector3.Angle(f.Forward, way);
            // (Whatever is in the way: it goes at last.)
            if (off < 4f || held > 3f) charge = Mathf.Min(1f, charge + dt / HoldsFor);
            if (charge >= 1f) Go();
            return true;
        }

        public void Go()
        {
            var to = game.Course;
            if (to == null || On) return;
            (part, clock, there, held, charge) = (Part.Stretch, 0f, false, 0f, 0f);
            light.SetColor("_From", game.system.star.warm);
            light.SetColor("_To", to.warm);
            tube.gameObject.SetActive(true);
            game.view.looking = false;
            game.sounds.Once("Leap");
        }

        public void Step(float dt)
        {
            clock += dt;
            var f = game.flight;
            f.LetGo();
            f.turning = Vector3.Lerp(f.turning, Vector3.zero, 1f - Mathf.Exp(-5f * dt));
            f.bank = Mathf.Lerp(f.bank, 0f, 1f - Mathf.Exp(-5f * dt));
            float far = 0f;
            switch (part)
            {
                case Part.Stretch:
                {
                    float k = Mathf.Clamp01(clock / StretchTakes);
                    much = k * k;
                    f.boosting = Mathf.Max(f.boosting, k);
                    f.speed = Mathf.Lerp(f.speed, 2600f, k * 0.2f);
                    if (game.system.Nearest(f.at).far > 260f) f.at += f.Forward * f.speed * dt;
                    if (k >= 1f) (part, clock) = (Part.Through, 0f);
                    break;
                }
                case Part.Through:
                {
                    much = 1f;
                    f.boosting = 1f;
                    f.speed = 2600f;
                    far = Mathf.Clamp01(clock / ThroughTakes);
                    // (A few pictures after all else is hidden.)
                    if (!there && clock > 0.12f) { there = true; game.ArriveAt(game.Course.id); (end, look) = (f.at, f.turn); }
                    if (clock >= ThroughTakes && there) (part, clock) = (Part.Out, 0f);
                    break;
                }
                case Part.Out:
                {
                    float k = Mathf.Clamp01(clock / OutTakes), left = (1f - k) * (1f - k) * (1f - k);
                    far = 1f;
                    much = Mathf.Clamp01(1f - k * 1.5f);
                    f.boosting = (1f - k) * (1f - k);
                    f.turn = look;
                    f.at = end - look * Vector3.forward * (1500f * left);
                    f.speed = Mathf.Lerp(ShipFlight.Cruise * f.quick * f.throttle, 2600f, left);
                    if (k >= 1f) { part = Part.None; much = 0f; tube.gameObject.SetActive(false); game.Arrived(); }
                    break;
                }
            }
            run += dt * Mathf.Lerp(0.5f, 1.7f, much);
            game.StepLook(dt);
            // (What nobody can see behind the light isn't drawn: rings and air would shine through.)
            bool shows = much < 0.97f;
            if (game.system.gameObject.activeSelf != shows) game.system.gameObject.SetActive(shows);
            float wide = Mathf.Max(game.view.distance * 1.25f, 60f);
            tube.SetPositionAndRotation(Vector3.zero, f.turn);
            tube.localScale = new Vector3(wide, wide, wide * 9f);
            light.SetFloat("_Much", much);
            light.SetFloat("_Far", far);
            light.SetFloat("_Run", run);
        }

        void OnDestroy() { if (light != null) CellAssets.Kill(light); }
    }
}
