using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The view from above, as in the tribe stage (see TribeCamera), over the whole sea: from right over the roofs until all the
    /// islands are toys in the water.
    public class SeaCamera : MonoBehaviour
    {
        public Camera Cam { get; private set; }

        /// The spot it looks at, how it is turned and how far off it is; and the same as wanted (it glides there).
        public Vector3 focus, wantFocus;
        public float yaw, wantYaw;
        public float distance = StartDistance, wantDistance = StartDistance;

        public const float MinDistance = 7f, MaxDistance = 1700f, StartDistance = 60f, CityDistance = 75f;
        /// How steeply it looks down: from closest by, from as far as the tribe stage goes, and from furthest off.
        public const float LowPitch = 32f, HighPitch = 58f, TopPitch = 68f, HighFrom = 115f;
        /// Moving: this share of the distance each second. One notch of the wheel: this share nearer, and more once it is high up.
        public const float PanShare = 0.95f, TurnRate = 95f, DragTurn = 0.22f, ZoomPerNotch = 0.13f, ZoomHigh = 0.2f, Catch = 9f;

        SeaWorld world;

        public static float PitchAt(float distance) => distance < HighFrom ? Mathf.Lerp(LowPitch, HighPitch, Mathf.Sqrt(Mathf.InverseLerp(MinDistance, HighFrom, distance)))
            : Mathf.Lerp(HighPitch, TopPitch, Mathf.InverseLerp(Mathf.Log(HighFrom), Mathf.Log(MaxDistance), Mathf.Log(distance)));
        public float Pitch => PitchAt(distance);
        /// 0 as near as in the tribe stage, 1 when the islands are toys.
        public float Far => Mathf.InverseLerp(Mathf.Log(HighFrom), Mathf.Log(1100f), Mathf.Log(distance));

        public void Init(Camera cam, SeaWorld w, Vector3 at)
        {
            (Cam, world) = (cam, w);
            LookAt(at);
            Snap();
        }

        public void LookAt(Vector3 at, float from = 0f)
        {
            wantFocus = InSea(at);
            if (from > 0f) wantDistance = Mathf.Clamp(from, MinDistance, MaxDistance);
        }

        /// The same spot on the land or the water, or the nearest one that is still in this sea. (From far off the hills are left out.)
        Vector3 InSea(Vector3 p)
        {
            var q = Vector2.ClampMagnitude(new Vector2(p.x, p.z), SeaWorld.Reach);
            return new Vector3(q.x, world.Top(q.x, q.y) * Mathf.InverseLerp(900f, 200f, wantDistance), q.y);
        }

        /// way: x to the right, y away from the viewer.
        public void Pan(Vector2 way, float dt)
        {
            if (way == Vector2.zero) return;
            wantFocus = InSea(wantFocus + Quaternion.Euler(0f, yaw, 0f) * new Vector3(way.x, 0f, way.y) * (wantDistance * PanShare * dt));
        }

        public void Turn(float degrees) => wantYaw += degrees;

        /// toward: the spot to come closer to (it stays where it is on the screen); none: straight in or out.
        public void Zoom(float scroll, Vector3? toward = null)
        {
            if (Mathf.Abs(scroll) < 0.01f) return;
            float notches = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll, was = wantDistance;
            float step = Mathf.Lerp(ZoomPerNotch, ZoomHigh, Mathf.InverseLerp(60f, 250f, was));
            wantDistance = Mathf.Clamp(wantDistance * Mathf.Pow(1f - step, notches), MinDistance, MaxDistance);
            if (toward.HasValue && wantDistance < was) wantFocus = InSea(Vector3.Lerp(toward.Value, wantFocus, wantDistance / was));
        }

        public void Snap() { (focus, yaw, distance) = (wantFocus, wantYaw, wantDistance); Put(); }

        public void Step(float dt)
        {
            float k = 1f - Mathf.Exp(-Catch * dt);
            focus = Vector3.Lerp(focus, wantFocus, k);
            yaw = Mathf.Lerp(yaw, wantYaw, k);
            // (By its share, so coming down from very high takes no longer than from low.)
            distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(distance), Mathf.Log(wantDistance), k));
            Put();
        }

        void Put()
        {
            var look = Quaternion.Euler(Pitch, yaw, 0f);
            var p = focus - look * Vector3.forward * distance;
            p.y = Mathf.Max(p.y, world.Top(p.x, p.z) + 3f);
            Cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(focus - p, Vector3.up));
            Cam.nearClipPlane = Mathf.Clamp(distance * 0.02f, 0.15f, 8f);
            Cam.farClipPlane = 1500f + distance * 3.2f;
            // Near by as hazy as ever; the higher, the clearer.
            RenderSettings.fogStartDistance = 110f + distance * 1.5f;
            RenderSettings.fogEndDistance = Mathf.Lerp(700f, 1400f, Far) + distance * 2.2f;
        }
    }
}
