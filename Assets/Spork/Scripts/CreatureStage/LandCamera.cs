using UnityEngine;

namespace Spork.CreatureStage
{
    /// The camera behind the creature, as in the fish stage: the mouse turns it, the scroll wheel zooms, it stays above
    /// the ground and comes in toward the creature when a tree or rock would hide it.
    public class LandCamera : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public Transform target;
        public Island island;
        /// Another ground than the island (see LandPlayer).
        public IGround ground;
        float HeightAt(float x, float z) => ground != null ? ground.HeightAt(x, z) : Island.Height(x, z);
        bool following = true;
        /// (While something else moves the camera it has its usual width.)
        public bool follow { get => following; set { following = value; if (!value && Cam != null && width > 0f) Cam.fieldOfView = width; } }
        /// How wide it usually sees; and 1 while the creature sprints, which makes it a little wider.
        float width, dip, shake, shaking;
        public float rush;
        public const float RushWidth = 7f;
        /// 1 while something as high as a house stands before it: the view is wider, further back and higher, and one can look further up.
        public float wide;
        public const float GiantWidth = 14f;
        public float yaw, pitch = 16f;
        public float distance = 2.6f;
        /// The creature's size (its length or height), so the camera stands further back from a big one.
        public float creatureSize = 2.4f;
        /// How high above its feet to look (the creature's middle).
        public float lookHeight = 0.8f;
        public const float MouseTurn = 0.14f, MinPitch = -20f, MaxPitch = 70f, Catch = 9f;
        public const float MinDistance = 1.1f, MaxDistance = 6f, ZoomPerNotch = 0.12f, CamRadius = 0.35f;

        public Quaternion Look => Quaternion.Euler(pitch, yaw, 0f);
        public Vector3 Flat => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        public void Init(Camera cam, Transform followTarget, Island i)
        {
            Cam = cam;
            width = cam != null ? cam.fieldOfView : 0f;
            target = followTarget;
            island = i;
            if (target != null) yaw = target.eulerAngles.y;
            Snap();
        }

        public void Turn(Vector2 mouseDelta)
        {
            yaw += mouseDelta.x * MouseTurn;
            pitch = Mathf.Clamp(pitch - mouseDelta.y * MouseTurn, MinPitch - 12f * wide, MaxPitch);
        }

        public void Zoom(float scroll)
        {
            if (Mathf.Abs(scroll) < 0.01f) return;
            float notches = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll;
            distance = Mathf.Clamp(distance * (1f - notches * ZoomPerNotch), MinDistance, MaxDistance);
        }

        public Vector3 Focus => target.position + Vector3.up * (lookHeight + 1.3f * wide);

        public Vector3 Wanted()
        {
            var focus = Focus;
            float back = creatureSize * distance + 1.2f + 3f * wide;
            var p = focus - Look * Vector3.forward * back;
            IGround land = ground ?? island;
            if (ground == null && island == null) return p;
            p.y = Mathf.Max(p.y, HeightAt(p.x, p.z) + 0.6f);
            // Come in toward the creature until nothing solid is between them.
            var last = focus;
            bool clear = false;
            const int steps = 24;
            for (int i = 1; i <= steps; i++)
            {
                var q = Vector3.Lerp(focus, p, i / (float)steps);
                bool blocked = land.Blocked(q, CamRadius);
                if (blocked && clear) { p = last; break; }
                if (!blocked) { clear = true; last = q; }
            }
            p.y = Mathf.Max(p.y, HeightAt(p.x, p.z) + 0.4f);
            return p;
        }

        public void Snap()
        {
            if (Cam == null || target == null) return;
            Cam.transform.position = Wanted();
            Cam.transform.rotation = Quaternion.LookRotation(Focus - Cam.transform.position, Vector3.up);
        }

        /// The creature came down this fast: the view gives a little with it.
        public void Dip(float speed) => dip = Mathf.Max(dip, Mathf.InverseLerp(1f, 11f, speed) * 0.4f * creatureSize);

        /// Something heavy hit the ground: the view trembles this much (0..1).
        public void Shake(float much) => shake = Mathf.Max(shake, Mathf.Clamp01(much));

        public void Step(float dt)
        {
            if (!follow || Cam == null || target == null) return;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, width + RushWidth * rush + GiantWidth * wide, 1f - Mathf.Exp(-5f * dt));
            var to = Wanted();
            to.y = Mathf.Max(to.y - dip, Mathf.Min(to.y, HeightAt(to.x, to.z) + 0.4f));
            dip *= Mathf.Exp(-7f * dt);
            Cam.transform.position = Vector3.Lerp(Cam.transform.position, to, 1f - Mathf.Exp(-Catch * dt));
            Cam.transform.rotation = Quaternion.Slerp(Cam.transform.rotation, Quaternion.LookRotation(Focus - Cam.transform.position, Vector3.up), 1f - Mathf.Exp(-Catch * 1.5f * dt));
            if (shake > 0.01f)
            {
                shaking += dt;
                Cam.transform.rotation *= Quaternion.Euler(Mathf.Sin(shaking * 47f) * shake, Mathf.Sin(shaking * 39f + 1f) * shake * 0.7f, 0f);
                shake *= Mathf.Exp(-5f * dt);
            }
        }

        /// Where a point on the screen lands on the ground (for click-to-walk), by stepping along the ray.
        public bool GroundUnder(Vector2 screen, out Vector3 hit)
        {
            hit = Vector3.zero;
            return Cam != null && GroundUnder(Cam.ScreenPointToRay(screen), out hit);
        }

        /// Where a ray meets the ground (from any camera).
        public static bool GroundUnder(Ray ray, out Vector3 hit)
        {
            hit = Vector3.zero;
            float t = 0f, prev = 0f;
            for (int i = 0; i < 600; i++)
            {
                var p = ray.GetPoint(t);
                if (p.y <= Island.Height(p.x, p.z))
                {
                    // Narrow it down between the last two steps.
                    float a = prev, b = t;
                    for (int k = 0; k < 12; k++)
                    {
                        float m = (a + b) * 0.5f;
                        var q = ray.GetPoint(m);
                        if (q.y <= Island.Height(q.x, q.z)) b = m; else a = m;
                    }
                    hit = ray.GetPoint(b);
                    return true;
                }
                prev = t;
                t += 0.5f + t * 0.01f;
                if (t > 400f) break;
            }
            return false;
        }
    }
}
