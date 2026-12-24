using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// One clear thing to do at a time, under the brain bar: what, how far along it is, and how far away and which way it is, with a
    /// golden marker over the place. They only show the way to what the island has to offer: anything else grows the brain as well.
    /// While something is happening (see LandEvents) that is what it shows.
    public class LandGoals
    {
        public enum Goal { Eat, Explore, Meet, Win, Dig, Change, Pack, Nest, Places, Giant, Grow }

        /// How many bites the first one asks for, what a goal is worth, and how long "Done!" stays.
        public const int ToEat = 3, Prize = 10;
        public const float Cheer = 2.4f, Look = 0.25f;
        /// The marker goes away when the creature is this near.
        public const float MarkerNear = 5f;

        readonly CreatureStageGame game;
        public Goal At { get; private set; }
        /// How many of the things it counts (bites; and whether the creature was changed).
        public int count;
        public string Text { get; private set; } = "";
        public Vector3? Where { get; private set; }
        public bool Cheering => cheer > 0f;
        /// The place in the world, in words ("42 m, to your left").
        public string Way { get; private set; } = "";
        public readonly Transform marker;
        string place;
        int had;
        float cheer, look, clock;

        public LandGoals(CreatureStageGame g)
        {
            game = g;
            marker = Marker(g.island.transform);
        }

        /// The golden marker that hangs over a place (the war stage has it too).
        public static Transform Marker(Transform parent)
        {
            var marker = new GameObject("goal marker").transform;
            marker.SetParent(parent, false);
            marker.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshKit.Cached("nestMarker", b =>
            {
                MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(90f, 0f, 0f), Vector3.one), 4, 0.35f, 0.6f);
                MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(-90f, 0f, 0f), Vector3.one), 4, 0.35f, 0.3f);
            });
            var r = marker.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.part;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CellAssets.Tint(r, LandMating.Gold);
            marker.gameObject.SetActive(false);
            return marker;
        }

        /// Starts at this goal, with so much of it done (from a save); what is done already is passed over.
        public void Begin(int at = 0, int much = 0)
        {
            Take((Goal)Mathf.Clamp(at, 0, (int)Goal.Grow));
            count = Mathf.Max(0, much);
            // (A game saved before there were goals: that creature has eaten before.)
            if (At == Goal.Eat && game.xp >= Brain.PerSegment) count = ToEat;
            Pass();
        }

        void Take(Goal g)
        {
            At = g;
            count = 0;
            had = game.found.Count;
            place = null;
            look = 0f;
        }

        /// Goes on past everything that is done already.
        void Pass() { while (At != Goal.Grow && Done) Take(At + 1); }

        public void Ate() { if (At == Goal.Eat && !Cheering) count++; }
        public void Changed() { if (At == Goal.Change && !Cheering) count++; }

        // ---------- What each one asks for ----------

        static bool IsFriend(WildCreature w) => w.friend && !w.gone;
        int PlacesFound => game.island.places.Count(p => game.found.Contains(p.name));

        /// How much of a nest is won: all friends, or all beaten once.
        static float Won(Nest n) => n.members.Count == 0 ? 0f : Mathf.Max(n.members.Count(m => m.friend), n.members.Count(m => m.beatenOnce)) / (float)n.members.Count;
        Nest Best()
        {
            Nest best = null;
            var p = game.player.transform.position;
            float score = float.MinValue;
            foreach (var n in game.wild.nests)
            {
                if (n.beaten || n.befriended) continue;
                float s = Won(n) * 1000f - (n.at - p).magnitude;
                if (s > score) { score = s; best = n; }
            }
            return best;
        }

        public bool Done
        {
            get
            {
                var nests = game.wild.nests;
                switch (At)
                {
                    case Goal.Eat: return count >= ToEat || !(game.player.stats.CanEatMeat || game.player.stats.CanEatPlants);
                    case Goal.Explore: return game.found.Count > had && had > 0 || PlacesFound >= game.island.places.Count;
                    case Goal.Meet: return nests.Count == 0 || nests.Exists(n => n.met);
                    case Goal.Win: return game.wild.all.Exists(w => w.friend || w.beatenOnce);
                    case Goal.Dig: return game.bones.piles.Count == 0 || game.bones.piles.Exists(b => b.dug);
                    case Goal.Change: return count > 0;
                    // (Nobody to ask? Then it isn't asked.)
                    case Goal.Pack: return game.wild.pack.Count > 0 || !game.wild.all.Exists(IsFriend);
                    case Goal.Nest: return nests.Count == 0 || nests.Exists(n => n.beaten || n.befriended);
                    case Goal.Places: return PlacesFound >= game.island.places.Count;
                    case Goal.Giant: return game.wild.giants.Count == 0 || game.wild.giants.Exists(g => g.beatenOnce);
                    default: return false;
                }
            }
        }

        string Words()
        {
            switch (At)
            {
                case Goal.Eat: return (game.player.stats.CanEatPlants ? "Eat 3 fruits or berries" : "Hunt, and eat 3 bites of meat") + "  (" + Mathf.Min(count, ToEat) + " of " + ToEat + ")";
                case Goal.Explore: return "Find " + (place ?? "a new place");
                case Goal.Meet: return "Meet a neighbour: walk up to a nest";
                case Goal.Win: return "Make a friend, or win a fight";
                case Goal.Dig: return "Dig up some old bones";
                case Goal.Change: return "Go home and change your creature";
                case Goal.Pack: return "Take a friend along with you";
                case Goal.Nest:
                    var n = Best();
                    return "Befriend or beat a whole nest" + (n != null ? "  (" + Mathf.RoundToInt(Won(n) * n.members.Count) + " of " + n.members.Count + ")" : "");
                case Goal.Places: return "Find every place  (" + PlacesFound + " of " + game.island.places.Count + ")";
                case Goal.Giant: return "Beat a giant";
                default: return "Fill your brain: " + (Brain.Total - game.xp) + " XP to go";
            }
        }

        /// Everything that would do.
        IEnumerable<Vector3> Spots()
        {
            var wild = game.wild;
            switch (At)
            {
                case Goal.Eat:
                    var s = game.player.stats;
                    foreach (var f in game.food.items) if (f.Active && f.Landed && (f.kind == LandFoodKind.Meat ? s.CanEatMeat : s.CanEatPlants)) yield return f.at;
                    if (s.CanEatPlants)
                    {
                        foreach (var b in game.food.bushes) if (b.left > 0) yield return b.at;
                        foreach (var t in game.food.trees) if (t.ripe) yield return new Vector3(t.o.at.x, t.o.foot, t.o.at.y);
                        yield break;
                    }
                    foreach (var w in wild.all) if (!w.gone && !w.Giant && !w.friend && !w.EatenUp && w.entry.kind != Spork.Creature.CreatureKind.Fierce) yield return w.Position;
                    break;
                case Goal.Explore:
                case Goal.Places:
                    foreach (var (name, at, _) in game.island.places) if (!game.found.Contains(name)) yield return at;
                    break;
                case Goal.Meet: foreach (var n in wild.nests) if (!n.met) yield return n.at; break;
                case Goal.Win: foreach (var n in wild.nests) if (!n.beaten) yield return n.at; break;
                case Goal.Dig: foreach (var b in game.bones.piles) if (!b.dug) yield return b.at; break;
                case Goal.Change: yield return LandMating.NestAt; break;
                case Goal.Pack: foreach (var w in wild.all) if (IsFriend(w) && !w.inPack && w.Awake) yield return w.Position; break;
                case Goal.Nest: var best = Best(); if (best != null) yield return best.at; break;
                case Goal.Giant: foreach (var g in wild.giants) if (!g.gone) yield return g.Position; break;
                default:
                    bool any = false;
                    foreach (var n in wild.nests) if (!n.met && !n.beaten) { any = true; yield return n.at; }
                    if (!any) foreach (var n in wild.nests) if (!n.beaten && !n.befriended) yield return n.at;
                    break;
            }
        }

        /// The nearest one (it doesn't jump to another that is hardly nearer).
        Vector3? Nearest()
        {
            var p = game.player.transform.position;
            Vector3? best = null;
            float least = float.MaxValue;
            foreach (var at in Spots())
            {
                float d = (at - p).magnitude;
                if (Where.HasValue && (at - Where.Value).sqrMagnitude < 4f) d *= 0.75f;
                if (d < least) { least = d; best = at; }
            }
            return best;
        }

        // ---------- Every moment ----------

        /// How far and which way, in words.
        public static string Tell(Vector3 from, Vector3 to, Vector3 ahead)
        {
            var d = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float far = d.magnitude;
            if (far < 4f) return "right here";
            float turn = Vector3.SignedAngle(new Vector3(ahead.x, 0f, ahead.z), d, Vector3.up);
            string way = Mathf.Abs(turn) < 32f ? "straight ahead" : Mathf.Abs(turn) > 140f ? "behind you" : turn < 0f ? "to your left" : "to your right";
            return (far < 20f ? Mathf.RoundToInt(far) : Mathf.RoundToInt(far / 5f) * 5) + " m, " + way;
        }

        public void Step(float dt)
        {
            clock += dt;
            var events = game.events;
            string other = events != null ? events.Goal : null;
            if (cheer > 0f)
            {
                cheer -= dt;
                if (cheer <= 0f) { Take(At + 1); Pass(); }
            }
            else if (At != Goal.Grow && Done)
            {
                Text = Words();
                cheer = Cheer;
                game.GetDna(Prize, "goal done");
                game.sounds.Friend();
            }
            look -= dt;
            if (look <= 0f && !Cheering)
            {
                look = Look;
                if (At == Goal.Explore && (place == null || game.found.Contains(place)))
                {
                    var at = Nearest();
                    place = at.HasValue ? game.island.places.First(o => (o.at - at.Value).sqrMagnitude < 0.01f).name : null;
                }
                Where = At == Goal.Explore && place != null ? game.island.places.First(o => o.name == place).at : Nearest();
                Text = Words();
            }
            var to = other != null ? events.Where : Cheering ? null : Where;
            var p = game.player.transform.position;
            Way = to.HasValue ? Tell(p, to.Value, game.cam.Flat) : "";
            bool danger = other != null && events.Danger;
            game.hud.SetGoal(other ?? Text, other == null && Cheering ? "Done!  +" + Prize + " DNA" : Way, danger, other == null && Cheering);
            Mark(to, p);
        }

        void Mark(Vector3? to, Vector3 p)
        {
            bool on = to.HasValue && new Vector2(to.Value.x - p.x, to.Value.z - p.z).magnitude > MarkerNear
                // (Its own nest has a marker already.)
                && (new Vector2(to.Value.x, to.Value.z) - Island.NestSpot).magnitude > 3f;
            if (marker.gameObject.activeSelf != on) marker.gameObject.SetActive(on);
            if (!on) return;
            Hover(marker, to.Value, game.cam.Cam.transform.position, clock);
        }

        /// Over that place, seen from there: from far off it is bigger and higher up, over the trees.
        public static void Hover(Transform marker, Vector3 to, Vector3 eye, float clock)
        {
            float far = Vector3.Distance(eye, to), size = Mathf.Clamp(far * 0.034f, 0.9f, 5f);
            marker.position = to + Vector3.up * (2.4f + size * 1.3f + Mathf.Clamp(far * 0.05f, 0f, 5f) + Mathf.Sin(clock * 2f) * 0.18f * size);
            marker.localScale = Vector3.one * size;
            marker.rotation = Quaternion.Euler(0f, clock * 60f, 0f);
        }

        public void Hide() => marker.gameObject.SetActive(false);
    }
}
