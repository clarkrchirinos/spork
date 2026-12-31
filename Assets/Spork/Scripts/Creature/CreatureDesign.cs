using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Fish;
using UnityEngine;

namespace Spork.Creature
{
    public enum CreaturePartGroup { Mouth, Eyes, Legs, Feet, Attack, Social, Wings, Defence, Decoration, Arms }

    /// What is drawn on the skin in the second colour. Auto: picked from the body colour (creatures made before patterns).
    public enum CreaturePattern { Auto, Plain, Spots, Stripes, Patches, Saddle, Bands }

    /// One kind of land creature part: what it costs and what it adds.
    public class CreaturePartDef
    {
        public string id, name, description;
        public CreaturePartGroup group;
        public int cost;
        public Color color;
        public Diet diet = Diet.None;
        public float bite, claw, charge, club, spikes, sing, dance, pose, glide, flap, stink, sight, speed, jump;
        /// The fish part this one comes from when a fish becomes a land creature (or null).
        public string fromFish;
        /// Where it goes: Tip = the front of the head, Tail = the end of the tail, Top = along the back,
        /// Side = on the flanks (mirrored), Under = under the chin or belly, Foot = the end of a leg.
        public Mount mount;
        /// Free from the start of the stage (unlocked without being found).
        public bool starter;
        /// Only in the secret species maker.
        public bool devOnly;
        /// Arms: hands that pick fruit off trees.
        public bool grab;
        /// Eyes made here: the iris colour, and a slit pupil (like a lizard's) instead of a round one.
        public bool slit;

        public enum Mount { Tip, Tail, Top, Side, Under, Foot }
    }

    /// A part stuck on the creature. along: 0 = tail end, 1 = head end. around: degrees round the body, 0 = top, 90 = right, 180 = belly.
    [Serializable]
    public class CreaturePart
    {
        public int uid;
        public string id;
        public float along = 0.5f, around;
        public float scale = 1f;
        public int pairUid;

        /// Arms only: where the elbow and the hand are, measured from the shoulder of a right-hand arm in the arm's own space
        /// (a left arm is the mirror image), and how thick the arm is. An elbow of nothing is the arm as it comes.
        public Vector3 elbow, hand;
        public float thickness = 1f;

        /// The arm as it comes: hanging down, with the hand reaching forward.
        public static readonly Vector3 PlainElbow = new Vector3(-0.24f, -0.05f, 0.08f), PlainHand = new Vector3(-0.31f, 0.17f, 0.09f);
        /// How long each half of an arm can be (in the arm's own space), and how thin and thick.
        public const float MinArmBone = 0.1f, MaxArmBone = 0.75f, Thinnest = 0.6f, Thickest = 1.8f;

        /// Its shape was changed.
        public bool Shaped => elbow != Vector3.zero || Mathf.Abs(Thickness - 1f) > 0.001f;
        public Vector3 Elbow => elbow != Vector3.zero ? elbow : PlainElbow;
        public Vector3 Hand => elbow != Vector3.zero ? hand : PlainHand;
        public float Thickness => thickness > 0f ? Mathf.Clamp(thickness, Thinnest, Thickest) : 1f;
        public float ArmReach => Elbow.magnitude + (Hand - Elbow).magnitude;
        public bool Left => Mathf.DeltaAngle(0f, around) < -1f;

        /// Gives the arm a shape, within sensible limits.
        public void Shape(Vector3 newElbow, Vector3 newHand, float newThickness)
        {
            static Vector3 Bone(Vector3 v) => (v.sqrMagnitude < 1e-6f ? Vector3.left : v.normalized) * Mathf.Clamp(v.magnitude, MinArmBone, MaxArmBone);
            elbow = Bone(newElbow);
            hand = elbow + Bone(newHand - elbow);
            thickness = Mathf.Clamp(newThickness, Thinnest, Thickest);
        }

        /// Takes on the shape of another arm.
        public void ShapeLike(CreaturePart other) { elbow = other.elbow; hand = other.hand; thickness = other.thickness; }
    }

    /// A bendy leg: it grows from the body at (along, around); knee and foot are where they sit, measured from the hip,
    /// in the body's space for a right-hand leg (a left leg is the mirror image). The editor's handles drag these.
    [Serializable]
    public class CreatureLeg
    {
        public int uid, pairUid;
        public float along = 0.6f, around = 130f;
        public Vector3 knee = new Vector3(0.12f, -0.28f, 0.1f);
        public Vector3 foot = new Vector3(0.16f, -0.62f, 0f);
        public float thickness = 1f;
        public string footId = "foot_plain";
        /// The foot stands on the ground (the editor keeps it there when the body is raised or lowered). Dragging a foot up
        /// off the ground lifts it.
        public bool planted = true;

        public float Upper => Mathf.Max(0.05f, knee.magnitude);
        public float Lower => Mathf.Max(0.05f, (foot - knee).magnitude);
        public float Reach => Upper + Lower;
        public bool Left => Mathf.DeltaAngle(0f, around) < -1f;

        /// Keeps the knee and foot within sensible limits (the editor calls this after every drag).
        public void Clamp()
        {
            knee = Vector3.ClampMagnitude(knee, CreatureDesign.MaxBone);
            if (knee.magnitude < CreatureDesign.MinBone) knee = (knee.sqrMagnitude < 1e-6f ? Vector3.down : knee.normalized) * CreatureDesign.MinBone;
            var shin = foot - knee;
            shin = Vector3.ClampMagnitude(shin, CreatureDesign.MaxBone);
            if (shin.magnitude < CreatureDesign.MinBone) shin = (shin.sqrMagnitude < 1e-6f ? Vector3.down : shin.normalized) * CreatureDesign.MinBone;
            foot = knee + shin;
            thickness = Mathf.Clamp(thickness, 0.6f, 1.8f);
        }
    }

    [Serializable]
    public class CreatureDesign
    {
        public string name = "Walker";
        public Color bodyColor = new Color(0.45f, 0.86f, 0.74f, 1f);
        /// The Smother has taken it: felt from head to foot, and lamps for eyes. (Never saved, and a clone is free of it.)
        [System.NonSerialized] public bool felted;
        public BodyTexture bodyTexture = BodyTexture.Normal;
        /// The second colour (see-through = worked out from the body colour) and the pattern it makes.
        public Color accentColor = new Color(0f, 0f, 0f, 0f);
        public CreaturePattern pattern = CreaturePattern.Auto;

        int ColorHash
        {
            get
            {
                uint h = (uint)(Mathf.RoundToInt(bodyColor.r * 63f) * 4096 + Mathf.RoundToInt(bodyColor.g * 63f) * 64 + Mathf.RoundToInt(bodyColor.b * 63f));
                return (int)((h * 2654435761u) >> 17);
            }
        }
        /// The pattern really worn.
        public CreaturePattern Pattern => pattern != CreaturePattern.Auto ? pattern : (CreaturePattern)(2 + ColorHash % 5);
        /// The second colour really worn: by default a deeper shade of the body, a little further round the rainbow.
        public Color Accent
        {
            get
            {
                if (accentColor.a > 0.5f) return accentColor;
                Color.RGBToHSV(bodyColor, out float h, out float s, out float v);
                // Yellows and browns lean to red (leaning to green turns them to mud).
                h = Mathf.Repeat(h + (h > 0.05f && h < 0.24f ? -0.055f : ColorHash % 2 == 0 ? 0.08f : -0.08f), 1f);
                return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.05f + 0.1f), v * 0.6f);
            }
        }
        /// The belly: a pale, warm shade of the body.
        public Color Belly => Color.Lerp(bodyColor, new Color(1f, 0.96f, 0.84f), 0.62f);
        public FishShape shape = FishShape.Normal;
        /// The same spine as the fish: from the head (index 0) to the tail.
        public List<SpineSection> sections = new List<SpineSection>();
        public List<CreaturePart> parts = new List<CreaturePart>();
        public List<CreatureLeg> legs = new List<CreatureLeg>();
        public int nextUid = 1;
        /// How high the middle of the spine stands off the ground (0 = worked out from the legs when the body is built).
        public float lift;

        public const int MaxLegPairs = 4;
        public const float MinBone = 0.12f, MaxBone = 0.9f;

        public CreatureDesign Clone() => JsonUtility.FromJson<CreatureDesign>(JsonUtility.ToJson(this));
        public CreaturePart Find(int uid) => parts.Find(p => p.uid == uid);
        public CreatureLeg FindLeg(int uid) => legs.Find(l => l.uid == uid);
        public int LegPairs => legs.FindAll(l => !l.Left).Count;

        static bool OnMiddle(float around) => Mathf.Abs(Mathf.DeltaAngle(around, 0f)) < 8f || Mathf.Abs(Mathf.DeltaAngle(around, 180f)) < 8f;

        public CreaturePart Add(string id, float along, float around, float scale = 1f)
        {
            var p = new CreaturePart { uid = nextUid++, id = id, along = along, around = around, scale = scale };
            parts.Add(p);
            return p;
        }

        /// Adds a part and its mirror twin on the other side (unless it sits on the middle line).
        public CreaturePart AddPair(string id, float along, float around, float scale = 1f)
        {
            var a = Add(id, along, around, scale);
            if (OnMiddle(around)) return a;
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

        /// Adds a pair of legs (right and left). Returns the right leg, or null at the limit of 4 pairs.
        public CreatureLeg AddLegs(float along, float around = 130f, string footId = "foot_plain")
        {
            if (LegPairs >= MaxLegPairs) return null;
            around = Mathf.Clamp(Mathf.Abs(around), 30f, 175f);
            var r = new CreatureLeg { uid = nextUid++, along = along, around = around, footId = footId };
            var l = new CreatureLeg { uid = nextUid++, along = along, around = -around, footId = footId };
            r.pairUid = l.uid;
            l.pairUid = r.uid;
            legs.Add(r);
            legs.Add(l);
            return r;
        }

        public void RemoveLegs(int uid)
        {
            var l = FindLeg(uid);
            if (l == null) return;
            legs.Remove(l);
            if (l.pairUid != 0) legs.RemoveAll(q => q.uid == l.pairUid);
        }

        /// Changes one arm's shape and gives its twin the same (mirrored by the body).
        public void ShapeArm(int uid, Vector3 elbow, Vector3 hand, float thickness)
        {
            var p = Find(uid);
            if (p == null) return;
            p.Shape(elbow, hand, thickness);
            Find(p.pairUid)?.ShapeLike(p);
        }

        /// Changes one leg's shape and gives its twin the same (mirrored by the body).
        public void ShapeLeg(int uid, Vector3 knee, Vector3 foot)
        {
            var l = FindLeg(uid);
            if (l == null) return;
            l.knee = knee;
            l.foot = foot;
            l.Clamp();
            var twin = FindLeg(l.pairUid);
            if (twin != null) { twin.knee = l.knee; twin.foot = l.foot; twin.thickness = l.thickness; twin.footId = l.footId; twin.planted = l.planted; }
        }

        public void SetFoot(int uid, string footId)
        {
            var l = FindLeg(uid);
            if (l == null) return;
            l.footId = footId;
            var twin = FindLeg(l.pairUid);
            if (twin != null) twin.footId = footId;
        }

        /// The spine as a bare fish (no parts): the creature's skin is lofted exactly like the fish's.
        public FishDesign Spine()
        {
            var f = new FishDesign { name = name, bodyColor = bodyColor, bodyTexture = bodyTexture, shape = shape };
            foreach (var s in sections) f.sections.Add(new SpineSection(s.width, s.height, s.rise, s.shift));
            return f;
        }

        // ---------- Dragging the spine ----------

        /// How near and how far apart two sections can be pulled (in gaps), and how far the spine reaches from the middle.
        public const float Nearest = 0.7f, Farthest = 1.3f, MaxReach = 2.6f;

        /// Where section i's middle is: x is up, y is forward.
        public Vector2 SectionAt(int i) => new Vector2(sections[i].rise, ((sections.Count - 1) * 0.5f - i) * FishDesign.Gap + sections[i].shift);

        /// The sharpest corner (degrees) the spine can have at section i: less for a thick body, so it doesn't fold into itself.
        float Sharpest(int i) => Mathf.Clamp(FishDesign.Gap * 0.95f / Mathf.Max(0.1f, sections[i].height) * Mathf.Rad2Deg, 22f, 75f);

        /// Moves section i to a place (x up, y forward). The rest of the spine follows like a rope: each section stays about a gap
        /// from the next, without sharp corners. Nothing goes below the floor (how far down it is from the middle of the body).
        public void DragSection(int i, Vector2 to, float floor)
        {
            int n = sections.Count;
            var p = new Vector2[n];
            for (int k = 0; k < n; k++) p[k] = SectionAt(k);
            Vector2 Keep(int k, Vector2 at) => new Vector2(Mathf.Clamp(at.x, Mathf.Min(p[k].x, floor + sections[k].height * 0.8f), MaxReach), Mathf.Clamp(at.y, -MaxReach, MaxReach));
            p[i] = Keep(i, to);
            // The bit of spine from one section to the next, not too short or long.
            Vector2 Link(int from, int next, Vector2 way)
            {
                var d = p[next] - p[from];
                float len = d.magnitude;
                if (len < 1e-4f) { d = way; len = 1f; }
                return d / len * Mathf.Clamp(len, FishDesign.Gap * Nearest, FishDesign.Gap * Farthest);
            }
            static Vector2 Turned(Vector2 v, float degrees) { float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }
            var ahead = i > 0 ? Link(i, i - 1, new Vector2(0f, 1f)) : Vector2.zero;
            var behind = i < n - 1 ? Link(i, i + 1, new Vector2(0f, -1f)) : Vector2.zero;
            if (i > 0 && i < n - 1)
            {
                // Too sharp a corner where it is held: both sides give way.
                float corner = Vector2.SignedAngle(-behind, ahead), over = Mathf.Abs(corner) - Sharpest(i);
                if (over > 0f) { ahead = Turned(ahead, -Mathf.Sign(corner) * over * 0.5f); behind = Turned(behind, Mathf.Sign(corner) * over * 0.5f); }
            }
            void Follow(int step, Vector2 link)
            {
                for (int k = i + step; k >= 0 && k < n; k += step)
                {
                    if (k != i + step)
                    {
                        var next = Link(k - step, k, link);
                        float corner = Vector2.SignedAngle(link, next), most = Sharpest(k - step);
                        if (Mathf.Abs(corner) > most) next = Turned(next, Mathf.Sign(corner) * most - corner);
                        link = next;
                    }
                    p[k] = Keep(k, p[k - step] + link);
                }
            }
            Follow(-1, ahead);
            Follow(1, behind);
            for (int k = 0; k < n; k++)
            {
                sections[k].rise = p[k].x;
                sections[k].shift = p[k].y - ((n - 1) * 0.5f - k) * FishDesign.Gap;
            }
        }

        /// Puts the middle of the spine back over the middle of the creature (after dragging a bit of it forward or back).
        public void CentreSpine()
        {
            float middle = 0f;
            foreach (var s in sections) middle += s.shift / sections.Count;
            foreach (var s in sections) s.shift -= middle;
        }

        public void SetShape(FishShape s, int count = 0)
        {
            var f = Spine();
            f.SetShape(s, count);
            shape = s;
            sections = f.sections;
        }

        public bool Lengthen(int by)
        {
            var f = Spine();
            bool ok = f.Lengthen(by);
            sections = f.sections;
            return ok;
        }

        public static CreatureDesign Bare()
        {
            var d = new CreatureDesign();
            d.SetShape(FishShape.Normal, FishDesign.StartSections);
            return d;
        }

        /// The starting creature when the stage is played without a fish: a snout mouth, two eyes, and front and back legs.
        public static CreatureDesign Starter()
        {
            var d = Bare();
            // A big head held up on a short neck, a round belly and a little tail.
            d.Form(0.29f, 0.3f, 0.3f, 0.25f, 0.29f, 0.17f, 0.34f, 0.4f, 0f, 0.32f, 0.37f, 0f, 0.14f, 0.15f, 0.1f);
            d.pattern = CreaturePattern.Saddle;
            d.Add("snout_land", 1f, 0f);
            d.AddPair("eye_blue", 0.9f, 56f, 1.1f);
            d.AddLegs(0.64f);
            d.AddLegs(0.28f);
            return d;
        }

        /// Sets the spine from the head to the tail: width, height and rise for each section.
        public CreatureDesign Form(params float[] whr)
        {
            sections.Clear();
            for (int i = 0; i + 2 < whr.Length; i += 3) sections.Add(new SpineSection(whr[i], whr[i + 1], whr[i + 2]));
            return this;
        }

        /// Turns the fish into a land creature: spine, colour and skin kept, every fish part becomes its land part, and the fins
        /// become legs (side fins a front pair, a tail fin a back pair, a burst fin a pair with spring feet). Always at least one pair.
        public static CreatureDesign FromFish(FishDesign fish)
        {
            if (fish == null) return Starter();
            var d = new CreatureDesign
            {
                name = string.IsNullOrEmpty(fish.name) ? "Walker" : fish.name,
                bodyColor = new Color(fish.bodyColor.r, fish.bodyColor.g, fish.bodyColor.b, 1f),
                bodyTexture = fish.bodyTexture,
                shape = fish.shape,
                pattern = CreaturePattern.Saddle,
            };
            foreach (var s in fish.sections) d.sections.Add(new SpineSection(s.width, s.height));
            if (d.sections.Count < FishDesign.MinSections) d.SetShape(d.shape, FishDesign.StartSections);

            var map = new Dictionary<int, CreaturePart>();
            float? front = null, back = null, spring = null;
            foreach (var fp in fish.parts)
            {
                if (fp.id == "sidefins") { front = front ?? Mathf.Clamp(fp.along, 0.55f, 0.85f); continue; }
                if (fp.id == "tailfin") { back = 0.22f; continue; }
                if (fp.id == "burstfin") { spring = spring ?? Mathf.Clamp(fp.along, 0.15f, 0.5f); continue; }
                var def = CreaturePartCatalog.FromFishPart(fp.id);
                if (def == null) continue;
                float along = fp.along, around = fp.around;
                if (def.mount == CreaturePartDef.Mount.Tip) { along = 1f; around = 0f; }
                else if (def.mount == CreaturePartDef.Mount.Tail) { along = 0f; around = 0f; }
                else if (def.mount == CreaturePartDef.Mount.Top) around = 0f;
                map[fp.uid] = d.Add(def.id, along, around, Mathf.Clamp(fp.scale, 0.6f, 1.6f));
            }
            // Keep mirrored twins paired.
            foreach (var fp in fish.parts)
                if (fp.pairUid != 0 && map.TryGetValue(fp.uid, out var a) && map.TryGetValue(fp.pairUid, out var b)) { a.pairUid = b.uid; b.pairUid = a.uid; }
            // Parts on the middle line only once.
            var seen = new HashSet<string>();
            d.parts.RemoveAll(p =>
            {
                var def = CreaturePartCatalog.Get(p.id);
                if (def.mount != CreaturePartDef.Mount.Tip && def.mount != CreaturePartDef.Mount.Tail) return false;
                return !seen.Add(def.mount == CreaturePartDef.Mount.Tip ? "tip" : "tail" + def.id);
            });

            if (front.HasValue) d.AddLegs(front.Value);
            if (back.HasValue) d.AddLegs(back.Value);
            if (spring.HasValue)
            {
                // Spring feet go on the back legs if there are some, or on a pair of their own.
                var backLegs = back.HasValue ? d.legs.Find(l => !l.Left && Mathf.Approximately(l.along, back.Value)) : null;
                if (backLegs != null) d.SetFoot(backLegs.uid, "foot_spring");
                else d.AddLegs(spring.Value, 130f, "foot_spring");
            }
            if (d.legs.Count == 0) d.AddLegs(0.5f);
            return d;
        }
    }

    public struct CreatureStats
    {
        public float speed, jump, bite, claw, charge, club, spikes, sing, dance, pose, glide, flap, stink, sight;
        /// Has arms: can pick fruit straight off a tree.
        public bool grab;
        public float legLength;
        public int legPairs;
        public Diet diet;

        public bool CanEatPlants => diet == Diet.Herbivore || diet == Diet.Omnivore;
        public bool CanEatMeat => diet == Diet.Carnivore || diet == Diet.Omnivore;
        public bool Slithers => legPairs == 0;
        public bool CanGlide => glide > 0f;
        public float Attack => Mathf.Max(bite, Mathf.Max(claw, Mathf.Max(charge, club)));

        /// Slithering on the belly with no legs.
        public const float SlitherSpeed = 1.3f, SlitherJump = 1.2f;
        /// Walking: a base, plus more for longer legs (length in metres, hip to toe).
        public const float BaseSpeed = 2.4f, SpeedPerLeg = 2.6f, BaseJump = 2.6f, JumpPerLeg = 3.2f;

        public static CreatureStats From(CreatureDesign d)
        {
            var s = new CreatureStats { sing = 1f, dance = 1f, pose = 1f };
            bool plants = false, meat = false;
            var kinds = new HashSet<string>();
            foreach (var p in d.parts)
            {
                var def = CreaturePartCatalog.Get(p.id);
                if (def == null) continue;
                float k = Mathf.Lerp(0.75f, 1.25f, Mathf.InverseLerp(0.6f, 1.6f, p.scale));
                // Like the fish: a second copy of the same part looks good but adds nothing more (a mirrored pair counts once).
                if (!kinds.Add(def.id)) continue;
                s.bite += def.bite * k;
                s.charge += def.charge * k;
                s.club += def.club * k;
                s.spikes += def.spikes * k;
                s.sing += def.sing * k;
                s.dance += def.dance * k;
                s.pose += def.pose * k;
                s.glide = Mathf.Max(s.glide, def.glide);
                s.flap = Mathf.Max(s.flap, def.flap);
                s.stink += def.stink;
                s.sight += def.sight;
                s.speed += def.speed;
                s.jump += def.jump;
                if (def.grab) s.grab = true;
                if (def.diet == Diet.Herbivore || def.diet == Diet.Omnivore) plants = true;
                if (def.diet == Diet.Carnivore || def.diet == Diet.Omnivore) meat = true;
            }
            s.diet = plants && meat ? Diet.Omnivore : plants ? Diet.Herbivore : meat ? Diet.Carnivore : Diet.None;

            s.legPairs = d.LegPairs;
            if (s.legPairs == 0)
            {
                s.speed += SlitherSpeed;
                s.jump += SlitherJump;
                return s;
            }
            // How far the feet reach below the hips (straight down), averaged over the legs.
            float reach = 0f;
            var feet = new HashSet<string>();
            foreach (var l in d.legs)
            {
                reach += -l.foot.y;
                if (l.Left) continue;
                var fd = CreaturePartCatalog.Get(l.footId);
                if (fd != null && feet.Add(fd.id))
                {
                    s.speed += fd.speed;
                    s.jump += fd.jump;
                    s.claw += fd.claw;
                }
            }
            s.legLength = reach / d.legs.Count;
            s.speed += BaseSpeed + SpeedPerLeg * s.legLength;
            s.jump += BaseJump + JumpPerLeg * s.legLength;
            // Long legs dance better.
            s.dance += Mathf.Clamp01((s.legLength - 0.5f) / 0.6f) * 0.5f;
            return s;
        }
    }

    public static class CreaturePartCatalog
    {
        static Color C(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

        public static readonly List<CreaturePartDef> All = new List<CreaturePartDef>
        {
            // Mouths: the diet.
            new CreaturePartDef { id = "beak", name = "Grazer beak", group = CreaturePartGroup.Mouth, cost = 15, color = C("#d9b25a"), diet = Diet.Herbivore, bite = 0.3f, fromFish = "lips", mount = CreaturePartDef.Mount.Tip,
                description = "A blunt beak for snipping fruit and leaves. Eats plants." },
            new CreaturePartDef { id = "maw", name = "Fang maw", group = CreaturePartGroup.Mouth, cost = 15, color = C("#e8735a"), diet = Diet.Carnivore, bite = 1f, fromFish = "fangs", mount = CreaturePartDef.Mount.Tip,
                description = "A big jaw full of fangs. Eats meat and bites hard (left click)." },
            new CreaturePartDef { id = "snout_land", name = "Snout mouth", group = CreaturePartGroup.Mouth, cost = 25, color = C("#e0b04f"), diet = Diet.Omnivore, bite = 0.5f, fromFish = "snout", mount = CreaturePartDef.Mount.Tip,
                description = "A snuffling snout that eats anything: fruit and meat, with a weaker bite." },
            // Better mouths (found): they sing too.
            new CreaturePartDef { id = "beak_song", name = "Song beak", group = CreaturePartGroup.Mouth, cost = 25, color = C("#7ac0e8"), diet = Diet.Herbivore, bite = 0.35f, sing = 1f, mount = CreaturePartDef.Mount.Tip,
                description = "A fine beak that trills and whistles. Eats plants, and much better at Sing." },
            new CreaturePartDef { id = "maw_howl", name = "Howler jaws", group = CreaturePartGroup.Mouth, cost = 25, color = C("#b0405a"), diet = Diet.Carnivore, bite = 1.1f, sing = 1f, mount = CreaturePartDef.Mount.Tip,
                description = "Deep jaws that howl and bite hard. Eats meat, and much better at Sing." },
            new CreaturePartDef { id = "snout_croon", name = "Crooner snout", group = CreaturePartGroup.Mouth, cost = 30, color = C("#c88ad8"), diet = Diet.Omnivore, bite = 0.55f, sing = 1f, mount = CreaturePartDef.Mount.Tip,
                description = "A soft snout that hums a tune. Eats anything, and much better at Sing." },

            // Eyes.
            new CreaturePartDef { id = "eye_blue", name = "Blue eye", group = CreaturePartGroup.Eyes, cost = 10, color = C("#3a8fa0"), sight = 1f, fromFish = "fisheye", mount = CreaturePartDef.Mount.Side,
                description = "A round eye with a blue iris. Without any eyes your creature is blind." },
            new CreaturePartDef { id = "eye_brown", name = "Brown eye", group = CreaturePartGroup.Eyes, cost = 10, color = C("#7a4a24"), sight = 1f, fromFish = "fisheye_brown", mount = CreaturePartDef.Mount.Side,
                description = "A round eye with a brown iris. Without any eyes your creature is blind." },
            new CreaturePartDef { id = "eye_green", name = "Green eye", group = CreaturePartGroup.Eyes, cost = 10, color = C("#4caf50"), sight = 1f, starter = true, mount = CreaturePartDef.Mount.Side,
                description = "A round eye with a green iris. Without any eyes your creature is blind." },
            new CreaturePartDef { id = "eye_reptile", name = "Reptile eye", group = CreaturePartGroup.Eyes, cost = 15, color = C("#e0b020"), sight = 1f, slit = true, mount = CreaturePartDef.Mount.Side,
                description = "A golden eye with a thin slit pupil, like a lizard's." },
            new CreaturePartDef { id = "eye_stalk", name = "Stalk eye", group = CreaturePartGroup.Eyes, cost = 15, color = C("#b89c6c"), sight = 1f, fromFish = "fisheye_stalk", mount = CreaturePartDef.Mount.Side,
                description = "An eye on a long, bendy stalk." },

            // Legs and feet. A leg is a pair; the foot is chosen per pair.
            new CreaturePartDef { id = "leg", name = "Leg", group = CreaturePartGroup.Legs, cost = 10, color = C("#8fc7a8"), starter = true, mount = CreaturePartDef.Mount.Side,
                description = "A bendy leg (with its twin). Drag the hip, knee and foot to shape it. Longer legs run faster and jump higher." },
            new CreaturePartDef { id = "foot_plain", name = "Plain foot", group = CreaturePartGroup.Feet, cost = 0, color = C("#6f9f86"), starter = true, mount = CreaturePartDef.Mount.Foot,
                description = "A soft, round foot." },
            new CreaturePartDef { id = "foot_hoof", name = "Hoof foot", group = CreaturePartGroup.Feet, cost = 15, color = C("#4a3a2e"), speed = 1.2f, mount = CreaturePartDef.Mount.Foot,
                description = "A hard hoof. Runs faster." },
            new CreaturePartDef { id = "foot_spring", name = "Spring foot", group = CreaturePartGroup.Feet, cost = 15, color = C("#7a8cf0"), jump = 2.2f, fromFish = "burstfin", mount = CreaturePartDef.Mount.Foot,
                description = "A springy, padded foot. Jumps much higher (Space)." },
            new CreaturePartDef { id = "foot_claw", name = "Claw foot", group = CreaturePartGroup.Feet, cost = 15, color = C("#f2ede0"), claw = 0.9f, starter = true, mount = CreaturePartDef.Mount.Foot,
                description = "A foot with sharp claws. Claw attack (left click)." },

            // Arms.
            new CreaturePartDef { id = "arms", name = "Grabby arms", group = CreaturePartGroup.Arms, cost = 15, color = C("#8fc7a8"), grab = true, starter = true, mount = CreaturePartDef.Mount.Side,
                description = "A pair of arms with little hands. Next to a fruit tree, left click picks a fruit and eats it. Drag their dots to make them longer or bend them." },

            // Attack.
            new CreaturePartDef { id = "horn", name = "Horn", group = CreaturePartGroup.Attack, cost = 20, color = C("#efe6cf"), charge = 1.2f, mount = CreaturePartDef.Mount.Top,
                description = "A strong horn. Sprint into a creature to charge it." },
            new CreaturePartDef { id = "backspikes", name = "Back spikes", group = CreaturePartGroup.Attack, cost = 15, color = C("#f2ede0"), spikes = 1f, fromFish = "spines", mount = CreaturePartDef.Mount.Top,
                description = "A row of sharp spikes. Whoever bites you gets hurt." },
            new CreaturePartDef { id = "tailclub", name = "Tail club", group = CreaturePartGroup.Attack, cost = 20, color = C("#9c8a74"), club = 1.1f, mount = CreaturePartDef.Mount.Tail,
                description = "A heavy knob on the end of your tail. Swing it at creatures behind you." },

            // Social.
            new CreaturePartDef { id = "crest", name = "Crest", group = CreaturePartGroup.Social, cost = 15, color = C("#e8594f"), pose = 1f, fromFish = "backfin", starter = true, mount = CreaturePartDef.Mount.Top,
                description = "A tall, bright crest on your head or back. Better at Pose." },
            new CreaturePartDef { id = "frill", name = "Frill", group = CreaturePartGroup.Social, cost = 15, color = C("#f0a540"), pose = 0.8f, mount = CreaturePartDef.Mount.Side,
                description = "A fan of skin that flares out on each side. Better at Pose." },
            new CreaturePartDef { id = "plume", name = "Tail plume", group = CreaturePartGroup.Social, cost = 15, color = C("#b07af0"), dance = 1f, mount = CreaturePartDef.Mount.Tail,
                description = "Long, swishy feathers on your tail. Better at Dance." },

            // Wings.
            new CreaturePartDef { id = "wings_small", name = "Small wings", group = CreaturePartGroup.Wings, cost = 20, color = C("#9be3e0"), glide = 1f, starter = true, mount = CreaturePartDef.Mount.Side,
                description = "Little wings. Hold Space in the air to glide down slowly." },
            new CreaturePartDef { id = "wings_big", name = "Big wings", group = CreaturePartGroup.Wings, cost = 30, color = C("#7fb0e8"), glide = 1.6f, flap = 1f, mount = CreaturePartDef.Mount.Side,
                description = "Broad wings. Glide much farther, and flap once upward in the air." },

            // Defence and looks.
            new CreaturePartDef { id = "stink", name = "Stink gland", group = CreaturePartGroup.Defence, cost = 20, color = C("#8aa040"), stink = 1f, fromFish = "inksack", mount = CreaturePartDef.Mount.Side,
                description = "Press Q to puff a stinky cloud. Creatures chasing you lose track of you for a few seconds." },
            new CreaturePartDef { id = "bulb_land", name = "Glow bulb", group = CreaturePartGroup.Decoration, cost = 15, color = C("#ffd34d"), fromFish = "bulb", mount = CreaturePartDef.Mount.Top,
                description = "A softly glowing lure on a stalk. Just for looks." },
            new CreaturePartDef { id = "nose_button", name = "Button nose", group = CreaturePartGroup.Decoration, cost = 5, color = C("#d8545c"), starter = true, mount = CreaturePartDef.Mount.Top,
                description = "A shiny round nose. Just for looks." },
            new CreaturePartDef { id = "nose_snuffle", name = "Snuffle nose", group = CreaturePartGroup.Decoration, cost = 5, color = C("#5a3f4a"), starter = true, mount = CreaturePartDef.Mount.Top,
                description = "A broad, soft nose for sniffing about. Just for looks." },
            new CreaturePartDef { id = "nostrils", name = "Nostrils", group = CreaturePartGroup.Decoration, cost = 5, color = C("#7a5a64"), starter = true, mount = CreaturePartDef.Mount.Top,
                description = "Two little nose holes. Just for looks." },
        };

        /// (Asked for every part of everybody in every frame, so it doesn't look through the list.)
        public static CreaturePartDef Get(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
        static readonly Dictionary<string, CreaturePartDef> byId = All.ToDictionary(p => p.id);
        public static CreaturePartDef FromFishPart(string fishId) => All.Find(p => p.fromFish == fishId && p.group != CreaturePartGroup.Feet);
        /// The parts free from the start of the stage.
        public static IEnumerable<CreaturePartDef> Starters => All.FindAll(p => p.starter);
    }
}
