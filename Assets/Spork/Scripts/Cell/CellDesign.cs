using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.Cell
{
    public enum PartGroup { Mouth, Movement, Defence, Sense }

    public enum Diet { None, Herbivore, Carnivore, Omnivore }

    /// One kind of cell part: what it costs and what it adds to the cell.
    public class PartDef
    {
        public string id, name, description;
        public PartGroup group;
        public int cost;
        public Color color;
        public Diet diet = Diet.None;
        public float speed, turn, bite, dash, spike, toxin, spark, sight;
        /// Eyes sit on top of the body instead of on its rim.
        public bool onTop;
        /// Only offered in the dev creature maker, never in the player's own editor.
        public bool devOnly;
    }

    /// A part attached to the cell. Angle is in degrees around the body: 0 is the front, 90 the right side.
    [Serializable]
    public class PlacedPart
    {
        public int uid;
        public string id;
        public float angle;
        public float scale = 1f;
        /// For eyes: how far out from the middle toward the edge they sit (0.3 = high on top, 0.97 = on the side).
        /// 0 means the usual spot (0.55), so cells saved before this keep their eyes where they were.
        public float spot;
        /// uid of the mirrored twin when placed with symmetry, or 0.
        public int pairUid;
    }

    /// How the cell's skin is faceted. Normal is first so older saves stay as they were.
    public enum BodyTexture { Normal, Smooth, Polygon, MorePolygon }

    /// The cell's overall shape: the usual oval, a U, the oval turned sideways, or a long noodle.
    public enum BodyType { Normal, UShaped, Sideways, Noodle }

    [Serializable]
    public class CellDesign
    {
        public string name = "Sporkling";
        public Color bodyColor = new Color(0.45f, 0.86f, 0.74f, 0.62f);
        /// Spine length and body width, as multiples of the starting shape.
        public float length = 1f, width = 1f;
        public BodyTexture bodyTexture = BodyTexture.Normal;
        public BodyType bodyType = BodyType.Normal;

        public const float MinLength = 0.7f, MaxLength = 1.9f, MinWidth = 0.55f, MaxWidth = 1.4f;
        public List<PlacedPart> parts = new List<PlacedPart>();
        public int nextUid = 1;

        public CellDesign Clone() => JsonUtility.FromJson<CellDesign>(JsonUtility.ToJson(this));

        public PlacedPart Find(int uid) => parts.Find(p => p.uid == uid);

        public PlacedPart Add(string id, float angle, float scale = 1f)
        {
            var p = new PlacedPart { uid = nextUid++, id = id, angle = angle, scale = scale };
            parts.Add(p);
            return p;
        }

        /// The starting cell: a siphon mouth (eats plants and meat), a tail and a pair of eyes.
        public static CellDesign Starter()
        {
            var d = new CellDesign();
            d.Add("siphon", 0f);
            d.Add("flagellum", 180f);
            var l = d.Add("eye", -32f);
            var r = d.Add("eye", 32f);
            l.pairUid = r.uid;
            r.pairUid = l.uid;
            return d;
        }
    }

    public struct CellStats
    {
        public float speed, turn, bite, dash, spike, toxin, spark, sight;
        public Diet diet;

        public bool CanEatPlants => diet == Diet.Herbivore || diet == Diet.Omnivore;
        public bool CanEatMeat => diet == Diet.Carnivore || diet == Diet.Omnivore;

        /// Bodies turn at this share of their turn stat, so a cell swings round instead of snapping.
        public const float TurnShare = 1f;

        /// Turns a body toward its swimming direction: no faster than its turn rate, and easing off as it lines up.
        public static Quaternion Turn(Quaternion from, Vector3 velocity, float turn, float dt)
        {
            var to = Quaternion.LookRotation(velocity);
            float left = Quaternion.Angle(from, to);
            float rate = Mathf.Min(turn * TurnShare, Mathf.Max(30f, left * 5f));
            return Quaternion.RotateTowards(from, to, rate * dt);
        }

        public static CellStats From(CellDesign d)
        {
            var s = new CellStats { speed = 2.4f, turn = 140f };
            bool plants = false, meat = false;
            // Each kind of movement part adds its speed (and dash) once, however many of it the cell has and whatever their size.
            var moverKinds = new HashSet<string>();
            foreach (var p in d.parts)
            {
                var def = PartCatalog.Get(p.id);
                if (def == null) continue;
                float k = Mathf.Lerp(0.75f, 1.25f, Mathf.InverseLerp(0.6f, 1.6f, p.scale));
                if (moverKinds.Add(def.id))
                {
                    s.speed += def.speed;
                    s.dash += def.dash;
                }
                s.turn += def.turn * k;
                s.bite += def.bite * k;
                s.spike += def.spike * k;
                s.toxin += def.toxin * k;
                s.spark += def.spark * k;
                s.sight += def.sight * k;
                if (def.diet == Diet.Herbivore || def.diet == Diet.Omnivore) plants = true;
                if (def.diet == Diet.Carnivore || def.diet == Diet.Omnivore) meat = true;
            }
            s.diet = plants && meat ? Diet.Omnivore : plants ? Diet.Herbivore : meat ? Diet.Carnivore : Diet.None;
            return s;
        }
    }

    public static class PartCatalog
    {
        static Color C(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

        public static readonly List<PartDef> All = new List<PartDef>
        {
            new PartDef { id = "sieve", name = "Sieve mouth", group = PartGroup.Mouth, cost = 15, color = C("#7fd3a0"), diet = Diet.Herbivore,
                description = "A ring of fine bristles that filters drifting plant matter. Eats seaweed." },
            new PartDef { id = "jaw", name = "Snapper jaw", group = PartGroup.Mouth, cost = 15, color = C("#e8735a"), diet = Diet.Carnivore, bite = 1f,
                description = "Hinged pincers that tear meat. Eats meat and bites hard." },
            new PartDef { id = "siphon", name = "Siphon", group = PartGroup.Mouth, cost = 25, color = C("#e0b04f"), diet = Diet.Omnivore, bite = 0.4f,
                description = "A sucking tube that drinks anything. Eats seaweed and meat, with a weak bite." },
            new PartDef { id = "flagellum", name = "Flagellum", group = PartGroup.Movement, cost = 15, color = C("#5fb7e8"), speed = 1f,
                description = "A whipping tail. +1 speed (more tails look good but add no more speed)." },
            new PartDef { id = "cilia", name = "Cilia fringe", group = PartGroup.Movement, cost = 10, color = C("#9be3e0"), speed = 1f, turn = 90f,
                description = "Rows of beating hairs. Sharper turns and +1 speed (only once)." },
            new PartDef { id = "jet", name = "Pulse jet", group = PartGroup.Movement, cost = 20, color = C("#7a8cf0"), speed = 2f, dash = 1f,
                description = "Squeezes water out in a burst. +2 speed (only once), and press Space to dash." },
            new PartDef { id = "spike", name = "Barb spike", group = PartGroup.Defence, cost = 20, color = C("#f2ede0"), spike = 1f,
                description = "A hard barb. Hurts cells you ram into." },
            new PartDef { id = "toxin", name = "Toxin gland", group = PartGroup.Defence, cost = 20, color = C("#a46be8"), toxin = 1f,
                description = "Leaks a toxic cloud behind you while you swim." },
            new PartDef { id = "spark", name = "Spark organ", group = PartGroup.Defence, cost = 25, color = C("#ffd34d"), spark = 1f,
                description = "Builds up a charge and shocks any cell that touches you, then charges up again." },
            new PartDef { id = "eye", name = "Ocellus eye", group = PartGroup.Sense, cost = 10, color = C("#3a8fa0"), sight = 1f, onTop = true,
                description = "A light-sensing eye with a blue iris. Without any eyes your cell is blind." },
            new PartDef { id = "eye_brown", name = "Umber eye", group = PartGroup.Sense, cost = 10, color = C("#7a4a24"), sight = 1f, onTop = true,
                description = "A light-sensing eye with a brown iris. Without any eyes your cell is blind." },
            new PartDef { id = "eye_stalk", name = "Stalk eye", group = PartGroup.Sense, cost = 15, color = C("#b89c6c"), sight = 1f, onTop = true, devOnly = true,
                description = "A snail-like eye on a long, bendy stalk that sways as it looks around." },
        };

        /// (Asked for every part of everybody in every frame, so it doesn't look through the list.)
        public static PartDef Get(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
        static readonly Dictionary<string, PartDef> byId = All.ToDictionary(p => p.id);
    }
}
