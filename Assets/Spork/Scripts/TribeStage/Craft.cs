using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What the tribes make things of. Every piece is drawn as what it is (see Shaders/Craft.shader), which goes by its name,
    /// and round things are smooth.
    public static class Craft
    {
        public enum Kind { Painted, Wood, Reeds, Cloth, Stone, Amber, Crystal, Iron }

        static readonly Dictionary<string, Kind> kinds = new Dictionary<string, Kind>();
        static readonly int KindId = Shader.PropertyToID("_Kind"), FineId = Shader.PropertyToID("_Fine"), ColorId = Shader.PropertyToID("_BaseColor");
        static Material material;
        static MaterialPropertyBlock block;

        static Craft()
        {
            void Are(Kind kind, string names) { foreach (var n in names.Split(',')) kinds[n.Trim()] = kind; }
            Are(Kind.Wood, "logs, log, shed logs, shed planks, shed boards, planks, posts, post, poles, pole, torch poles, legs, shed legs, ribs, shed ribs, mast, floor, boards, dark boards, under roof, gables, "
                + "painted edge, carved fish, stalk, stick, sticks, wood, rake, spears, sling post, spit, rods, rod, drying line, shed edge, hammer handle, cut ends, burnt ends, rope, hem, cord, trim, shed trim, frame");
            Are(Kind.Reeds, "roof, dark reeds, dyed, torch reeds, light bands, dark bands, rim, baskets, basket, low leaves, high leaves, shed roof, shed reeds, band, weave, stick band, spear bands, net");
            Are(Kind.Cloth, "wall, walls, panels, hides, hide, cloth, bands, patches, painted band, sail, dot, ridge, shed hide, shed hides, shed panel, shed bands, shed cloth, slings, mantle, stripe, tray, seedling tray, shed ridge, shield");
            Are(Kind.Amber, "seeds, glowing stone");
            Are(Kind.Crystal, "crystals");
            Are(Kind.Iron, "iron");
            Are(Kind.Stone, "stones, stone, more stones, top stones, rock, hollows, spear points, stick point, hammer head, sling stones, jars, ashes, earth, spines, horns, teeth, studs, slabs, shed horns, shed tusks");
        }

        /// Is there something it is made of, by its name?
        public static bool Knows(string name) => kinds.ContainsKey(name);

        /// What a piece with this name and colour is made of.
        public static Kind Of(string name, Color c)
        {
            if (name == "heap" || name == "load")
                return c == JobWear.GoodColor(Good.Wood) ? Kind.Wood : c == JobWear.GoodColor(Good.Stone) ? Kind.Stone : c == JobWear.GoodColor(Good.Hide) ? Kind.Cloth : Kind.Painted;
            // (The gathering hut's wall is woven, and the thinking stone's floor is stone.)
            if (name == "wall" && c == WorkHuts.DarkStraw) return Kind.Reeds;
            if (name == "floor" && Mathf.Abs(c.r - c.b) < 0.15f) return Kind.Stone;
            return kinds.TryGetValue(name, out var kind) ? kind : Kind.Painted;
        }

        /// Makes one piece of a model. (as: what it is made of, if its name doesn't say so; fine: how much finer its grain is, for small things held close.)
        public static void Piece(Transform parent, string name, Mesh mesh, Color c, Kind? as_ = null, float fine = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var kind = as_ ?? Of(name, c);
            // (Stones may keep some of their corners.)
            MeshKit.Smooth(mesh, kind == Kind.Stone ? 44f : 62f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (material == null) material = Sea.Look("Craft");
            r.sharedMaterial = material;
            block ??= new MaterialPropertyBlock();
            block.SetFloat(KindId, (float)kind);
            block.SetFloat(FineId, fine);
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }
}
