using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Spork.EditorTools
{
    /// How the land of the war stage looks from close by: leaves, bark, boulders, stones, clouds.
    public static partial class SporkBuilder
    {
        /// Check: the finer trees and rocks stand just where the plain ones do (so saved games fit), they are whole, leaves are on the
        /// nearest trees and go along with you, and the other stages keep their own look.
        /// What the places and sizes of an island's trees and rocks come to.
        static readonly int[] Marks = { 60920488, 192833095, 1780062368, -673829588 };
        static int Mark(Island island)
        {
            int sum = 17;
            // (After those that grow come the camps' own things.)
            foreach (var o in island.obstacles.Where(o => o.tree || o.model != null && o.model.name == "rock")) unchecked { sum = sum * 31 + Mathf.RoundToInt(o.at.x * 50f) * 7 + Mathf.RoundToInt(o.at.y * 50f) * 3 + Mathf.RoundToInt(o.radius * 100f) + (o.tree ? 1 : 0); }
            return sum;
        }

        [MenuItem("Spork/Check War Look")]
        public static void CheckWarLook()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {(ok ? "ok" : "WRONG")}: {what}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                for (int k = 0; k < Isles.Many; k++)
                {
                    var war = k == 0 ? OpenOutside() : OpenAbroad(k);
                    war.camps.squad.StayHome();
                    var fine = war.island;
                    // (Saved games know where the trees are: the dice must fall as they always did.)
                    int mark = Mark(fine);
                    Expect($"island {k}: all {fine.obstacles.Count} trees and rocks are where they have always been, and as big ({mark})", mark == Marks[k]);
                    var broken = fine.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null && (m.sharedMesh.vertices.Any(v => !(v.sqrMagnitude < 1e8f)) || m.sharedMesh.normals.Any(n => !(n.sqrMagnitude < 2f)))).ToList();
                    Expect($"island {k}: every shape is whole", broken.Count == 0);
                    int trees = fine.obstacles.Count(o => o.tree);
                    Expect($"island {k}: {fine.crowns.Count} bunches of leaves on {trees} trees", fine.crowns.Count >= trees * 3);
                    // In the thick of the trees, and at another place.
                    int Near(Vector3 p) => fine.crowns.Count(c => (c.at - p).magnitude < Leaves.Reach);
                    foreach (int t in new[] { 3, trees * 2 / 3 })
                    {
                        var o = fine.obstacles.Where(x => x.tree).ElementAt(t);
                        var p = new Vector3(o.at.x, o.foot + 2f, o.at.y);
                        war.look.leaves.Step(p);
                        var on = war.look.leaves.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToList();
                        float farthest = on.Max(r => (r.transform.position - p).magnitude);
                        Expect($"island {k}: leaves on the {on.Count} nearest bunches, as far as {farthest:0} m", on.Count == war.look.leaves.Count && on.Count <= Leaves.Most && on.Count >= Mathf.Min(Leaves.Most, Near(p))
                            && fine.crowns.Count(c => (c.at - p).magnitude < farthest - 0.01f) <= on.Count);
                    }
                }
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] war look check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of it on every island (115).
        public static void RenderWarLook() { foreach (int k in new[] { 0, 1, 2, 3 }) LookPictures(k); }
        public static void RenderWarLook0() => LookPictures(0);
        public static void RenderWarLook1() => LookPictures(1);
        public static void RenderWarLook23() { LookPictures(2); LookPictures(3); }

        static void LookPictures(int k)
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, $"115-{k}*.png")) File.Delete(f);
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                // (Otherwise the first picture is taken before the shaders are ready.)
                ShaderUtil.allowAsyncCompilation = false;
                Random.InitState(5);
                var war = k == 0 ? OpenOutside() : OpenAbroad(k);
                war.camps.squad.StayHome();
                for (int i = 0; i < 240; i++) war.Step(1f / 60f);
                var c = war.cam;
                int n = 0;
                Render(c, Path.Combine(outDir, $"115-{k}{(char)('a' + n++)}-start.png"));
                war.hud.canvas.enabled = false;
                war.hands.gameObject.SetActive(false);
                void Shoot(string what, Vector3 from, Vector3 at)
                {
                    for (int i = 0; i < 2; i++) { c.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from)); war.Tidy(0f); }
                    Render(c, Path.Combine(outDir, $"115-{k}{(char)('a' + n++)}-{what}.png"));
                }
                Vector3 Eye(Vector2 p, float up = 1.7f) => war.Ground(new Vector3(p.x, 0f, p.y)) + Vector3.up * up;
                Island.Obstacle Mid(IEnumerable<Island.Obstacle> all) { var l = all.OrderBy(o => o.at.sqrMagnitude).ToList(); return l[l.Count / 3]; }
                var tree = Mid(war.island.obstacles.Where(o => o.tree && o.kind == 1 && o.spread > 2f));
                Shoot("tree", Eye(tree.at + new Vector2(2f, -9f)), Eye(tree.at, 4.5f));
                Shoot("trunk", Eye(tree.at + new Vector2(1.2f, -2.6f)), Eye(tree.at, 0.9f));
                Shoot("up", Eye(tree.at + new Vector2(-1.5f, -2f)), Eye(tree.at, 9f));
                var rock = Mid(war.island.obstacles.Take(war.island.ownFrom).Where(o => !o.tree && o.radius > 1.4f));
                Shoot("rock", Eye(rock.at + new Vector2(-1.5f, -5.5f)), Eye(rock.at, 0.9f));
                var home = new Vector2(war.startAt.x, war.startAt.z);
                Shoot("ground", Eye(home, 1.3f), Eye(home + new Vector2(0.5f, 3f), 0f));
                var s = LandLook.Wind; var sun = -war.day.sun.transform.forward;
                Shoot("against the sun", Eye(tree.at - new Vector2(sun.x, sun.z).normalized * 14f), Eye(tree.at, 5f));
                Shoot("sky", Eye(home, 3f), Eye(home, 3f) + new Vector3(0.7f, 0.42f, 0.6f));
                Shoot("sea", Eye(new Vector2(war.boat.beach.x, war.boat.beach.z), 2.2f), new Vector3(war.boat.beach.x * 2f, 2f, war.boat.beach.z * 2f));
                var camp = war.camps.all[0].at;
                var to = Flat(war.startAt - camp).normalized;
                Shoot("camp", war.Ground(camp + to * 14f) + Vector3.up * 2.2f, camp + Vector3.up * 1.6f);
                var town = war.camps.town.at;
                Shoot("town", war.Ground(town + Flat(war.startAt - town).normalized * 30f) + Vector3.up * 5f, town + Vector3.up * 2f);
                var hut = war.camps.town.post.root.GetComponentsInChildren<Spork.TribeStage.HutLife>().First().transform;
                Shoot("hut", hut.position + hut.forward * 6.5f + hut.right * 1.5f + Vector3.up * 1.8f, hut.position + Vector3.up * 1.4f);
                var man = war.camps.all[0].soldiers[0];
                Shoot("soldier", man.at + Quaternion.Euler(0f, 25f, 0f) * man.body.transform.forward * 3.4f + Vector3.up * 1.7f, man.at + Vector3.up * 0.9f);
                war.day.time = 0.56f; war.day.Apply();
                Shoot("evening", Eye(tree.at + new Vector2(-6f, -13f)), Eye(tree.at, 3f));
                war.day.time = 0.76f; war.day.Apply();
                foreach (var h in Object.FindObjectsByType<Spork.TribeStage.HutLife>(FindObjectsSortMode.None)) h.Set(war.day.Night, 1f);
                Shoot("night", war.Ground(camp + to * 14f) + Vector3.up * 2.2f, camp + Vector3.up * 1.6f);
                Shoot("night hut", hut.position + hut.forward * 5f + hut.right * 0.8f + Vector3.up * 1.8f, hut.position + Vector3.up * 1.2f);
                Debug.Log($"[Spork] look: {n} pictures of island {k}, leaves on {war.look.leaves.Count} bunches");
            }
            finally { ShaderUtil.allowAsyncCompilation = true; AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
        }
    }
}
