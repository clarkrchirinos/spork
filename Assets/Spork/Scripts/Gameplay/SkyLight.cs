using Spork.Cell;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.Gameplay
{
    /// The sky as a lamp: the stage's own sky, drawn into a cube with its real brightness, blurred step by step for rougher and
    /// rougher surfaces, and added up into the light from all round. A little each frame, so it goes along with the time of day.
    public class SkyLight : MonoBehaviour
    {
        public const int Side = 128, Steps = 7, SoftSide = 16;
        /// Seconds between two pictures of the sky.
        public const float Again = 0.4f;

        static readonly int CubeId = Shader.PropertyToID("_SporkSkyCube"), SoftId = Shader.PropertyToID("_SporkSkySoft"), OnId = Shader.PropertyToID("_SporkSkyOn"),
            AirId = Shader.PropertyToID("_SporkAir"), SunlightId = Shader.PropertyToID("_SporkSunlight"), RawId = Shader.PropertyToID("_Raw"), RightId = Shader.PropertyToID("_Right"), UpId = Shader.PropertyToID("_Up"),
            AheadId = Shader.PropertyToID("_Ahead"), SkyId = Shader.PropertyToID("_SkyC"), SideId = Shader.PropertyToID("_SideC"), GroundId = Shader.PropertyToID("_GroundC"),
            SetId = Shader.PropertyToID("_Set"), EyeId = Shader.PropertyToID("_WorldSpaceCameraPos");
        static readonly (Vector3 right, Vector3 up, Vector3 ahead)[] Sides =
        {
            (Vector3.back, Vector3.up, Vector3.right), (Vector3.forward, Vector3.up, Vector3.left), (Vector3.right, Vector3.back, Vector3.up),
            (Vector3.right, Vector3.forward, Vector3.down), (Vector3.right, Vector3.up, Vector3.forward), (Vector3.left, Vector3.up, Vector3.back),
        };

        public RenderTexture raw, cube, soft;
        /// How strong reflections are here; how much ground lies below the horizon; the air (see Real.hlsl).
        public float strength = 1f, ground = 1f;
        public Vector4 air;
        /// How much stronger the sun is than the stage says, and the light from all round.
        public Vector2 sunlight = Vector2.one;
        Camera cam;
        CommandBuffer cmd;
        Mesh box;
        int step;
        float rest;
        Color lastHorizon;

        public static SkyLight For(Camera cam)
        {
            var s = new GameObject("Sky light").AddComponent<SkyLight>();
            s.cam = cam;
            RenderTexture Cube(string name, int side, bool steps, bool auto)
            {
                var t = new RenderTexture(side, side, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                { name = name, dimension = TextureDimension.Cube, useMipMap = steps, autoGenerateMips = auto, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
                t.Create();
                return t;
            }
            s.raw = Cube("sky", Side, true, false);
            s.cube = Cube("sky, rougher and rougher", Side, true, false);
            s.soft = Cube("sky, all round", SoftSide, false, false);
            s.cmd = new CommandBuffer { name = "Sky light" };
            s.box = new Mesh
            {
                name = "sky box", hideFlags = HideFlags.HideAndDontSave,
                vertices = new[] { new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(1, 1, -1), new Vector3(-1, 1, -1), new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, 1), new Vector3(-1, 1, 1) },
                triangles = new[] { 0, 1, 2, 0, 2, 3, 5, 4, 7, 5, 7, 6, 4, 0, 3, 4, 3, 7, 1, 5, 6, 1, 6, 2, 3, 2, 6, 3, 6, 7, 4, 5, 1, 4, 1, 0 },
            };
            return s;
        }

        void OnDestroy()
        {
            foreach (var t in new[] { raw, cube, soft }) if (t != null) CellAssets.Kill(t);
            if (box != null) CellAssets.Kill(box);
            cmd?.Release();
            Shader.SetGlobalVector(OnId, Vector4.zero);
            Shader.SetGlobalVector(AirId, Vector4.zero);
            Shader.SetGlobalVector(SunlightId, Vector4.zero);
        }

        /// The whole picture at once (at the start, and for the checks).
        public void Whole()
        {
            lastHorizon = RenderSettings.fogColor;
            Tell();
            cmd.Clear();
            for (int i = 0; i <= Steps + 1; i++) Do(i);
            Graphics.ExecuteCommandBuffer(cmd);
            step = 0;
            rest = Again;
        }

        void LateUpdate()
        {
            Tell();
            // A time jump can leave a noon sky on a nighttime scene. Restart the
            // capture promptly, still spreading the convolution over several frames.
            Color now = RenderSettings.fogColor;
            if (((Vector4)(now - lastHorizon)).sqrMagnitude > 0.075f)
            {
                rest = 0f;
                step = 0;
            }
            if (step == 0 && (rest -= Time.unscaledDeltaTime) > 0f) return;
            if (step == 0) lastHorizon = now;
            cmd.Clear();
            Do(step);
            Graphics.ExecuteCommandBuffer(cmd);
            step = (step + 1) % (Steps + 2);
            if (step == 0) rest = Menu.GameSettings.SimpleGraphics ? Again * 3f : Again;
        }

        void Tell()
        {
            Shader.SetGlobalTexture(CubeId, cube);
            Shader.SetGlobalTexture(SoftId, soft);
            Shader.SetGlobalVector(OnId, new Vector4(1f, strength, Time.frameCount % 64, 0f));
            Shader.SetGlobalVector(AirId, air);
            Shader.SetGlobalVector(SunlightId, sunlight);
        }

        /// The light the stage asks for from above, the sides and below (flat light has one colour only).
        public static (Color above, Color side, Color below) Asked()
        {
            bool three = RenderSettings.ambientMode == AmbientMode.Trilight;
            var flat = RenderSettings.ambientLight;
            return three ? (RenderSettings.ambientSkyColor.linear, RenderSettings.ambientEquatorColor.linear, RenderSettings.ambientGroundColor.linear) : (flat.linear, flat.linear, (flat * 0.5f).linear);
        }

        void Do(int i)
        {
            var by = Sea.Look("SkyLight");
            if (i == 0)
            {
                var (above, side, below) = Asked();
                cmd.SetGlobalVector(SkyId, above);
                cmd.SetGlobalVector(SideId, side);
                cmd.SetGlobalVector(GroundId, below);
                var sky = RenderSettings.skybox;
                bool own = sky != null && cam != null && cam.clearFlags == CameraClearFlags.Skybox;
                if (cam != null) cmd.SetGlobalVector(EyeId, cam.transform.position);
                for (int f = 0; f < 6; f++)
                {
                    cmd.SetRenderTarget(raw, 0, (CubemapFace)f);
                    if (own)
                    {
                        var (_, up, ahead) = Sides[f];
                        var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(ahead, up)));
                        // (A cube's sides are stored from the top down.)
                        cmd.SetViewProjectionMatrices(view, Matrix4x4.Scale(new Vector3(1f, -1f, 1f)) * Matrix4x4.Perspective(90f, 1f, 0.1f, 10f));
                        cmd.DrawMesh(box, Matrix4x4.identity, sky, 0, 0);
                    }
                    else { Face(f); cmd.DrawProcedural(Matrix4x4.identity, by, 0, MeshTopology.Triangles, 3); }
                }
                cmd.GenerateMips(raw);
                return;
            }
            cmd.SetGlobalTexture(RawId, raw);
            bool last = i == Steps + 1;
            int mip = i - 1;
            // (The other way round of how a shader picks the step, as Unity does it too.)
            float at = mip / (Steps - 1f), rough = last ? 1f : Mathf.Clamp01(1.7f / 1.4f - Mathf.Sqrt(2.89f / 1.96f - 2.8f / 1.96f * at));
            cmd.SetGlobalVector(SetId, new Vector4(rough, ground, Side, 0f));
            for (int f = 0; f < 6; f++)
            {
                if (last) cmd.SetRenderTarget(soft, 0, (CubemapFace)f);
                else cmd.SetRenderTarget(cube, mip, (CubemapFace)f);
                Face(f);
                cmd.DrawProcedural(Matrix4x4.identity, by, last ? 2 : 1, MeshTopology.Triangles, 3);
            }
        }

        void Face(int f)
        {
            cmd.SetGlobalVector(RightId, Sides[f].right);
            cmd.SetGlobalVector(UpId, Sides[f].up);
            cmd.SetGlobalVector(AheadId, Sides[f].ahead);
        }
    }
}
