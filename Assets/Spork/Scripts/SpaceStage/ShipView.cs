using UnityEngine;

namespace Spork.SpaceStage
{
    /// The camera behind the great ship. The wheel zooms; all the way in, it slides through the hull into the cockpit, and out again.
    public class ShipView : MonoBehaviour
    {
        /// How long going in takes, how much one click of the wheel zooms, and at which point of the way in one is inside.
        public const float InsideTakes = 1.25f, Notch = 0.86f, Through = 0.6f;
        const float Wide = 52f, WideInside = 66f;

        Camera cam;
        ShipFlight flight;
        /// How long the ship is, all round.
        public float len = 20f;
        /// How far behind it, and how far it wants to be.
        public float distance, want;
        /// You want to be in the cockpit; and how far you are on the way (0 behind the ship, 1 inside).
        public bool wantInside;
        public float inside;
        public bool Inside => inside > Through;
        /// How dark it is while the hull goes by (0..1).
        public float Dark => Mathf.Clamp01(1f - Mathf.Abs(inside - Through) / 0.17f);
        /// Looking round it: degrees to the right and up, while the button is held.
        public Vector2 orbit;
        public bool looking;
        /// Something has just hit the ship (it shakes for a moment).
        public float jolt;
        Quaternion lag = Quaternion.identity;
        float clock;

        public float Least => len * 0.85f;
        public float Most => len * 5f;

        public void Init(Camera c, ShipFlight f, float length)
        {
            (cam, flight, len) = (c, f, Mathf.Max(8f, length));
            distance = want = len * 1.75f;
            lag = f.turn;
        }

        /// notches: up is nearer.
        public void Zoom(float notches)
        {
            if (Mathf.Abs(notches) < 0.01f) return;
            if (wantInside) { if (notches < 0f) { wantInside = false; want = Least; } return; }
            if (notches > 0f && want <= Least * 1.001f) { wantInside = true; return; }
            want = Mathf.Clamp(want * Mathf.Pow(Notch, notches), Least, Most);
        }

        /// Turns the look (degrees).
        public void Look(Vector2 by)
        {
            orbit.x = wantInside ? Mathf.Clamp(orbit.x + by.x, -120f, 120f) : Mathf.Repeat(orbit.x + by.x + 180f, 360f) - 180f;
            orbit.y = Mathf.Clamp(orbit.y + by.y, wantInside ? -45f : -80f, wantInside ? 50f : 80f);
        }

        /// At once where it wants to be.
        public void Snap() { (distance, inside, lag) = (want, wantInside ? 1f : 0f, flight.turn); }

        /// deck: how the ship itself lies; eye: where the pilot's eyes are.
        public void Step(float dt, Quaternion deck, Vector3 eye, StarSystem system)
        {
            clock += dt;
            jolt = Mathf.Max(0f, jolt - dt * 3f);
            distance = Mathf.Lerp(distance, want, 1f - Mathf.Exp(-7f * dt));
            inside = Mathf.MoveTowards(inside, wantInside ? 1f : 0f, dt / InsideTakes);
            if (!looking) orbit = Vector2.Lerp(orbit, Vector2.zero, 1f - Mathf.Exp(-3.5f * dt));
            lag = Quaternion.Slerp(lag, flight.turn, 1f - Mathf.Exp(-5.5f * dt));
            float boost = flight.boosting * flight.boosting;

            // Behind it and a little above, looking over it at where it flies.
            var round = lag * Quaternion.Euler(-orbit.y, orbit.x, 0f);
            float far = distance * (1f + 0.22f * boost);
            var at = round * new Vector3(0f, far * 0.36f, -far);
            var to = round * new Vector3(0f, far * 0.13f, far * 0.9f);
            // (Never in the ground.)
            foreach (var b in system.bodies)
            {
                var away = flight.at + at - b.at;
                float least = b.radius + 7f;
                if (away.sqrMagnitude < least * least) at = b.at - flight.at + away.normalized * least;
            }
            var turn = Quaternion.LookRotation(to - at, round * Vector3.up);
            // From the pilot's seat.
            var head = deck * Quaternion.Euler(-orbit.y, orbit.x, 0f);
            float k = Mathf.SmoothStep(0f, 1f, inside / Through) * 0.8f;
            // (Through the door at the back of the room, and forward to the seat.)
            if (Inside) (k, eye) = (1f, eye + deck * Vector3.back * (1.3f * (1f - Mathf.SmoothStep(0f, 1f, (inside - Through) / (1f - Through)))));
            // (Fast, it trembles a little.)
            var shake = new Vector3(Mathf.PerlinNoise(clock * 13f, 0f) - 0.5f, Mathf.PerlinNoise(0f, clock * 13f) - 0.5f, 0f) * (Mathf.Max(boost, jolt * 1.6f) * Mathf.Lerp(0.5f, 0.012f, k));
            transform.SetPositionAndRotation(Vector3.Lerp(at, eye, k) + turn * shake, Quaternion.Slerp(turn, head, k));
            cam.fieldOfView = Mathf.Lerp(Wide + 16f * boost, WideInside + 6f * boost, k);
            cam.nearClipPlane = Inside ? 0.05f : 0.4f;
            cam.farClipPlane = 60000f;
        }
    }
}
