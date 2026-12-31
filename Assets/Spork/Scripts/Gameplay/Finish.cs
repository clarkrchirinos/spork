using Spork.Cell;
using Spork.Menu;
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
        static Finish water;
        CreatureStage.Puffs spray;

        // A single bounded set of bright specks per water stage. It uses its own
        // random sequence, so drawing a hit cannot change an encounter or drop.
        public static void Splash(Vector3 at, float radius)
        {
            if (water == null || water.cam == null || !water.isActiveAndEnabled) return;
            float size = Mathf.Clamp(radius, 0.22f, 4f);
            if ((water.cam.transform.position - at).sqrMagnitude > 6400f * Mathf.Max(1f, size * size)) return;
            if (water.spray == null)
            {
                water.spray = new GameObject("Disturbed water").AddComponent<CreatureStage.Puffs>();
                water.spray.transform.SetParent(water.transform, false);
                water.spray.Init(water.cam);
            }
            var p = water.spray;
            for (int i = 0; i < 12; i++)
            {
                float a = (i + p.R(-0.35f, 0.35f)) * (Mathf.PI / 6f);
                var dir = new Vector3(Mathf.Cos(a), p.R(0.05f, 0.8f), Mathf.Sin(a));
                p.Add(at + dir * (size * 0.68f), dir * (size * p.R(1.8f, 3.8f)), p.R(0.32f, 0.68f),
                    size * 0.095f, size * 0.048f, new Color(0.68f, 0.96f, 1.15f, 0.83f), -size, 1f);
            }
        }

        public static Finish On(Camera cam, Kind kind)
        {
            Surfaces.Ready();
            if (cam == null) return null;
            var f = new GameObject("Finish").AddComponent<Finish>();
            f.kind = kind;
            if (kind == Kind.Cells || kind == Kind.Sea) water = f;
            f.cam = cam;
            f.sky = SkyLight.For(cam);
            f.sky.transform.SetParent(f.transform, false);
            // Haze over the land. (Under water the murk does that.)
            f.sky.air = kind == Kind.Land ? new Vector4(0.68f, 115f, 34f, 0f) : Vector4.zero;
            f.sky.sunlight = kind == Kind.Land ? new Vector2(1.45f, 1.35f) : kind == Kind.Sea ? new Vector2(1.35f, 0.8f) : Vector2.one;
            f.sky.ground = kind == Kind.Land ? 1f : kind == Kind.Sea ? 0.5f : 0f;
            f.Look(kind == Kind.Land || kind == Kind.Sea);
            f.ApplyQuality();
            f.sky.Whole();
            return f;
        }

        // URP owns this double buffer. Request it only for the gameplay view. At the start
        // of rendering, before URP swaps its buffers, Current still holds the last completed frame.
        static readonly int HasScene = Shader.PropertyToID("_SporkHasScene"),
            SceneColor = Shader.PropertyToID("_SporkSceneColor"), SceneDepth = Shader.PropertyToID("_SporkSceneDepth"),
            SceneMatrix = Shader.PropertyToID("_SporkSceneMatrix");
        Matrix4x4 previous;
        Vector3 previousPosition, previousDirection;
        Vector2 previousClip;
        Vector2Int previousSize;
        bool requested;
        public bool HasReflections { get; private set; }

        ICameraHistoryReadAccess subscribed;
        void Gather(IPerFrameHistoryAccessTracker access)
        {
            if (!requested) return;
            access.RequestAccess<RawColorHistory>();
            access.RequestAccess<RawDepthHistory>();
        }

        void OnEnable()
        {
            if (cam != null && volume != null) ApplyQuality();
            RenderPipelineManager.beginCameraRendering += BeforePicture;
            RenderPipelineManager.endCameraRendering += AfterPicture;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforePicture;
            RenderPipelineManager.endCameraRendering -= AfterPicture;
            if (subscribed != null) subscribed.OnGatherHistoryRequests -= Gather;
            subscribed = null;
            requested = HasReflections = false;
            Shader.SetGlobalFloat(HasScene, 0f);
        }

        void AfterPicture(ScriptableRenderContext context, Camera view)
        {
            if (view == cam) Shader.SetGlobalFloat(HasScene, 0f);
        }

        void BeforePicture(ScriptableRenderContext context, Camera view)
        {
            if (view != cam) return;
            Shader.SetGlobalFloat(HasScene, 0f);
            HasReflections = false;
            if (kind == Kind.Cells || simple || view.orthographic || view.pixelWidth < 384)
            {
                requested = false;
                return;
            }
            var history = view.GetUniversalAdditionalCameraData().history;
            if (history == null) return;
            if (history != subscribed)
            {
                if (subscribed != null) subscribed.OnGatherHistoryRequests -= Gather;
                subscribed = history;
                subscribed.OnGatherHistoryRequests += Gather;
                requested = false;
            }
            var clip = new Vector2(view.nearClipPlane, view.farClipPlane);
            var size = new Vector2Int(view.pixelWidth, view.pixelHeight);
            var pose = view.transform;
            // Discard cuts, changed projection depth ranges and stale render sizes.
            if (requested && size == previousSize && clip == previousClip &&
                (pose.position - previousPosition).sqrMagnitude < 16f && Vector3.Dot(pose.forward, previousDirection) > 0.94f)
            {
                var color = history.GetHistoryForRead<RawColorHistory>()?.GetCurrentTexture()?.rt;
                var depth = history.GetHistoryForRead<RawDepthHistory>()?.GetCurrentTexture()?.rt;
                if (color != null && depth != null && color.IsCreated() && depth.IsCreated() &&
                    color.width == depth.width && color.height == depth.height)
                {
                    Shader.SetGlobalMatrix(SceneMatrix, previous);
                    Shader.SetGlobalTexture(SceneColor, color);
                    Shader.SetGlobalTexture(SceneDepth, depth, depth.depth > 0 ? RenderTextureSubElement.Depth : RenderTextureSubElement.Color);
                    Shader.SetGlobalFloat(HasScene, 1f);
                    HasReflections = true;
                }
            }
            previous = GL.GetGPUProjectionMatrix(view.nonJitteredProjectionMatrix, true) * view.worldToCameraMatrix;
            previousPosition = pose.position;
            previousDirection = pose.forward;
            previousSize = size;
            previousClip = clip;
            requested = true;
        }

        static readonly int SimpleId = Shader.PropertyToID("_SporkSimple");
        bool simple;

        // Both profiles share the same framing, exposure, light direction and level geometry.
        // The lighter path skips temporal buffers, contact tracing and volumetric shafts.
        internal void ApplyQuality()
        {
            if (cam == null || volume == null) return;
            simple = GameSettings.SimpleGraphics;
            Shader.SetGlobalFloat(SimpleId, simple ? 1f : 0f);
            requested = HasReflections = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            bool motion = kind == Kind.Land || kind == Kind.Sea;
            data.antialiasing = simple ? AntialiasingMode.FastApproximateAntialiasing :
                motion ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            if (motion && !simple)
            {
                ref var taa = ref data.taaSettings;
                taa.quality = TemporalAAQuality.High;
                taa.baseBlendFactor = 0.84f;
                taa.jitterScale = 0.85f;
                taa.varianceClampScale = 0.85f;
                taa.contrastAdaptiveSharpening = 0.39f;
            }
            var profile = volume.sharedProfile;
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.highQualityFiltering.Override(!simple);
                bloom.downscale.Override(simple ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half);
                bloom.maxIterations.Override(simple ? 4 : 6);
            }
            if (profile.TryGet(out MotionBlur blur)) blur.active = !simple;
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
            bloom.threshold.Override(kind == Kind.Space ? 1.27f : 1.14f);
            bloom.intensity.Override(kind == Kind.Land ? 0.34f : kind == Kind.Sea ? 0.41f : kind == Kind.Cells ? 0.69f : 0.72f);
            bloom.scatter.Override(0.61f);
            bloom.clamp.Override(9f);
            if (!moves)
            {
                // Deeper darks and richer lights, as through a good lens.
                var g = p.Add<ColorAdjustments>(false);
                g.postExposure.Override(kind == Kind.Cells ? 0.1f : 0.07f);
                g.contrast.Override(kind == Kind.Cells ? 26f : 23f);
                g.saturation.Override(kind == Kind.Cells ? 9f : 4f);
            }
            if (moves)
            {
                var c = p.Add<ColorAdjustments>(false);
                c.postExposure.Override(kind == Kind.Land ? 0.42f : 0.4f);
                c.contrast.Override(12f);
                c.saturation.Override(kind == Kind.Land ? -4f : 6f);
                // Cooler shade, warmer light, as on film.
                var s = p.Add<SplitToning>(false);
                s.shadows.Override(new Color(0.42f, 0.48f, 0.58f));
                s.highlights.Override(new Color(0.56f, 0.51f, 0.44f));
                s.balance.Override(10f);
                var v = p.Add<Vignette>(false);
                v.intensity.Override(0.17f);
                v.smoothness.Override(0.55f);
                v.color.Override(new Color(0.02f, 0.02f, 0.07f));
                var b = p.Add<MotionBlur>(false);
                b.mode.Override(MotionBlurMode.CameraAndObjects);
                b.quality.Override(MotionBlurQuality.Medium);
                b.intensity.Override(0.105f);
                b.clamp.Override(0.016f);
            }
        }

        /// Sunbeams in the air, for this camera only (pictures of things have none).
        void LateUpdate()
        {
            if (spray != null && spray.Count > 0) spray.Step(Time.deltaTime);
            if (simple || kind != Kind.Land || cam == null || !cam.isActiveAndEnabled) return;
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
            if (water == this) water = null;
            if (whole != null) CellAssets.Kill(whole);
            if (volume != null && volume.sharedProfile != null) CellAssets.Kill(volume.sharedProfile);
        }
    }
}
