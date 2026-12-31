using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// Everything that sunlight falls on is lit in the same way, by Real.hlsl.
        static readonly string[] LitByTheSky =
        {
            "Craft", "CreatureSkin", "LandGround", "LandLeaves", "LandGrass", "LandBits", "LandFlower", "LandWater", "LandEmber", "LandFoam", "FarLand", "Meadow", "Doorway",
            "SeaGround", "SeaCoral", "SeaPlant", "SeaShoal", "SeaJelly", "SeaSurface", "CellJelly", "Works",
        };
        /// Things that move by themselves say so, for the smoothing over time.
        static readonly string[] SayHowTheyMove = { "Craft", "CreatureSkin", "SeaCoral", "Works" };

        /// Check: the shared light, the picture of the sky, the surface maps, and the finish on the camera of every stage.
        public static void CheckRealLight()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] real light: " + (ok ? "ok    " : "WRONG ") + what); }

            foreach (var name in LitByTheSky)
            {
                var s = Shader.Find("Spork/" + name);
                string text = File.ReadAllText(Root + "/Shaders/" + name + ".shader");
                Say(s != null && s.isSupported && !ShaderUtil.ShaderHasError(s) && text.Contains("Real.hlsl"), name + " is whole and uses the shared light");
            }
            foreach (var name in SayHowTheyMove)
            {
                var m = new Material(Shader.Find("Spork/" + name));
                Say(m.FindPass("MotionVectors") >= 0, name + " says how it moves");
                Object.DestroyImmediate(m);
            }
            foreach (var name in new[] { "SkyLight", "Surfaces", "SunBeams" })
            {
                var m = Sea.Look(name);
                Say(m != null && m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader), "the material " + name + " is in Resources and works");
            }

            // The surface maps: each one has bumps, leans evenly to all sides, and goes on without a seam.
            Surfaces.Ready();
            string[] maps = { "wood", "straw", "cloth", "stone", "metal", "skin", "sand", "earth" };
            for (int i = 0; i < Surfaces.Many; i++)
            {
                var p = Pixels(Surfaces.Maps, i, 0);
                int n = Surfaces.Side;
                float lean = p.Average(c => c.r), least = p.Min(c => c.a), most = p.Max(c => c.a), rough = p.Average(c => c.b);
                float seam = 0f, inside = 0f;
                for (int y = 0; y < n; y++)
                {
                    seam += Mathf.Abs(p[y * n].a - p[y * n + n - 1].a);
                    inside += Mathf.Abs(p[y * n + n / 2].a - p[y * n + n / 2 - 1].a);
                }
                Say(most - least > 0.2f && Mathf.Abs(lean - 0.5f) < 0.03f && rough > 0.1f && rough < 0.98f && seam < inside * 2f + n * 0.02f,
                    $"{maps[i]}: heights {least:0.00} to {most:0.00}, leaning {lean:0.000}, rough {rough:0.00}, seam {seam / n:0.000} against {inside / n:0.000} inside");
            }

            // Each stage: a camera with its finish, and a sky picture as light as the stage asks for.
            void Stage(string what, System.Action build, Finish.Kind kind)
            {
                build();
                var all = Object.FindObjectsByType<Finish>();
                Say(all.Length == 1 && all[0].kind == kind, what + ": one finish, of the right kind");
                if (all.Length == 0) return;
                var data = Camera.main.GetUniversalAdditionalCameraData();
                bool moves = kind == Finish.Kind.Land || kind == Finish.Kind.Sea;
                Say(data.renderPostProcessing && data.antialiasing == (moves ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing), what + ": smooth edges, and the look of the picture on");
                var vol = all[0].GetComponent<Volume>().sharedProfile;
                Say(vol.Has<Tonemapping>() && vol.Has<Bloom>() && vol.Has<MotionBlur>() == moves, what + ": film tone, glow" + (moves ? ", blur on what moves" : ""));
                var sky = all[0].sky;
                sky.Whole();
                bool sound = true;
                float light = 0f;
                for (int f = 0; f < 6; f++)
                {
                    for (int mip = 0; mip < SkyLight.Steps; mip++) foreach (var c in Pixels(sky.cube, f, mip)) sound &= c.maxColorComponent >= 0f && c.maxColorComponent < 60f && !float.IsNaN(c.r + c.g + c.b);
                    var soft = Pixels(sky.soft, f, 0);
                    light += soft.Average(c => c.grayscale) / 6f;
                }
                var (above, side, below) = SkyLight.Asked();
                float asked = above.grayscale * 0.3f + side.grayscale * 0.4f + below.grayscale * 0.3f;
                Say(sound, what + ": the picture of the sky is whole");
                Say(light > asked * 0.6f && light < asked * 1.6f, $"{what}: light from all round {light:0.000}, the stage asks for {asked:0.000}");
                if (kind == Finish.Kind.Land)
                {
                    float up = Pixels(sky.cube, 2, 0).Average(c => c.b), down = Pixels(sky.cube, 3, 0).Average(c => c.b);
                    Say(up > down, $"{what}: the sky is above ({up:0.00}) and the ground below ({down:0.00})");
                }
            }
            Stage("cells", () => { EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); Object.FindAnyObjectByType<CellStageGame>().BuildWorld(); }, Finish.Kind.Cells);
            Stage("sea", () => OpenFishStage(), Finish.Kind.Sea);
            Stage("island", () => OpenCreatureStage(), Finish.Kind.Land);
            Stage("tribe", () => OpenTribeStage(), Finish.Kind.Land);
            Stage("war", () => OpenWarStage(), Finish.Kind.Land);
            Stage("modern war", () => OpenModernStage(), Finish.Kind.Land);
            Stage("space", () => OpenSpaceStage(), Finish.Kind.Space);
            Stage("menu", () => { ReleaseUiInput(); Spork.Gameplay.SaveGame.pathOverride = TestSavePath(true); EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single); Object.FindAnyObjectByType<Spork.Menu.MainMenu>().Build(); }, Finish.Kind.Space);
            Debug.Log("[Spork] real light: " + (fails == 0 ? "PASSED" : "FAILED (" + fails + ")"));
        }

        static Color[] Pixels(RenderTexture t, int slice, int mip)
        {
            var r = AsyncGPUReadback.Request(t, mip, 0, Mathf.Max(1, t.width >> mip), 0, Mathf.Max(1, t.height >> mip), slice, 1, TextureFormat.RGBAFloat);
            r.WaitForCompletion();
            return r.hasError ? new Color[0] : r.GetData<Color>().ToArray();
        }
    }
}
