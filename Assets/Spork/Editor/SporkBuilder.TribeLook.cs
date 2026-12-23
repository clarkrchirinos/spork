using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// What the tribe stage looks like: what things are made of, worn earth, torches, mats, flowers, and the wooden screen.
    public static partial class SporkBuilder
    {
        /// Check: wood, reeds, cloth and stone are drawn as such, and round things are smooth; the earth is worn where they
        /// live and walk; torches burn at night only and light up what is near; everybody has a mat; the screen is of wood here
        /// and nowhere else. (Run by CheckTribeFeel.)
        public static void CheckTribeLook()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            foreach (var name in new[] { "Craft", "LandFlower" })
            {
                var m = Sea.Look(name);
                Expect($"the {name} look is there and its shader works", m != null && m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader));
            }

            var game = OpenTribeStage();
            game.strangers.peaceful = true;
            var v = game.home;
            var look = game.look;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            Run(0.5f);
            var spot = RoomFor(game, BuildingKind.Hut).Value;
            float before = look.WornAt(spot);
            v.Finished(game.buildings.Put(BuildingKind.Hut, spot, spot, 1f), false);
            Run(0.2f);

            // What things are made of.
            var block = new MaterialPropertyBlock();
            Craft.Kind KindOf(Renderer r) { r.GetPropertyBlock(block); return (Craft.Kind)Mathf.RoundToInt(block.GetFloat("_Kind")); }
            var pieces = v.buildings[0].model.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial == Sea.Look("Craft")).ToList();
            bool Made(string name, Craft.Kind kind) => pieces.Any(p => p.name == name) && pieces.Where(p => p.name == name).All(p => KindOf(p) == kind);
            Expect("a hut has logs of wood, a roof of reeds and a wall of hides", Made("logs", Craft.Kind.Wood) && Made("roof", Craft.Kind.Reeds) && Made("dyed", Craft.Kind.Reeds) && Made("wall", Craft.Kind.Cloth));
            Expect("the stones round the fire are stone", KindOf(v.transform.Find("campfire/stones").GetComponent<Renderer>()) == Craft.Kind.Stone);
            var plain = new HashSet<string>();
            foreach (BuildingKind kind in System.Enum.GetValues(typeof(BuildingKind)))
            {
                if (kind == BuildingKind.Wall) continue;
                var model = Buildings.Model(kind, null, Color.red);
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) if (r.sharedMaterial == Sea.Look("Craft") && KindOf(r) == Craft.Kind.Painted) plain.Add(r.name);
                Object.DestroyImmediate(model.gameObject);
            }
            for (int shape = 0; shape < 4; shape++)
            {
                var model = StrangerHuts.Hut(shape, null, Color.red);
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) if (r.sharedMaterial == Sea.Look("Craft") && KindOf(r) == Craft.Kind.Painted) plain.Add(r.name);
                Object.DestroyImmediate(model.gameObject);
            }
            // (The heaps in the strangers' sheds are fruit.)
            var may = new[] { "heap", "fruit", "gold", "beads", "bead", "floats", "fish eye", "dangling" };
            Expect("only fruit, gold, beads and floats are plain (also: " + string.Join(", ", plain.Except(may)) + ")", !plain.Except(may).Any());
            // A round log: the light goes smoothly round it, so its corners share their directions.
            var log = pieces.First(p => p.name == "logs").GetComponent<MeshFilter>().sharedMesh;
            Vector3[] at = log.vertices, n = log.normals;
            int same = 0, shared = 0;
            foreach (var g in Enumerable.Range(0, at.Length).GroupBy(i => Vector3Int.RoundToInt(at[i] * 2000f)))
            {
                shared += g.Count();
                same += g.Count(i => g.Count(j => (n[i] - n[j]).sqrMagnitude < 1e-4f) >= 2);
            }
            Expect($"logs are round ({same} of {shared} corners share their light)", same > shared * 0.8f);
            Expect("nothing has light from nowhere", n.All(x => Mathf.Abs(x.magnitude - 1f) < 0.01f));

            // Worn earth.
            Expect($"grass grew where the hut stands now ({before:0.0}), and the earth is worn round it", before < 0.5f && look.WornAt(spot) > 0.9f);
            Expect("there is a trodden way from the fire to the hut", Enumerable.Range(0, 21).All(i =>
            {
                var p = Vector3.Lerp(v.at, spot, i / 20f);
                var side = Vector3.Cross(Vector3.up, spot - v.at).normalized;
                return Enumerable.Range(-6, 13).Any(k => look.WornAt(p + side * k * 0.25f) > 0.7f);
            }));
            Expect("and grass farther off", look.WornAt(v.at + Vector3.forward * 25f) == 0f && look.WornAt(v.at + Vector3.left * 25f) == 0f);

            // Mats.
            int Mats() => v.transform.Find("mats").GetComponentsInChildren<MeshFilter>().First(f => f.sharedMesh.name == "dyed mats").sharedMesh.vertexCount;
            int five = Mats(), had = v.members.Count;
            v.Add(v.Chief.body.design, Job.None);
            Run(0.1f);
            Expect($"everybody has a mat by the fire ({had}, then {v.members.Count})", Mats() * had == five * v.members.Count && v.transform.Cast<Transform>().Count(t => t.name == "mats") == 1);

            // Lights.
            var life = v.buildings[0].model.GetComponent<HutLife>();
            game.day.time = 0.1f;
            Run(0.1f);
            Expect("no torch burns by day", life.torches.Count == 2 && life.torches.All(t => !t.gameObject.activeSelf) && Shader.GetGlobalInteger("_SporkLampCount") == 0);
            game.day.time = DayCycle.MidnightAt;
            Run(0.1f);
            var lamp = Shader.GetGlobalVectorArray("_SporkLamps")[0];
            Expect("at night both do, and light up what is near", life.torches.All(t => t.gameObject.activeSelf) && Shader.GetGlobalInteger("_SporkLampCount") >= 1 && FlatGap(lamp, life.torches[0].position) < 3f && lamp.w > 5f);
            Expect("there are flowers", look.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == "flowers"));

            // The screen.
            var wood = UiKit.Panel;
            Expect("the screen is of wood", wood.r > wood.b * 1.5f && UiKit.ButtonBg.r > UiKit.ButtonBg.b * 1.5f);
            OpenCreatureStage();
            Expect("but not in the other stages, and the earth is whole there", UiKit.Panel.b > UiKit.Panel.r && UiKit.ButtonBg.b > UiKit.ButtonBg.r && Shader.GetGlobalInteger("_SporkLampCount") == 0 && Shader.GetGlobalFloat("_SporkWornOn") == 0f);
            Debug.Log("[Spork] tribe look check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}
