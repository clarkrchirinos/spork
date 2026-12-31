using System.IO;
using System.Linq;
using Spork.ModernWarStage;
using Spork.TribeStage;
using Spork.Gameplay;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The looks of the modern war stage: a tour of all its cities by day and by night, and checks of what makes each its own.
    public static partial class SporkBuilder
    {
        static void Tour(float time, string name, int from, int to, bool high = true)
        {
            string outDir = Path.GetFullPath("Logs/previews");
            try
            {
                var g = OpenModernStage(1, true);
                g.day.time = time;
                Pass(g, 2f);
                g.hud.canvas.enabled = false;
                var towns = g.pretend.cities.Where(c => !c.empty).ToList();
                for (int i = from; i < Mathf.Min(to, towns.Count); i++)
                    foreach (var (far, yaw, what) in high ? new[] { (62f, 20f, "high"), (20f, 65f, "low") } : new[] { (20f, 65f, "low") })
                    {
                        g.LookAt(towns[i].at, far, yaw);
                        Pass(g, 0.6f);
                        g.day.time = time;
                        g.Step(0.02f);
                        Object.FindAnyObjectByType<SkyLight>().Whole();
                        for (int k = 0; k < 5; k++) Render(g.cam, Path.Combine(outDir, $"tour-{name}-{i}-{what}.png"));
                    }
            }
            finally { Tidy(); }
        }
        /// All the houses side by side, and the halls.
        public static void StyleShelf()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            try
            {
                var g = OpenModernStage(1, false);
                g.day.time = 0.3f;
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                var sea = g.fleet.ways.Afloat(g.world.Yours.at + Vector3.right * 330f);
                for (int page = 0; page < 6; page++)
                {
                    var made = new System.Collections.Generic.List<GameObject>();
                    for (int row = 0; row < 2; row++)
                        for (int k = 0; k < 4; k++)
                        {
                            int people = page * 2 + row + 1;
                            var w = new Works();
                            var c = CityBuildings.Colours.Of(g.pretend.ColourOf(people));
                            c.accent = Color.Lerp(c.accent, new Color(0.5f, 0.33f, 0.22f), 0.42f);
                            if (k == 3) CivStyles.Hall(w, CivStyles.Of(people), 0.6f, c); else CivStyles.House(w, CivStyles.Of(people), k, 1.9f, 0.6f, c);
                            if (k == 0) CivStyles.Lamp(w, CivStyles.Of(people), new Vector3(3.1f, -0.4f, 1.6f), c, 0f);
                            var go = new GameObject("house");
                            go.AddComponent<MeshFilter>().sharedMesh = w.Build("house");
                            go.AddComponent<MeshRenderer>().sharedMaterial = Spork.Cell.Sea.Look("Works");
                            go.transform.SetPositionAndRotation(sea + new Vector3(k == 3 ? 12.5f : k * 6.4f - 11f, 1.2f, row * 13f), Quaternion.Euler(0f, 180f - 28f, 0f));
                            made.Add(go);
                            Debug.Log($"[Spork] style {CivStyles.Of(people)} {(k == 3 ? "hall" : k.ToString())}: {w.Corners} corners");
                        }
                    g.StepLook(0f);
                    g.cam.transform.position = sea + new Vector3(0f, 15f, -23f);
                    g.cam.transform.LookAt(sea + new Vector3(0f, 2.5f, 6f));
                    for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, $"styles-{page}.png"));
                    foreach (var go in made) { Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(go); }
                }
            }
            finally { Tidy(); }
        }

        public static void TourDay() => Tour(0.3f, "day", 0, 7);
        public static void TourDayMore() => Tour(0.3f, "day", 7, 13);
        public static void TourNight() => Tour(0.75f, "night", 0, 4);
        public static void TourDusk() => Tour(0.55f, "dusk", 0, 4);
    }
}
