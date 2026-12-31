using UnityEngine;

namespace Spork.FishStage
{
    /// The camera behind the fish. The mouse turns it (and the fish follows); it stays under the water, above the
    /// seabed and out of rocks.
    public class FishCamera : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public Transform target;
        public Bay bay;
        public bool follow = true;
        /// Where the camera looks from, in degrees: yaw round the up axis, pitch up and down (positive looks down).
        public float yaw, pitch = 12f;
        /// How far behind the fish it sits, in fish lengths (plus a little for its size).
        public float distance = 2.6f;
        /// The fish's length times its growth, so the camera backs off as it grows.
        public float fishLength = 2.6f;
        /// Eyes widen the view (pulls the camera back a little), as in the cell stage.
        public float sight = 1f;
        /// Degrees per pixel of mouse movement.
        public const float MouseTurn = 0.14f, MinPitch = -55f, MaxPitch = 70f;
        /// How quickly the camera catches up with where it wants to be.
        public const float Catch = 9f;

        public Quaternion Look => Quaternion.Euler(pitch, yaw, 0f);
        /// The way the camera faces flattened onto the ground, for strafing.
        public Vector3 Flat => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        public void Init(Camera cam, Transform followTarget, Bay b)
        {
            Cam = cam;
            target = followTarget;
            bay = b;
            if (target != null) yaw = target.eulerAngles.y;
            Snap();
        }

        public void Turn(Vector2 mouseDelta)
        {
            yaw += mouseDelta.x * MouseTurn;
            pitch = Mathf.Clamp(pitch - mouseDelta.y * MouseTurn, MinPitch, MaxPitch);
        }

        /// The scroll wheel: up zooms in toward the fish, down zooms out. One notch is 120.
        public const float MinDistance = 1.1f, MaxDistance = 5.5f, ZoomPerNotch = 0.12f;

        public void Zoom(float scroll)
        {
            if (Mathf.Abs(scroll) < 0.01f) return;
            // Some mice give 120 a notch, others 1.
            float notches = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll;
            distance = Mathf.Clamp(distance * (1f - notches * ZoomPerNotch), MinDistance, MaxDistance);
        }

        public Vector3 Focus => target.position + Vector3.up * fishLength * 0.45f;

        public Vector3 Wanted()
        {
            float back = fishLength * (distance + 0.25f * Mathf.Max(0f, sight - 1f)) + 1.2f;
            var focus = Focus;
            var p = focus - Look * Vector3.forward * back;
            if (bay != null)
            {
                // Stay above the sand and under the water.
                p.y = Mathf.Max(p.y, Bay.SeabedY(p.x, p.z) + 0.5f);
                p.y = Mathf.Min(p.y, Bay.WaterY - 0.25f);
                // Then come in toward the fish until nothing solid (a rock, the cave's wall) is between them,
                // so the fish is always in view, even inside the cave.
                var last = focus;
                bool clear = false;
                const int steps = 24;
                for (int i = 1; i <= steps; i++)
                {
                    var q = Vector3.Lerp(focus, p, i / (float)steps);
                    bool blocked = bay.Blocked(q, CamRadius);
                    // (Right next to a rock the first bit may touch it: only stop once there's been clear water.)
                    if (blocked && clear) { p = last; break; }
                    if (!blocked) { clear = true; last = q; }
                }
            }
            return p;
        }

        /// How much room the camera keeps from walls.
        public const float CamRadius = 0.45f;

        public void Snap()
        {
            if (Cam == null || target == null) return;
            Cam.transform.position = Wanted();
            Cam.transform.rotation = Quaternion.LookRotation(target.position + Vector3.up * fishLength * 0.45f - Cam.transform.position, Vector3.up);
        }

        public void Step(float dt)
        {
            if (!follow || Cam == null || target == null) return;
            var want = Wanted();
            Cam.transform.position = Vector3.Lerp(Cam.transform.position, want, 1f - Mathf.Exp(-Catch * dt));
            var aim = target.position + Vector3.up * fishLength * 0.45f;
            Cam.transform.rotation = Quaternion.Slerp(Cam.transform.rotation, Quaternion.LookRotation(aim - Cam.transform.position, Vector3.up), 1f - Mathf.Exp(-Catch * 1.5f * dt));
        }
    }
}
