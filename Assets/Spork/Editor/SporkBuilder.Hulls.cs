using System.IO;
using System.Linq;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Pictures of every body and hull there is, for all four kinds of design.
    public static partial class SporkBuilder
    {
        /// One picture of each: plain, with parts on it from in front, and from behind. (Batch mode: -kind 0 to 3 for only one kind, -new for only the later ones.)
        [MenuItem("Spork/Render Hulls")]
        public static void RenderHulls()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var args = System.Environment.GetCommandLineArgs();
            int only = System.Array.IndexOf(args, "-kind") is int i0 && i0 >= 0 ? int.Parse(args[i0 + 1]) : -1;
            bool later = args.Contains("-new");
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                g.folk.gameObject.SetActive(false);
                RenderSettings.fogStartDistance = 400f;
                var stand = g.Home + Vector3.up * 40f;
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
                string[][] dress =
                {
                    new[] { "bigwheels", "thrower", "kettle", "planks" }, new[] { "wheels", "rattler", "sail", "scales" }, new[] { "tracks", "ram", "spring", "iron" }, new[] { "legs", "horn", "tread", "quills" },
                    new[] { "paddles", "ferry", "boat-thrower", "boat-planks" }, new[] { "sails", "cart", "boat-rattler", "boat-scales" }, new[] { "oars", "cabin", "boat-ram", "boat-iron" }, new[] { "screws", "nest", "boat-horn", "boat-quills" },
                    new[] { "broadwings", "puller", "fishtail", "air-rattler" }, new[] { "twowings", "pushers", "kitetail", "air-horn" }, new[] { "pushers", "peacock", "air-thrower" }, new[] { "feathers", "twirlers", "fishtail", "air-net" },
                    new[] { "ship-fans", "ship-kettles", "ship-lookout" }, new[] { "ship-leaves", "ship-rockets", "ship-dome" }, new[] { "ship-ring", "ship-pipes", "ship-light" }, new[] { "ship-moons", "ship-wheels", "ship-tree" }
                };
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    if (only >= 0 && kind != only) continue;
                    for (int i = later ? 4 : 0; i < DesignParts.BodiesOf(kind).Length; i++)
                    {
                        var plain = new Design { kind = kind, body = i, main = colours[i % 4] };
                        var full = plain.Clone();
                        foreach (var p in dress[kind * 4 + i % 4]) full.Put(p);
                        full.Put(new[] { "lantern", "boat-lantern", "air-lantern", "ship-lantern" }[kind], 0.86f, 50f);
                        var made = new[] { plain, full, full }.Select((d, n) =>
                        {
                            var v = new GameObject("hull").AddComponent<VehicleBody>();
                            v.Build(d);
                            v.Roll(1.1f);
                            v.transform.rotation = Quaternion.Euler(0f, n == 2 ? 38f : 142f, 0f);
                            return v;
                        }).ToList();
                        float big = made.Max(v => Mathf.Max(v.Size.x * 1.1f, v.Size.y * 0.62f, v.Size.z));
                        for (int n = 0; n < 3; n++) made[n].transform.position = stand + new Vector3((n - 1) * big * 2.05f, kind == 1 ? 0f : -big * 0.4f, 0f);
                        g.cam.fieldOfView = 24f;
                        g.cam.nearClipPlane = 0.3f;
                        g.cam.farClipPlane = 900f;
                        g.cam.transform.position = stand + new Vector3(0f, big * 2.9f, -big * 8.6f);
                        g.cam.transform.LookAt(stand + Vector3.up * big * 0.12f);
                        Object.FindAnyObjectByType<SkyLight>().Whole();
                        for (int k = 0; k < 4; k++) Render(g.cam, Path.Combine(outDir, $"hull-{kind}-{i}.png"));
                        Debug.Log($"[Spork] hull {DesignParts.BodiesOf(kind)[i].id}: size {made[1].Size}, {made[0].GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount)} corners plain");
                        foreach (var v in made) Object.DestroyImmediate(v.gameObject);
                    }
                }
                Debug.Log("[Spork] hull pictures done");
            }
            finally { Tidy(); }
        }
    }
}
