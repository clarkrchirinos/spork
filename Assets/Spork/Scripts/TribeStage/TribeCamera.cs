using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The view from above: it looks down at a spot on the island, which can be moved, turned round and come closer to or
    /// further from. From close by it looks more to the side, from high up more straight down. It never leaves the island.
    public class TribeCamera : MonoBehaviour
    {
        public Camera Cam { get; private set; }

        /// The spot on the ground it looks at, how it is turned and how far off it is; and the same as wanted (it glides there).
        public Vector3 focus, wantFocus;
        public float yaw, wantYaw;
        public float distance = StartDistance, wantDistance = StartDistance;

        public const float MinDistance = 7f, MaxDistance = 115f, StartDistance = 32f, VillageDistance = 38f, ChiefDistance = 16f;
        /// How steeply it looks down from closest by and from furthest off.
        public const float LowPitch = 32f, HighPitch = 64f;
        /// Moving: this share of the distance each second. Turning: degrees a second, and per dot of dragging.
        public const float PanShare = 0.95f, TurnRate = 95f, DragTurn = 0.22f, ZoomPerNotch = 0.13f, Catch = 9f;

        public float Pitch => Mathf.Lerp(LowPitch, HighPitch, Mathf.Sqrt(Mathf.InverseLerp(MinDistance, MaxDistance, distance)));

        public void Init(Camera cam, Vector3 at)
        {
            Cam = cam;
            wantYaw = yaw = 0f;
            wantDistance = distance = StartDistance;
            LookAt(at);
            Snap();
        }

        /// Looks at another spot (gliding there), and from another distance if one is given.
        public void LookAt(Vector3 at, float from = 0f)
        {
            wantFocus = OnIsland(at);
            if (from > 0f) wantDistance = Mathf.Clamp(from, MinDistance, MaxDistance);
        }

        /// The same spot, or the nearest one on the coast if it is out at sea.
        static Vector3 OnIsland(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            float coast = Island.CoastAt(q.x, q.y);
            if (q.magnitude > coast) q = q.normalized * coast;
            return new Vector3(q.x, Mathf.Max(Island.Height(q.x, q.y), Island.WaterY(q.x, q.y)), q.y);
        }

        /// way: x to the right, y away from the viewer.
        public void Pan(Vector2 way, float dt)
        {
            if (way == Vector2.zero) return;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            wantFocus = OnIsland(wantFocus + turn * new Vector3(way.x, 0f, way.y) * (wantDistance * PanShare * dt));
        }

        public void Turn(float degrees) => wantYaw += degrees;

        /// toward: the spot to come closer to (it stays where it is on the screen); none: straight in or out.
        public void Zoom(float scroll, Vector3? toward = null)
        {
            if (Mathf.Abs(scroll) < 0.01f) return;
            float notches = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll;
            float was = wantDistance;
            wantDistance = Mathf.Clamp(wantDistance * Mathf.Pow(1f - ZoomPerNotch, notches), MinDistance, MaxDistance);
            if (toward.HasValue && wantDistance < was) wantFocus = OnIsland(Vector3.Lerp(toward.Value, wantFocus, wantDistance / was));
        }

        public void Snap()
        {
            focus = wantFocus;
            yaw = wantYaw;
            distance = wantDistance;
            Put();
        }

        public void Step(float dt)
        {
            float k = 1f - Mathf.Exp(-Catch * dt);
            focus = Vector3.Lerp(focus, wantFocus, k);
            yaw = Mathf.Lerp(yaw, wantYaw, k);
            distance = Mathf.Lerp(distance, wantDistance, k);
            Put();
        }

        void Put()
        {
            var look = Quaternion.Euler(Pitch, yaw, 0f);
            var p = focus - look * Vector3.forward * distance;
            p.y = Mathf.Max(p.y, Island.Height(p.x, p.z) + 3f);
            Cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(focus - p, Vector3.up));
            // From high up the haze starts further off, or the ground right below would fade too.
            RenderSettings.fogStartDistance = 90f + distance;
            RenderSettings.fogEndDistance = 330f + distance;
        }
    }
}
