using Spork.Cell;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.FishStage
{
    /// What the camera sees of the water itself: the specks, bubbles and beams of light round it, and the change of air when it
    /// comes up out of the sea (a clear view in place of the blue-green murk).
    /// (Runs after everything else, so the camera is already where it will be for this picture.)
    [DefaultExecutionOrder(1000)]
    public class SeaView : MonoBehaviour
    {
        public static readonly Color AirHaze = new Color(0.8f, 0.91f, 0.95f);
        /// How far you can see: the murk under water, and the haze in the air.
        public const float WaterMurk = 0.022f, AirMurk = 0.006f;
        /// The water is pale and green near the top and a deep blue far down (times the water's own colour).
        static readonly Color Shallow = new Color(1.6f, 1.2f, 1.06f), Deep = new Color(0.42f, 0.66f, 0.86f);
        static readonly int Tint = Shader.PropertyToID("_SporkMurk");
        public static Color MurkAt(float y)
        {
            var c = Color.Lerp(Shallow, Deep, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Bay.WaterY - 1.5f, Bay.WaterY - Bay.MaxDepth, y)));
            c.a = 1f;
            return c;
        }

        Camera cam;
        Transform specks, bubbles, beams;
        float murk = WaterMurk;
        public bool InAir { get; private set; }

        SeaGarden garden;

        public void Init(Camera c, SeaGarden g)
        {
            garden = g;
            cam = c;
            specks = Sea.Specks(transform, "SeaSpecks", 460, 40f);
            bubbles = Sea.Specks(transform, "SeaBubbles", 110, 40f, 8);
            beams = Sea.Beams(transform, "SeaRays", 44, 60f);
            RenderPipelineManager.beginCameraRendering += Before;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            Shader.SetGlobalColor(Tint, Color.clear);
        }

        void LateUpdate() { if (cam != null) Follow(); }

        void Before(ScriptableRenderContext _, Camera c)
        {
            // (In the editor's checks the scene can be closed without this being told.)
            if (this == null) { RenderPipelineManager.beginCameraRendering -= Before; return; }
            // (The fog must not change here: once drawing has begun, Unity never hands the change to the graphics card.)
            if (c == cam) Surround();
        }

        void Surround()
        {
            var p = cam.transform.position;
            specks.position = bubbles.position = beams.position = p;
            if (garden != null) garden.SeenFrom(p);
        }

        /// Keeps everything round the camera, and the fog right for where it is.
        public void Follow()
        {
            Surround();
            var p = cam.transform.position;
            bool air = p.y > Bay.WaterY;
            var tint = MurkAt(p.y);
            Shader.SetGlobalColor(Tint, tint);
            if (!air) RenderSettings.fogColor = Bay.Water * tint;
            if (air == InAir) return;
            InAir = air;
            if (air) murk = RenderSettings.fogDensity;
            RenderSettings.fogDensity = air ? AirMurk : murk;
            if (air) RenderSettings.fogColor = AirHaze;
        }
    }
}
