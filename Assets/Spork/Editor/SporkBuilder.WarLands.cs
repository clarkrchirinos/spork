using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// Check: every tribe over the sea has land of its own kind, whole and to be walked all over; yours stays as it was; a save
        /// from before that gets them too, and keeps what was won.
        [MenuItem("Spork/Check Lands")]
        public static void CheckLands()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                foreach (int map in new[] { 0, 12345, 777, 90210 })
                {
                    var d = WarStageGame.OnItsOwn(map);
                    d.war = OpenOutside(null, map).data.war;
                    var isles = d.war.isles;
                    Island.Use(map);
                    Expect($"game {map}: your own island is the usual land", Island.Land.kind == LandKind.Usual);
                    var home = Island.GroundColor(Island.LakeSpot.x + 50f, Island.LakeSpot.y);
                    for (int k = 1; k < Isles.Many; k++)
                    {
                        Island.Use(isles[k - 1].map);
                        bool whole = Island.Whole(out var lacks);
                        Expect($"game {map}, island {k} ({isles[k - 1].map}): land of its own, whole {lacks}", Island.Land.kind == k && whole && Island.ForestFloor[0] != new LandKind().forest[0]);
                    }
                    Expect($"game {map}: no island twice", isles.Select(i => i.map).Append(map).Distinct().Count() == Isles.Many);
                }

                // An older save: islands without their own land, with a camp and a town won.
                var old = WarStageGame.OnItsOwn(12345);
                old.war = OpenOutside(null, 12345).data.war;
                foreach (var i in old.war.isles) i.land = 0;
                old.war.isles[1].camps.Add(1);
                var before = old.war.isles.Select(i => i.map).ToList();
                var names = old.war.isles.Select(i => i.tribe.name).ToList();
                var war = OpenOutside(null, 12345, old);
                Expect("an older save gets the lands too, on the same islands where they can be walked, and keeps what was won", war.data.war.isles.All(i => i.land == 1) && war.data.war.isles.Select(i => i.map).SequenceEqual(before)
                    && war.data.war.isles.Select(i => i.tribe.name).SequenceEqual(names) && war.data.war.isles[1].camps.SequenceEqual(new[] { 1 }));

                // What stands there, and nothing in it is in the way of the paths.
                for (int k = 1; k < Isles.Many; k++)
                {
                    war = OpenAbroad(k);
                    int trees = war.island.obstacles.Count(o => o.tree), other = war.island.obstacles.Count(o => !o.tree);
                    var way = new List<Vector3>();
                    Expect($"island {k}: {trees} trees, {other} other things, {war.island.vents.Count} places that smoke; you, the camps and the gate can be walked to", trees > 180 && other > 60 && war.island.vents.Count > 0 == (k == LandKind.Guns)
                        && war.finder.Stands(war.startAt) && war.camps.all.All(c => war.finder.Find(war.startAt, c.at + Vector3.forward * 1.6f, way)) && war.finder.Find(war.startAt, war.Ground(BeforeTown(war, 6f)), way));
                    var broken = war.island.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null && m.sharedMesh.vertices.Any(v => !(v.sqrMagnitude < 1e8f))).ToList();
                    Expect($"island {k}: every shape is whole", broken.Count == 0);
                    for (int i = 0; i < 180; i++) war.Step(1f / 60f);
                    if (k == LandKind.Guns)
                    {
                        Expect("the volcano smokes", war.look.puffs.Count > 3);
                        Expect("nobody can walk into its fire", !war.finder.Stands(new Vector3(Island.VolcanoSpot.x, Island.LavaY, Island.VolcanoSpot.y)));
                    }
                }
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] lands check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Outside the town, on the side of the beach: this far before its gate, or its edge.
        static Vector3 BeforeTown(WarStageGame war, float far)
        {
            var t = war.camps.town;
            return t.wall != null ? t.wall.gate + t.wall.outwards * far : t.at + Flat(war.startAt - t.at).normalized * (15f + far);
        }

        /// Pictures of every island: from high above, on the beach, in the middle, in the hills and by the town (111).
        public static void RenderLandPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "111*.png")) File.Delete(f);
            SaveGame.pathOverride = TestSavePath(true);
            int n = 0;
            try
            {
                AutoSave.On = false;
                for (int k = 1; k < Isles.Many; k++)
                {
                    Random.InitState(5);
                    var war = OpenAbroad(k);
                    var c = war.cam;
                    war.day.time = 0.2f;
                    war.camps.squad.StayHome();
                    for (int i = 0; i < 720; i++) war.Step(1f / 60f);
                    war.hands.gameObject.SetActive(false);
                    war.hud.canvas.enabled = false;
                    void Shoot(string what, Vector3 from, Vector3 at)
                    {
                        c.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                        for (int i = 0; i < 2; i++) { war.Tidy(0f); c.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from)); Render(c, Path.Combine(outDir, $"111-{n:00}-{k}-{what}.png")); }
                        n++;
                    }
                    // Standing somewhere open, looking at something.
                    void Stand(string what, Vector2 near, Vector2 look, float up = 1.7f)
                    {
                        war.finder.Snap(war.Ground(new Vector3(near.x, 0f, near.y)), 25f, out var p);
                        Shoot(what, p + Vector3.up * up, war.Ground(new Vector3(look.x, 0f, look.y)) + Vector3.up * 3f);
                    }
                    bool fog = RenderSettings.fog;
                    RenderSettings.fog = false;
                    c.farClipPlane = 1500f;
                    Shoot("above", new Vector3(0f, 330f, -330f), new Vector3(0f, 0f, -20f));
                    RenderSettings.fog = fog;
                    var hill = new Vector2(Island.HighestPoint.x, Island.HighestPoint.z);
                    if (k == LandKind.Guns) hill = Island.VolcanoSpot;
                    Stand("beach", Island.NestSpot, Island.LakeSpot);
                    Stand("middle", new Vector2(14f, -12f), hill);
                    var own = war.island.obstacles.Skip(war.island.ownFrom).Where(o => war.finder.Stands(war.Ground(new Vector3(o.at.x, 0f, o.at.y - 8f)))).ToList();
                    foreach (var (o, name) in new[] { (own[own.Count / 40], "own rocks"), (own[own.Count - 3], "own plants") }) Shoot(name, war.Ground(new Vector3(o.at.x + 2f, 0f, o.at.y - 9f)) + Vector3.up * 1.7f, war.Ground(new Vector3(o.at.x, 0f, o.at.y)) + Vector3.up * 1.4f);
                    Stand("lake", Island.LakeSpot + new Vector2(0f, -44f), Island.LakeSpot + new Vector2(0f, 40f));
                    Stand("hills", hill + new Vector2(0f, -60f), hill);
                    Stand("from the top", hill + new Vector2(8f, -22f), Island.NestSpot, 4f);
                    var gate = BeforeTown(war, 26f);
                    Stand("town", new Vector2(gate.x, gate.z), new Vector2(war.camps.town.at.x, war.camps.town.at.z));
                    var camp = war.camps.all[1].at;
                    Stand("camp", new Vector2(camp.x, camp.z - 24f), new Vector2(camp.x, camp.z));
                    war.day.Show(0.77f);
                    Stand("night", new Vector2(14f, -12f), hill);
                }
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}
