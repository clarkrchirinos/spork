using UnityEngine;

namespace Spork.Creature
{
    /// An eye that looks about and blinks: a glossy ball under an upper and a lower eyelid. In "frame" the eye looks out
    /// along +Z with +Y up.
    public class CreatureEye : MonoBehaviour
    {
        public Transform frame, ball, upper, lower;
        /// Which way the front of the creature is, across the eye (-1 or 1): a frowning lid hangs lower there.
        public float front = -1f;
        public float phase;
        /// 0 = wide open and friendly, 1 = a frown (meat eaters).
        public float frown;
        /// How much further back the upper lid is pulled, in degrees (cells are seen from above, past the lid).
        public float wide;
        /// Held shut this much (0..1), whatever the blinking does.
        public float shut;

        public const float BlinkTime = 0.18f, MaxTurn = 24f;
        /// How closed the lids are right now, 0..1.
        public float Closed { get; private set; }

        /// gaze: the way to look (a direction in the world, the same one for all of a creature's eyes, so they move together);
        /// null = straight ahead, glancing about now and then.
        public void Animate(float t, Vector3? gaze)
        {
            t += phase;
            float every = 3.1f + phase % 1.9f;
            float k = Mathf.Repeat(t, every) / BlinkTime;
            Closed = Mathf.Max(shut, k < 1f ? Mathf.Sin(k * Mathf.PI) : 0f);
            float open = Mathf.Lerp(51f, 38f, frown) + wide;
            float roll = -front * 15f * frown;
            upper.localRotation = Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(Mathf.Lerp(-open, 6f, Closed), 0f, 0f);
            lower.localRotation = Quaternion.Euler(Mathf.Lerp(Mathf.Lerp(60f, 50f, frown), 4f, Closed), 0f, 0f);

            Quaternion want;
            if (gaze.HasValue)
            {
                // How far the gaze goes across this eye, smoothly up to MaxTurn: it never sticks at the edge, so an eye on
                // the far side of the head keeps moving with the near one.
                var d = frame.InverseTransformDirection(gaze.Value).normalized;
                want = Quaternion.Euler(-d.y * MaxTurn, d.x * MaxTurn, 0f);
            }
            else
            {
                // A glance to one side, held for a moment.
                float g = Mathf.Floor(t * 0.45f);
                float gx = Mathf.Sin(g * 12.9f) * 9f, gy = Mathf.Sin(g * 7.3f) * 14f;
                want = Quaternion.Euler(gx, gy, 0f);
            }
            ball.localRotation = Quaternion.Slerp(ball.localRotation, want, 0.25f);
        }
    }
}
