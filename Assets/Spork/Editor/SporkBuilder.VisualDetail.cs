using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        [MenuItem("Spork/Check Visual Detail")]
        public static void CheckVisualDetail()
        {
            int failed = 0;
            void Expect(bool result, string text)
            {
                if (!result) failed++;
                Debug.Log("[Spork] visual detail: " + (result ? "ok    " : "WRONG ") + text);
            }

            SaveGame.pathOverride = TestSavePath(true);
            bool previous = GameSettings.SimpleGraphics;
            int preference = PlayerPrefs.GetInt(GameSettings.GraphicsKey, -1);
            try
            {
                GameSettings.UseSimpleGraphics(false);
                var g = OpenCreatureStage();
                var finish = Object.FindAnyObjectByType<Finish>();
                var view = g.cam.Cam;
                var data = view.GetUniversalAdditionalCameraData();
                var start = view.transform.localToWorldMatrix;
                float field = view.fieldOfView, near = view.nearClipPlane, far = view.farClipPlane;
                var profile = finish.GetComponent<Volume>().sharedProfile;
                Expect(data.antialiasing == AntialiasingMode.TemporalAntiAliasing &&
                    profile.TryGet(out MotionBlur blur) && blur.active && blur.clamp.value <= 0.02f,
                    "land has temporal smoothing and a short shutter");
                GameSettings.UseSimpleGraphics(true);
                Expect(data.antialiasing == AntialiasingMode.FastApproximateAntialiasing &&
                    Shader.GetGlobalFloat("_SporkSimple") == 1f && !finish.HasReflections &&
                    profile.TryGet(out MotionBlur lowBlur) && !lowBlur.active &&
                    profile.TryGet(out Bloom bloom) && bloom.downscale.value == BloomDownscaleMode.Quarter,
                    "simple graphics switches off expensive passes and retains smooth edges");
                GameSettings.UseSimpleGraphics(false);
                Expect(data.antialiasing == AntialiasingMode.TemporalAntiAliasing &&
                    Shader.GetGlobalFloat("_SporkSimple") == 0f && start == view.transform.localToWorldMatrix &&
                    field == view.fieldOfView && near == view.nearClipPlane && far == view.farClipPlane,
                    "switching back preserves camera position and projection");
                Expect(PlayerPrefs.GetInt(GameSettings.GraphicsKey, -1) == preference,
                    "previewing profiles leaves the saved preference alone");

                var mark = Resources.Load<Shader>("Look/Footprints");
                var prints = g.look.GetComponentInChildren<Footprints>();
                Expect(mark != null && mark.isSupported && !ShaderUtil.ShaderHasError(mark) && prints != null &&
                    prints.GetComponent<MeshFilter>().sharedMesh.vertexCount == Footprints.Capacity * 4,
                    "all footprints share one bounded mesh and a working shader");

                var model = new GameObject("Foot contact test").AddComponent<CreatureBody>();
                var design = CreatureDesign.Starter();
                model.Build(design);
                model.groundAt = v => v.x * 0.1f;
                model.walk = 0.65f;
                model.stride = 0.14f;
                model.Tick(1f / 60f, 1f);
                model.Animate(0f);
                var planted = design.legs.OrderBy(l => {
                    var p = model.FootWorld(l.uid);
                    return Mathf.Abs(p.y - model.groundAt(p));
                }).First();
                var anchor = model.FootWorld(planted.uid);
                var root = new Vector3(0.042f, 0.0042f, 0.02f);
                var turn = Quaternion.Euler(0f, 7f, 0f);
                model.transform.SetPositionAndRotation(root, turn);
                model.Tick(1f / 60f, 1f);
                model.Animate(1f / 60f);
                Expect((model.FootWorld(planted.uid) - anchor).sqrMagnitude < 1e-7f &&
                    Mathf.Abs(anchor.y - model.groundAt(anchor)) < 1e-4f,
                    "a planted foot holds its ground on a slope while turning and sidestepping");
                Expect(model.transform.position == root && model.transform.rotation == turn,
                    "solving for the feet does not move or steer the creature");
                model.transform.position = new Vector3(6f, 0.6f, 1f);
                model.Tick(1f / 60f, 1f);
                model.Animate(2f / 60f);
                Expect((model.FootWorld(planted.uid) - model.transform.position).magnitude < 2f,
                    "a cut releases the old contact point");
                Object.DestroyImmediate(model.gameObject);

                var piece = new Works().Of(Craft.Kind.Iron, Color.white);
                piece.Box(Vector3.zero, 2f, 1f, 1.5f);
                var mesh = piece.Build("Test bevel");
                Expect((mesh.bounds.size - new Vector3(2f, 1f, 1.5f)).sqrMagnitude < 1e-5f &&
                    Mathf.Abs(mesh.bounds.min.y) < 1e-5f && mesh.normals.Any(n => n.y > 0.15f && n.y < 0.95f),
                    "bevels catch the light and keep the original footprint and height");
                Object.DestroyImmediate(mesh);
            }
            finally { GameSettings.UseSimpleGraphics(previous); }
            Debug.Log("[Spork] visual detail: " + (failed == 0 ? "PASSED" : "FAILED (" + failed + ")"));
        }
    }
}
