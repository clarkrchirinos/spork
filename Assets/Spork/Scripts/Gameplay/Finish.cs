using Spork.Cell;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.Gameplay
{
    /// What makes a stage's picture look real, in one call for its camera: the sky as a lamp, the surface maps, the air, smooth
    /// edges, film tone, a little glow round bright things, and a little blur on what moves fast.
    public class Finish : MonoBehaviour
    {
        public enum Kind { Land, Sea, Cells, Space }

        public SkyLight sky;
        public Kind kind;
        Volume volume;
        Camera cam;
        Mesh whole;

        public static Finish On(Camera cam, Kind kind)
        {
            Surfaces.Ready();
            if (cam == null) return null;
            var f = new GameObject("Finish").AddComponent<Finish>();
            f.kind = kind;
            f.cam = cam;
            f.sky = SkyLight.For(cam);
            f.sky.transform.SetParent(f.transform, false);
            // Haze over the land. (Under water the murk does that.)
            f.sky.air = kind == Kind.Land ? new Vector4(0.68f, 115f, 34f, 0f) : Vector4.zero;
            f.sky.sunlight = kind == Kind.Land ? new Vector2(1.45f, 1.35f) : kind == Kind.Sea ? new Vector2(1.35f, 0.8f) : Vector2.one;
            f.sky.ground = kind == Kind.Land ? 1f : kind == Kind.Sea ? 0.5f : 0f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            // Everything on land and in the sea says how it moves, so each picture can lean on the ones before it. The cells are clear
            // jelly, which can't: they would leave trails.
            bool moves = kind == Kind.Land || kind == Kind.Sea;
            data.antialiasing = moves ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            if (moves)
            {
                ref var t = ref data.taaSettings;
                t.quality = TemporalAAQuality.High;
                t.baseBlendFactor = 0.88f;
                t.jitterScale = 0.85f;
                t.varianceClampScale = 0.9f;
                t.contrastAdaptiveSharpening = 0.45f;
            }
            f.Look(moves);
            f.sky.Whole();
            return f;
        }

        void Look(bool moves)
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.hideFlags = HideFlags.DontSave;
            volume.sharedProfile = p;
            p.Add<Tonemapping>(false).mode.Override(kind == Kind.Land || kind == Kind.Sea ? TonemappingMode.ACES : TonemappingMode.Neutral);
            var bloom = p.Add<Bloom>(false);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(kind == Kind.Land ? 0.42f : kind == Kind.Sea ? 0.55f : kind == Kind.Cells ? 0.9f : 1.3f);
            bloom.scatter.Override(0.68f);
            bloom.highQualityFiltering.Override(true);
            if (!moves)
            {
                // Deeper darks and richer lights, as through a good lens.
                var g = p.Add<ColorAdjustments>(false);
                g.postExposure.Override(kind == Kind.Cells ? 0.12f : 0.35f);
                g.contrast.Override(kind == Kind.Cells ? 30f : 34f);
                g.saturation.Override(14f);
            }
            if (moves)
            {
                var c = p.Add<ColorAdjustments>(false);
                c.postExposure.Override(kind == Kind.Land ? 0.56f : 0.5f);
                c.contrast.Override(12f);
                c.saturation.Override(kind == Kind.Land ? -4f : 6f);
                // Cooler shade, warmer light, as on film.
                var s = p.Add<SplitToning>(false);
                s.shadows.Override(new Color(0.42f, 0.48f, 0.58f));
                s.highlights.Override(new Color(0.56f, 0.51f, 0.44f));
                s.balance.Override(10f);
                var v = p.Add<Vignette>(false);
                v.intensity.Override(0.22f);
                v.smoothness.Override(0.55f);
                v.color.Override(new Color(0.02f, 0.02f, 0.07f));
                var b = p.Add<MotionBlur>(false);
                b.mode.Override(MotionBlurMode.CameraAndObjects);
                b.quality.Override(MotionBlurQuality.Medium);
                b.intensity.Override(0.16f);
                b.clamp.Override(0.03f);
            }
        }

        /// Sunbeams in the air, for this camera only (pictures of things have none).
        void LateUpdate()
        {
            if (kind != Kind.Land || cam == null || !cam.isActiveAndEnabled) return;
            if (whole == null)
            {
                whole = new Mesh { name = "whole screen", hideFlags = HideFlags.HideAndDontSave, vertices = new Vector3[3] };
                whole.triangles = new[] { 0, 1, 2 };
            }
            var p = new RenderParams(Sea.Look("SunBeams")) { camera = cam, worldBounds = new Bounds(cam.transform.position + cam.transform.forward * 5f, Vector3.one * 8f), shadowCastingMode = ShadowCastingMode.Off };
            Graphics.RenderMesh(p, whole, 0, Matrix4x4.identity);
        }

        void OnDestroy()
        {
            if (whole != null) CellAssets.Kill(whole);
            if (volume != null && volume.sharedProfile != null) CellAssets.Kill(volume.sharedProfile);
        }
    }
}
