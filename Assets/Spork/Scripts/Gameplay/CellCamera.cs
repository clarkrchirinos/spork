using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.Gameplay
{
    /// Top-down camera that looks straight down on the player's cell and follows it. Scroll to zoom.
    public class CellCamera : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public Transform target;
        public bool follow = true;
        public float pitch = 90f, yaw = 0f, distance = 20f;
        /// Sight from eyes pulls the camera back a little.
        public float sight;
        /// The cell grows in each new zone; the camera backs off to match.
        public float grow = 1f;

        float zoom = 1f;
        /// Extra zoom for close-ups (1 = normal, smaller = closer), such as zooming into the egg after mating.
        public float closeUp = 1f;
        Vector3 focus;
        /// How far from the middle of the picture its corners see, on the water.
        public float ViewReach { get; private set; } = 25f;

        public void Init(Camera cam, Transform followTarget)
        {
            Cam = cam;
            target = followTarget;
            Snap();
        }

        public void Snap()
        {
            if (target != null) focus = Flat(target.position);
            Apply();
        }

        void LateUpdate()
        {
            if (!follow || target == null || Cam == null) return;
            var game = CellStageGame.Instance;
            if (game != null && game.Paused) return;
            var mouse = Mouse.current;
            if (mouse != null && (game == null || !game.PointerOverUI))
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f) zoom = Mathf.Clamp(zoom * (s > 0 ? 0.9f : 1.1f), 0.55f, 1.8f);
            }
            focus = Vector3.Lerp(focus, Flat(target.position), 1f - Mathf.Exp(-6f * Time.deltaTime));
            Apply();
        }

        /// The camera stays level with the water, so a cell rising toward it gets bigger on screen.
        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);

        void Apply()
        {
            if (Cam == null) return;
            float d = distance * zoom * grow * (1f + sight * 0.12f) * closeUp;
            ViewReach = d * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Sqrt(1f + Cam.aspect * Cam.aspect);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * d, rot);
        }
    }
}
