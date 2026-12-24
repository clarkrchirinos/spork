using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using UnityEngine;

namespace Spork.Fish
{
    public enum FishPartGroup { Mouth, Fins, Eyes, Defence, Decoration }

    /// The body shape buttons in the fish editor: each sets the spine's sections in one go.
    public enum FishShape { Normal, Eel, Round, Flat }

    /// One kind of fish part: what it costs and what it adds to the fish.
    public class FishPartDef
    {
        public string id, name, description;
        public FishPartGroup group;
        public int cost;
        public Color color;
        public Diet diet = Diet.None;
        public float speed, turn, bite, dash, ink, sight;
        /// The cell part this one comes from when a cell becomes a fish (or null for a new part).
        public string fromCell;
        /// Where on the body it goes by default: Tip = the front of the head, Tail = the end of the tail,
        /// Top = along the back, Side = on the flanks (in mirrored pairs).
        public Mount mount;
        /// Only offered in the secret fish maker, never in the player's own editor.
        public bool devOnly;
        /// Eyes use the cell stage's eye models.
        public string cellModel;

        public enum Mount { Tip, Tail, Top, Side }
    }

    /// One round section of the spine. Width and height are radii.
    [Serializable]
    public class SpineSection
    {
        public float width = 0.4f, height = 0.45f;
        /// How far this part of the spine is raised (or lowered, below 0) from a straight line. Only the creature editor bends
        /// the spine; fish keep it straight.
        public float rise;
        /// How far it is moved forward (or back, below 0) from its place in a straight line (creatures only, like rise).
        public float shift;
        public SpineSection() { }
        public SpineSection(float w, float h, float r = 0f, float s = 0f) { width = w; height = h; rise = r; shift = s; }
    }

    /// A part stuck on the fish. along: 0 = tail end, 1 = head end. around: degrees round the body, 0 = top, 90 = right, 180 = belly.
    /// Parts with Mount Tip or Tail sit on the very end whatever along says.
    [Serializable]
    public class FishPart
    {
        public int uid;
        public string id;
        public float along = 0.5f, around;
        public float scale = 1f;
        public int pairUid;
    }

    [Serializable]
    public class FishDesign
    {
        public string name = "Finling";
        public Color bodyColor = new Color(0.45f, 0.86f, 0.74f, 1f);
        public BodyTexture bodyTexture = BodyTexture.Normal;
        public FishShape shape = FishShape.Normal;
        /// From the head (index 0) to the tail.
        public List<SpineSection> sections = new List<SpineSection>();
        public List<FishPart> parts = new List<FishPart>();
        public int nextUid = 1;

        public const int MinSections = 3, MaxSections = 9, StartSections = 5;
        public const float MinRadius = 0.12f, MaxRadius = 1.1f;
        /// The distance between two sections along the spine.
        public const float Gap = 0.42f;

        public FishDesign Clone() => JsonUtility.FromJson<FishDesign>(JsonUtility.ToJson(this));
        public FishPart Find(int uid) => parts.Find(p => p.uid == uid);

        public FishPart Add(string id, float along, float around, float scale = 1f)
        {
            var p = new FishPart { uid = nextUid++, id = id, along = along, around = around, scale = scale };
            parts.Add(p);
            return p;
        }

        /// Adds a part and its mirror twin on the other side (unless it sits on the middle line).
        public FishPart AddPair(string id, float along, float around, float scale = 1f)
        {
            var a = Add(id, along, around, scale);
            if (Mathf.Abs(Mathf.DeltaAngle(around, 0f)) < 8f || Mathf.Abs(Mathf.DeltaAngle(around, 180f)) < 8f) return a;
            var b = Add(id, along, -around, scale);
            a.pairUid = b.uid;
            b.pairUid = a.uid;
            return a;
        }

        public void RemovePart(int uid)
        {
            var p = Find(uid);
            if (p == null) return;
            parts.Remove(p);
            if (p.pairUid != 0) parts.RemoveAll(q => q.uid == p.pairUid);
        }

        /// Sets the spine to one of the body shape buttons, keeping how many sections there are (Eel gets at least 7).
        public void SetShape(FishShape s, int count = 0)
        {
            shape = s;
            if (count <= 0) count = sections.Count > 0 ? sections.Count : StartSections;
            if (s == FishShape.Eel) count = Mathf.Max(count, 7);
            if (s == FishShape.Round) count = Mathf.Min(count, 5);
            count = Mathf.Clamp(count, MinSections, MaxSections);
            sections.Clear();
            for (int i = 0; i < count; i++)
            {
                float k = count == 1 ? 0f : i / (float)(count - 1); // 0 head .. 1 tail
                // A fish profile: fattest a third of the way back, narrowing to the tail.
                float bulge = Mathf.Sin(Mathf.Lerp(0.55f, Mathf.PI - 0.25f, k));
                float w, h;
                switch (s)
                {
                    case FishShape.Eel: w = 0.2f + 0.08f * bulge; h = 0.24f + 0.1f * bulge; break;
                    case FishShape.Round: w = 0.32f + 0.42f * bulge; h = 0.38f + 0.48f * bulge; break;
                    case FishShape.Flat: w = 0.16f + 0.14f * bulge; h = 0.3f + 0.55f * bulge; break;
                    default: w = 0.2f + 0.3f * bulge; h = 0.24f + 0.36f * bulge; break;
                }
                sections.Add(new SpineSection(Mathf.Clamp(w, MinRadius, MaxRadius), Mathf.Clamp(h, MinRadius, MaxRadius)));
            }
        }

        /// Adds a section at the tail end (copying the last one), or takes one off. Returns false at the limits.
        public bool Lengthen(int by)
        {
            if (by > 0)
            {
                if (sections.Count >= MaxSections) return false;
                var last = sections[sections.Count - 1];
                // It carries on the way the spine points there.
                var before = sections[sections.Count - 2];
                var on = new Vector2(last.rise - before.rise, last.shift - before.shift - Gap).normalized * Gap;
                sections.Add(new SpineSection(Mathf.Max(MinRadius, last.width * 0.85f), Mathf.Max(MinRadius, last.height * 0.85f), last.rise + on.x, last.shift + on.y + Gap));
                return true;
            }
            if (by < 0)
            {
                if (sections.Count <= MinSections) return false;
                sections.RemoveAt(sections.Count - 1);
                return true;
            }
            return false;
        }

        /// A bare fish with the usual spine and no parts.
        public static FishDesign Bare()
        {
            var d = new FishDesign();
            d.SetShape(FishShape.Normal, StartSections);
            return d;
        }

        /// The starting fish when the stage is played without a cell: a snout mouth, a tail fin, side fins and two eyes.
        public static FishDesign Starter()
        {
            var d = Bare();
            d.Add("snout", 1f, 0f);
            d.Add("tailfin", 0f, 0f);
            d.AddPair("sidefins", 0.62f, 100f);
            d.AddPair("fisheye", 0.86f, 62f);
            return d;
        }

        /// Turns the cell from the cell stage into a fish: colour and skin kept, and every cell part becomes its fish part,
        /// in about the same place round the body (front of the cell = head, back = tail, sides = flanks).
        public static FishDesign FromCell(CellDesign cell)
        {
            var d = Bare();
            if (cell == null) return Starter();
            d.name = string.IsNullOrEmpty(cell.name) ? d.name : cell.name;
            var c = cell.bodyColor;
            d.bodyColor = new Color(c.r, c.g, c.b, 1f);
            d.bodyTexture = cell.bodyTexture;
            if (cell.bodyType == BodyType.Noodle) d.SetShape(FishShape.Eel);
            else if (cell.bodyType == BodyType.Sideways) d.SetShape(FishShape.Round);
            var uids = new Dictionary<int, FishPart>();
            foreach (var cp in cell.parts)
            {
                var def = FishPartCatalog.FromCellPart(cp.id);
                // The mouth is added once below, from the cell's diet (a fish has one mouth at the front of its head).
                if (def == null || def.group == FishPartGroup.Mouth) continue;
                float a = cp.angle; // 0 front, 90 right, 180 back
                float along = Mathf.Lerp(0.12f, 0.9f, 0.5f + 0.5f * Mathf.Cos(a * Mathf.Deg2Rad));
                float side = Mathf.Abs(Mathf.Sin(a * Mathf.Deg2Rad)) < 0.25f ? 0f : Mathf.Sign(Mathf.Sin(a * Mathf.Deg2Rad));
                float around;
                switch (def.mount)
                {
                    case FishPartDef.Mount.Tip: along = 1f; around = 0f; break;
                    case FishPartDef.Mount.Tail: along = 0f; around = 0f; break;
                    case FishPartDef.Mount.Top: around = 0f; break;
                    default:
                        if (def.group == FishPartGroup.Eyes) { along = 0.86f; around = side == 0f ? 0f : 62f * side; }
                        else around = side == 0f ? 100f : 100f * side;
                        break;
                }
                var fp = d.Add(def.id, along, around, Mathf.Clamp(cp.scale, 0.6f, 1.6f));
                uids[cp.uid] = fp;
            }
            var diet = CellStats.From(cell).diet;
            string mouth = diet == Diet.Herbivore ? "lips" : diet == Diet.Carnivore ? "fangs" : diet == Diet.Omnivore ? "snout" : null;
            if (mouth != null)
            {
                float mScale = 1f;
                foreach (var cp in cell.parts)
                    if (FishPartCatalog.FromCellPart(cp.id)?.id == mouth) mScale = Mathf.Clamp(cp.scale, 0.6f, 1.6f);
                d.Add(mouth, 1f, 0f, mScale);
            }
            // Keep mirrored twins paired.
            foreach (var cp in cell.parts)
                if (cp.pairUid != 0 && uids.TryGetValue(cp.uid, out var a) && uids.TryGetValue(cp.pairUid, out var b))
                {
                    a.pairUid = b.uid;
                    b.pairUid = a.uid;
                    if (a.around != 0f && Mathf.Approximately(a.around, b.around)) b.around = -a.around;
                }
            // Two tails on one cell would sit on top of each other on a fish: keep just one of each end part.
            var seenEnd = new HashSet<string>();
            d.parts.RemoveAll(p =>
            {
                var def = FishPartCatalog.Get(p.id);
                if (def.mount != FishPartDef.Mount.Tip && def.mount != FishPartDef.Mount.Tail) return false;
                return !seenEnd.Add(def.mount == FishPartDef.Mount.Tip ? "tip" : "tail" + def.id);
            });
            return d;
        }
    }

    public struct FishStats
    {
        public float speed, turn, bite, dash, ink, sight;
        public Diet diet;

        public bool CanEatPlants => diet == Diet.Herbivore || diet == Diet.Omnivore;
        public bool CanEatMeat => diet == Diet.Carnivore || diet == Diet.Omnivore;

        public const float BaseSpeed = 3f, BaseTurn = 90f;

        public static FishStats From(FishDesign d)
        {
            var s = new FishStats { speed = BaseSpeed, turn = BaseTurn };
            bool plants = false, meat = false;
            // Like the cell: each kind of fin adds its speed (and dash) once, however many the fish has.
            var kinds = new HashSet<string>();
            foreach (var p in d.parts)
            {
                var def = FishPartCatalog.Get(p.id);
                if (def == null) continue;
                float k = Mathf.Lerp(0.75f, 1.25f, Mathf.InverseLerp(0.6f, 1.6f, p.scale));
                if (kinds.Add(def.id))
                {
                    s.speed += def.speed;
                    s.dash += def.dash;
                    s.ink += def.ink;
                }
                s.turn += def.turn * k;
                s.bite += def.bite * k;
                s.sight += def.sight * k;
                if (def.diet == Diet.Herbivore || def.diet == Diet.Omnivore) plants = true;
                if (def.diet == Diet.Carnivore || def.diet == Diet.Omnivore) meat = true;
            }
            s.diet = plants && meat ? Diet.Omnivore : plants ? Diet.Herbivore : meat ? Diet.Carnivore : Diet.None;
            return s;
        }
    }

    public static class FishPartCatalog
    {
        static Color C(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

        public static readonly List<FishPartDef> All = new List<FishPartDef>
        {
            new FishPartDef { id = "lips", name = "Grazer lips", group = FishPartGroup.Mouth, cost = 15, color = C("#7fd3a0"), diet = Diet.Herbivore, fromCell = "sieve", mount = FishPartDef.Mount.Tip,
                description = "Soft, rubbery lips for nibbling plants. Eats seaweed." },
            new FishPartDef { id = "fangs", name = "Fang jaw", group = FishPartGroup.Mouth, cost = 15, color = C("#e8735a"), diet = Diet.Carnivore, bite = 1f, fromCell = "jaw", mount = FishPartDef.Mount.Tip,
                description = "A strong jaw lined with sharp teeth. Eats meat and bites hard (left click)." },
            new FishPartDef { id = "snout", name = "Snout mouth", group = FishPartGroup.Mouth, cost = 25, color = C("#e0b04f"), diet = Diet.Omnivore, bite = 0.4f, fromCell = "siphon", mount = FishPartDef.Mount.Tip,
                description = "A long snout that sucks up anything. Eats seaweed and meat, with a weak bite." },
            new FishPartDef { id = "tailfin", name = "Tail fin", group = FishPartGroup.Fins, cost = 15, color = C("#5fb7e8"), speed = 2f, fromCell = "flagellum", mount = FishPartDef.Mount.Tail,
                description = "A broad forked tail. +2 speed (more tails look good but add no more speed)." },
            new FishPartDef { id = "sidefins", name = "Side fins", group = FishPartGroup.Fins, cost = 10, color = C("#9be3e0"), speed = 0.5f, turn = 50f, fromCell = "cilia", mount = FishPartDef.Mount.Side,
                description = "Paddle fins on your flanks. Sharper turns and a little speed." },
            new FishPartDef { id = "burstfin", name = "Burst fin", group = FishPartGroup.Fins, cost = 20, color = C("#7a8cf0"), speed = 1f, dash = 1f, fromCell = "jet", mount = FishPartDef.Mount.Side,
                description = "A frilly fin that kicks hard. +1 speed, and your sprints (Shift) are faster and last longer." },
            new FishPartDef { id = "backfin", name = "Back fin", group = FishPartGroup.Fins, cost = 10, color = C("#4fa3c8"), turn = 35f, mount = FishPartDef.Mount.Top,
                description = "A sail along your back that keeps you steady. Tighter turns." },
            new FishPartDef { id = "spines", name = "Fin spines", group = FishPartGroup.Decoration, cost = 10, color = C("#f2ede0"), fromCell = "spike", mount = FishPartDef.Mount.Top,
                description = "A row of pale spines. Just for looks." },
            new FishPartDef { id = "inksack", name = "Ink sack", group = FishPartGroup.Defence, cost = 20, color = C("#5b3f8a"), ink = 1f, fromCell = "toxin", mount = FishPartDef.Mount.Side,
                description = "Press Q to squirt a dark cloud of ink. Fish chasing you lose track of you for a few seconds." },
            new FishPartDef { id = "bulb", name = "Glow bulb", group = FishPartGroup.Decoration, cost = 15, color = C("#ffd34d"), fromCell = "spark", mount = FishPartDef.Mount.Top,
                description = "A softly glowing lure on a stalk. Just for looks." },
            new FishPartDef { id = "fisheye", name = "Blue eye", group = FishPartGroup.Eyes, cost = 10, color = C("#3a8fa0"), sight = 1f, fromCell = "eye", mount = FishPartDef.Mount.Side, cellModel = "eye",
                description = "A round eye with a blue iris. Without any eyes your fish is blind." },
            new FishPartDef { id = "fisheye_brown", name = "Brown eye", group = FishPartGroup.Eyes, cost = 10, color = C("#7a4a24"), sight = 1f, fromCell = "eye_brown", mount = FishPartDef.Mount.Side, cellModel = "eye_brown",
                description = "A round eye with a brown iris. Without any eyes your fish is blind." },
            new FishPartDef { id = "fisheye_stalk", name = "Stalk eye", group = FishPartGroup.Eyes, cost = 15, color = C("#b89c6c"), sight = 1f, fromCell = "eye_stalk", mount = FishPartDef.Mount.Top, cellModel = "eye_stalk", devOnly = true,
                description = "An eye on a long, bendy stalk." },
        };

        /// (Asked for every part of everybody in every frame, so it doesn't look through the list.)
        public static FishPartDef Get(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
        static readonly Dictionary<string, FishPartDef> byId = All.ToDictionary(p => p.id);
        public static FishPartDef FromCellPart(string cellId) => All.Find(p => p.fromCell == cellId);
    }
}
