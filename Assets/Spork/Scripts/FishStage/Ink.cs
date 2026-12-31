using System.Collections.Generic;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.FishStage
{
    /// The ink sack's cloud: Q puffs a dark cloud behind the fish. Fish chasing it lose track of it for a few seconds,
    /// then the sack takes a while to fill up again.
    public class InkClouds : MonoBehaviour
    {
        /// How long chasers lose the fish, how long the cloud hangs in the water, how long the sack takes to refill,
        /// and how big the cloud grows.
        public const float HideTime = 4f, CloudTime = 5f, Refill = 8f, CloudRadius = 4.5f;
        public static readonly Color InkColor = new Color(0.07f, 0.03f, 0.12f, 0.9f);

        public class Cloud
        {
            public Vector3 centre;
            public float born;
            public readonly List<(Transform t, Vector3 drift, float size)> puffs = new List<(Transform, Vector3, float)>();
        }

        public readonly List<Cloud> clouds = new List<Cloud>();
        public float clock, readyAt, hiddenUntil = -99f;
        Material mat;

        public void Init(Material blob) => mat = blob;

        public bool Ready => clock >= readyAt;
        /// True while chasers can't see the player (just after a squirt).
        public bool Hiding => clock < hiddenUntil;
        /// How full the sack is again (1 = ready).
        public float Charge => Mathf.Clamp01(1f - (readyAt - clock) / Refill);

        /// Squirts a cloud at a spot, drifting back the way given. Returns false if the sack isn't full yet.
        public bool Squirt(Vector3 at, Vector3 back)
        {
            if (!Ready) return false;
            readyAt = clock + Refill;
            hiddenUntil = clock + HideTime;
            var c = new Cloud { centre = at, born = clock };
            var rnd = new System.Random(clouds.Count + (int)(clock * 10f));
            for (int i = 0; i < 14; i++)
            {
                var dir = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f);
                var card = FoodSpawner.Card(transform, mat, 1f, (float)rnd.NextDouble() * 6f);
                card.position = at;
                card.GetComponent<Renderer>().SetPropertyBlock(Block());
                c.puffs.Add((card, dir * 1.4f + back.normalized * 1.2f, 1.6f + (float)rnd.NextDouble() * 2.2f));
            }
            clouds.Add(c);
            return true;
        }

        MaterialPropertyBlock block;
        MaterialPropertyBlock Block()
        {
            if (block == null)
            {
                block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", InkColor);
            }
            return block;
        }

        public bool Inside(Vector3 p)
        {
            foreach (var c in clouds)
                if ((p - c.centre).magnitude < CloudRadius * Grow(clock - c.born)) return true;
            return false;
        }

        static float Grow(float age) => Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(age / 0.8f));

        public void Step(float dt, Camera cam)
        {
            clock += dt;
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                var c = clouds[i];
                float age = clock - c.born;
                if (age > CloudTime)
                {
                    foreach (var p in c.puffs) if (p.t != null) Spork.Cell.CellAssets.Kill(p.t.gameObject);
                    clouds.RemoveAt(i);
                    continue;
                }
                float fade = 1f - Mathf.InverseLerp(CloudTime * 0.6f, CloudTime, age);
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", new Color(InkColor.r, InkColor.g, InkColor.b, InkColor.a * fade));
                foreach (var p in c.puffs)
                {
                    float k = 1f - Mathf.Exp(-age * 1.5f);
                    p.t.position = c.centre + p.drift * k * 2f;
                    p.t.localScale = Vector3.one * p.size * Grow(age) * (1f + age * 0.15f);
                    if (cam != null) p.t.rotation = Quaternion.LookRotation(p.t.position - cam.transform.position);
                    p.t.GetComponent<Renderer>().SetPropertyBlock(mpb);
                }
            }
        }
    }
}
