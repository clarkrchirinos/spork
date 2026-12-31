using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Faint red lines that burst out of a big cell's mouths when it roars: a few waves of streaks fanning outward,
    /// fading as they go. They ride along with the cell and clean themselves up when done.
    public class RoarLines : MonoBehaviour
    {
        /// Waves of lines per mouth, the time between waves, lines per wave and how wide they fan out (degrees either side).
        public const int Waves = 3, PerWave = 5;
        public const float WaveGap = 0.18f, Spread = 38f;
        /// How long one line lives, how far it travels and its size, in the cell's own units (so big cells roar bigger).
        public const float LineLife = 0.7f, Travel = 2.6f, LineLength = 0.9f, LineWidth = 0.16f;
        public static readonly Color Red = new Color(1f, 0.14f, 0.1f, 0.32f);
        /// The mating call's waves: soft pink and a little stronger than the roar's red.
        public static readonly Color Pink = new Color(1f, 0.45f, 0.78f, 0.5f);
        Color color = Red;

        class Line
        {
            public Transform t;
            public Renderer r;
            public Vector3 from, dir;
            public float delay;
        }

        readonly List<Line> lines = new List<Line>();
        float start;

        /// How many lines are showing right now (for checks).
        public int Showing { get; private set; }

        public static RoarLines Make(CellBody body, Transform cell, Material mat, float now) => Make(body, cell, mat, now, Red, "Roar lines");

        /// The same burst of lines in another colour (pink for the mating call).
        public static RoarLines Make(CellBody body, Transform cell, Material mat, float now, Color color, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(cell, false);
            var rl = go.AddComponent<RoarLines>();
            rl.start = now;
            rl.color = color;
            if (mat == null) return rl;
            foreach (var (_, tip, _) in body.MouthTips())
            {
                var local = cell.InverseTransformPoint(tip);
                local.y = 0f;
                // Lines fan out the way the mouth faces: straight out from the middle of the cell.
                var outward = local.sqrMagnitude > 1e-4f ? local.normalized : Vector3.forward;
                local.y = 0.45f;
                for (int w = 0; w < Waves; w++)
                    for (int i = 0; i < PerWave; i++)
                    {
                        float a = Mathf.Lerp(-Spread, Spread, i / (PerWave - 1f)) + Random.Range(-5f, 5f);
                        var line = new GameObject("roar line").transform;
                        line.SetParent(go.transform, false);
                        line.gameObject.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
                        var r = line.gameObject.AddComponent<MeshRenderer>();
                        r.sharedMaterial = mat;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        var mpb = new MaterialPropertyBlock();
                        mpb.SetFloat("_Softness", 1f);
                        mpb.SetFloat("_Wobble", 0f);
                        r.SetPropertyBlock(mpb);
                        rl.lines.Add(new Line { t = line, r = r, from = local, dir = Quaternion.Euler(0f, a, 0f) * outward, delay = w * WaveGap + Random.Range(0f, 0.04f) });
                    }
            }
            rl.Step(now);
            return rl;
        }

        void Update()
        {
            if (Step(Time.time) == 0 && Time.time - start > Waves * WaveGap + LineLife + 0.1f) CellAssets.Kill(gameObject);
        }

        /// Moves every line on to time now. Returns how many are showing.
        public int Step(float now)
        {
            int showing = 0;
            foreach (var l in lines)
            {
                float k = (now - start - l.delay) / LineLife;
                bool on = k >= 0f && k < 1f;
                l.t.gameObject.SetActive(on);
                if (!on) continue;
                showing++;
                float ease = 1f - (1f - k) * (1f - k);
                l.t.localPosition = l.from + l.dir * (0.2f + ease * Travel);
                l.t.localRotation = Quaternion.LookRotation(l.dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                // Each line stretches out as it leaves, then thins and fades.
                l.t.localScale = new Vector3(LineWidth * (1f - k * 0.5f), LineLength * (0.6f + ease * 0.6f), 1f);
                CellAssets.Tint(l.r, new Color(color.r, color.g, color.b, color.a * Mathf.Sin(k * Mathf.PI)));
            }
            return Showing = showing;
        }
    }
}
