using Spork.Cell;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.Gameplay
{
    /// The surface maps every shader lays on things from close by: which way each spot leans, how rough and how high it is, for
    /// wood, straw, cloth, stone, metal, skin, sand and earth. The graphics card draws them once (see Surfaces.shader).
    public static class Surfaces
    {
        public const int Side = 1024, Many = 8;
        static readonly int MapsId = Shader.PropertyToID("_SporkSurfaces"), OnId = Shader.PropertyToID("_SporkSurfacesOn"), MapId = Shader.PropertyToID("_Map"),
            LeanId = Shader.PropertyToID("_Lean"), HighId = Shader.PropertyToID("_High");
        /// How steep each one is.
        static readonly float[] Lean = { 5f, 5f, 4f, 9f, 5f, 4.5f, 6f, 8f };

        public static RenderTexture Maps { get; private set; }

        public static void Ready()
        {
            if (Maps == null || !Maps.IsCreated()) Draw();
            Shader.SetGlobalTexture(MapsId, Maps);
            Shader.SetGlobalVector(OnId, new Vector4(1f, 0f, 0f, 0f));
        }

        static void Draw()
        {
            if (Maps != null) CellAssets.Kill(Maps);
            Maps = new RenderTexture(Side, Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "surface maps", dimension = TextureDimension.Tex2DArray, volumeDepth = Many, useMipMap = true, autoGenerateMips = false,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            Maps.Create();
            var high = RenderTexture.GetTemporary(Side, Side, 0, RenderTextureFormat.RGFloat, RenderTextureReadWrite.Linear);
            var by = Sea.Look("Surfaces");
            var cmd = new CommandBuffer { name = "Surface maps" };
            for (int i = 0; i < Many; i++)
            {
                cmd.SetGlobalFloat(MapId, i);
                cmd.SetGlobalFloat(LeanId, Lean[i]);
                cmd.SetRenderTarget(high);
                cmd.DrawProcedural(Matrix4x4.identity, by, 0, MeshTopology.Triangles, 3);
                cmd.SetGlobalTexture(HighId, high);
                cmd.SetRenderTarget(Maps, 0, CubemapFace.Unknown, i);
                cmd.DrawProcedural(Matrix4x4.identity, by, 1, MeshTopology.Triangles, 3);
            }
            cmd.GenerateMips(Maps);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();
            RenderTexture.ReleaseTemporary(high);
        }
    }
}
