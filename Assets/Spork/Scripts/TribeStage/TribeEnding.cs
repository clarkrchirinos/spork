using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.TribeStage
{
    /// How the tribe stage ends, once it is settled how things are with all four tribes. All of them friends: the great gathering,
    /// a dance of all the tribes round one huge fire. None of them: the victory march, with torches and drums up to the hilltop. A
    /// mix: the long night, a dance with the friends while your guards on the hill watch the villages whose fires are out. Then the
    /// camera rises until the whole island is in view, and a card says what comes next.
    /// Everybody is moved like a puppet here, and is back where they were when the card shows, so the game can go on from it.
    public class TribeEnding : MonoBehaviour
    {
        public enum Kind { Gathering, March, LongNight }
        public enum Phase { None, FadeIn, Scene, Rise, Card, FadeOut }

        /// The island has been calm for this long, with every tribe settled, before it begins.
        public const float Pause = 12f;
        public const float FadeTime = 0.9f, CutTime = 0.5f, RiseTime = 10f, MarchPace = 3.4f;
        /// The rings of dancers.
        public const float FirstRing = 4.8f, RingGap = 2.7f;
        public const string Words = "Your tribe fills the whole island.\nThe war stage comes next.";

        public Phase phase;
        public Kind kind;
        /// Which picture of the scene this is, and how long it has been going.
        public int shot;
        public float clock;
        public bool Active => phase != Phase.None;
        public bool CardShowing => phase == Phase.Card;
        /// It has been seen (saved).
        public bool seen;
        /// The dance is going on, and its song.
        public bool Dancing { get; private set; }
        public float Beat => danced * FireParty.Tempo;

        public Canvas canvas;
        public Image fade;
        public HoldToSkip skip;
        public RectTransform card;
        public Text title, words;
        public Button warButton, menuButton, goOnButton;

        /// Where the huge fire is (gathering and long night: your own village's fire, burning high), and the hilltop.
        public Vector3 fire, top;
        public bool HasFire => kind != Kind.March;
        /// Where the big light is now.
        public Vector3 LightAt { get; private set; }
        /// How far off the camera is from what it looks at.
        public float Far { get; private set; } = 40f;
        /// The way of the march, a point every meter.
        public readonly List<Vector3> way = new List<Vector3>();

        /// Somebody in the scene.
        public class Actor
        {
            public Member m;
            /// Its ring round the fire and its place in it (degrees); or its place on the hill.
            public int ring = -1;
            public float angle;
            /// Its ring goes round the fire (no hut is in the way).
            public bool goes;
            public Vector3 spot;
            public bool onHill, marches;
            public int place;
            internal Transform torch, flames, drum;
            internal Transform[] sticks;
            internal Vector3 look;
        }
        public readonly List<Actor> actors = new List<Actor>();

        class Torch { public Vector3 at; public Transform flames; public float lit; }
        readonly List<Torch> torches = new List<Torch>();
        public int Torches => torches.Count;
        public int TorchesLit => torches.Count(t => t.flames.gameObject.activeSelf);

        struct Was { public Member m; public Vector3 at; public Quaternion turn; public bool on, carried; public int move, dance; public float moveTime, walk; }
        readonly List<Was> before = new List<Was>();
        readonly List<Village> dark = new List<Village>();
        TribeStageGame game;
        Transform scenery, bigFlames;
        /// How many things in the scene are like this (for checks).
        public int Count(System.Func<Transform, bool> like) => GetComponentsInChildren<Transform>().Concat(actors.SelectMany(a => a.m.GetComponentsInChildren<Transform>())).Count(like);
        Firelight glow;
        float all, danced, wait, farClip, timeBefore, marched;
        Vector3 from, look;
        Vector3 riseFrom, riseLook;
        bool trial, staged;

        public void Init(TribeStageGame g)
        {
            game = g;
            var host = new GameObject("Tribe ending screen");
            host.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(canvas.transform, "Fade", Color.clear, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            skip = new HoldToSkip(canvas.transform);
            var panel = UiKit.Box(canvas.transform, "Card", UiKit.Panel, UiKit.Round);
            // (On the left, so that nothing of the island is behind it.)
            card = panel.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, -240f), new Vector2(496f, 240f));
            title = UiKit.Label(card, "", 36, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -96f), new Vector2(-14f, -24f));
            words = UiKit.Label(card, Words, 24, UiKit.Ink, TextAnchor.MiddleCenter);
            words.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -200f), new Vector2(-14f, -100f));
            warButton = UiKit.Btn(card, "war stage", "Go to the war stage", 24, UiKit.Accent, UiKit.AccentInk, ToWar);
            ((RectTransform)warButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 182f), new Vector2(190f, 248f));
            menuButton = UiKit.Btn(card, "main menu", "Main menu", 24, UiKit.ButtonBg, UiKit.Ink, ToMenu);
            ((RectTransform)menuButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 104f), new Vector2(190f, 170f));
            goOnButton = UiKit.Btn(card, "keep playing", "Keep playing", 24, UiKit.ButtonBg, UiKit.Ink, GoOn);
            ((RectTransform)goOnButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 26f), new Vector2(190f, 92f));
            foreach (var b in new[] { warButton, menuButton, goOnButton }) b.navigation = new Navigation { mode = Navigation.Mode.None };
            card.gameObject.SetActive(false);
            canvas.enabled = false;
        }

        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, k);
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        static Vector3 Ground(Vector3 p) => new Vector3(p.x, Island.Height(p.x, p.z), p.z);
        static Vector3 Around(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad));

        public static string TitleOf(Kind k) => k == Kind.Gathering ? "The great gathering" : k == Kind.March ? "The victory march" : "The long night";

        /// Which ending it is, by how the tribes were settled.
        public static Kind KindOf(List<StrangerTribe> tribes)
        {
            int friends = tribes.Count(t => t.Standing == Standing.Friend);
            return friends == tribes.Count ? Kind.Gathering : friends == 0 ? Kind.March : Kind.LongNight;
        }

        // ---------- When it begins ----------

        /// Every tribe is settled, and nothing is going on that shouldn't be broken off.
        bool Ready()
        {
            var tribes = game.strangers.tribes;
            return !seen && tribes.Count > 0 && tribes.All(t => t.Settled) && !tribes.Exists(t => t.Standing == Standing.Left && t.village != null)
                && game.strangers.Feasting == null && !game.fights.Danger && !game.wild.GiantAtYou && !game.party.On && game.home.Chief is Member chief && !chief.Beaten;
        }

        /// While playing: is it time?
        public void Watch(float dt)
        {
            if (Active) return;
            if (!Ready()) { wait = 0f; return; }
            if (wait <= 0f)
            {
                var k = KindOf(game.strangers.tribes);
                game.hud.Event(k == Kind.Gathering ? "All the tribes are your friends! They are coming together for a great gathering." : k == Kind.March ? "Nobody on the island stands against you any more. Your tribe gets ready for a victory march!" : "The whole island is settled. A long night begins.", Pause);
            }
            wait += dt;
            // (Not while you are in the middle of placing or reading something.)
            if (wait >= Pause && !game.buildings.placing.HasValue) Begin(KindOf(game.strangers.tribes));
        }

        /// test: only to look at (what it was before isn't saved).
        public void Begin(Kind k, bool test = false)
        {
            if (Active || game.mode != TribeStageGame.Mode.Playing) return;
            // (Closing the game during the scene comes back to here.)
            if (!test && AutoSave.On) game.Save();
            trial = test;
            kind = k;
            game.party.Stop();
            game.orders.Drop();
            game.orders.LetGo();
            game.buildings.Cancel();
            game.hud.strangers.Close();
            game.hud.menu.Close();
            game.hud.Canvas.enabled = false;
            game.mode = TribeStageGame.Mode.Ending;
            timeBefore = game.day.time;
            farClip = game.view.Cam.farClipPlane;
            canvas.enabled = true;
            card.gameObject.SetActive(false);
            skip.Reset();
            all = danced = marched = 0f;
            shot = 0;
            staged = false;
            Next(Phase.FadeIn);
        }

        void Next(Phase p) { phase = p; clock = 0f; }

        // ---------- Setting the scene ----------

        void Stage()
        {
            staged = true;
            scenery = new GameObject("ending scenery").transform;
            scenery.SetParent(transform, false);
            glow = new Firelight(scenery);
            foreach (var m in game.everyone)
                before.Add(new Was { m = m, at = m.transform.position, turn = m.transform.rotation, on = m.gameObject.activeSelf, move = m.body.move, moveTime = m.body.moveTime, dance = m.body.dance, carried = m.body.carried, walk = m.body.walk });
            // (The wild ones are left out of it.)
            foreach (var m in game.everyone) if (m.Wild || m.village.wild != null) m.gameObject.SetActive(false);
            foreach (var t in game.strangers.tribes)
            {
                if (t.Standing == Standing.Friend || t.village == null) continue;
                dark.Add(t.village);
                t.village.burning = 0f;
                t.village.Flicker(0f);
            }
            seaSize = game.island.sea.localScale;

            top = Level(Hilltop(), kind == Kind.LongNight);
            if (HasFire)
            {
                fire = Ground(game.home.at);
                game.home.burning = 0f;
                game.home.Flicker(0f);
                BigFire();
            }
            if (kind == Kind.Gathering) StageGathering();
            else if (kind == Kind.March) StageMarch();
            else StageNight();
        }

        Vector3 Hilltop()
        {
            foreach (var (name, at, _) in game.island.places) if (name == "the hilltop") return Ground(at);
            return game.home.at;
        }

        /// From so far up the sea would have an edge, so it grows this much bigger while the camera rises.
        const float SeaMore = 4f;
        Vector3 seaSize;

        /// The most level place near the hilltop, still high up. watch: from where a village without a fire can be seen.
        Vector3 Level(Vector3 hill, bool watch)
        {
            var best = hill;
            float least = float.MaxValue;
            for (float x = -46f; x <= 46f; x += 2f)
                for (float z = -46f; z <= 46f; z += 2f)
                {
                    var p = Ground(hill + new Vector3(x, 0f, z));
                    if (Island.Depth(p.x, p.z) > -1f || !game.finder.Snap(p, 2f, out _)) continue;
                    float low = p.y, high = p.y;
                    foreach (float r in watch ? new[] { 2f, 4f } : new[] { 2.5f, 5f, 7f })
                        for (int i = 0; i < 8; i++)
                        {
                            var q = Ground(p + Around(i * 45f) * r);
                            low = Mathf.Min(low, q.y);
                            high = Mathf.Max(high, q.y);
                            if (game.island.InObstacle(q, 0.5f, out _)) high += 0.3f;
                        }
                    float bad = (high - low) * (watch ? 2f : 3f) + (hill.y - p.y) * (watch ? 0.3f : 0.8f) + Flat(p, hill) * 0.05f;
                    if (watch) bad += game.strangers.tribes.Where(t => t.Standing != Standing.Friend).Min(t => Hidden(p, t) + Uneven(p, t.at));
                    if (bad < least) (least, best) = (bad, p);
                }
            return best;
        }

        /// The guards are seen from this far behind and above them.
        const float GuardsFar = 8f, GuardsHigh = 6f;

        /// How badly this village is seen from here, over the ground between (and how far off it is).
        float Hidden(Vector3 from, StrangerTribe t)
        {
            Vector3 b = t.at + Vector3.up * 1.5f, a = from - Vector3.ProjectOnPlane(b - from, Vector3.up).normalized * GuardsFar + Vector3.up * GuardsHigh;
            float hidden = 0f;
            for (float k = 0f; k < 0.95f; k += 0.02f)
            {
                var p = Vector3.Lerp(a, b, k);
                if (Island.Height(p.x, p.z) > p.y - 0.8f) hidden += 14f;
                else if (game.island.InObstacle(p, 1f, out _)) hidden += 4f;
            }
            // (And no tree close by, where the picture is taken from.)
            var to = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized;
            for (float f = -11f; f <= 8f; f += 2f)
                if (game.island.InObstacle(from + to * f, 4.5f, out _)) hidden += 3f;
            return hidden + Flat(from, t.at) * 0.08f + (t.village == null ? 20f : 0f);
        }

        /// Where guard number i stands: left and right in turn, so that the village is seen between them.
        static Vector3 GuardAt(Vector3 at, Vector3 village, int i)
        {
            var to = Vector3.ProjectOnPlane(village - at, Vector3.up).normalized;
            return Ground(at + to * (1f - 0.4f * (i / 2)) + Vector3.Cross(Vector3.up, to) * ((i % 2 == 0 ? 1f : -1f) * (1.7f + i / 2 * 2.1f)));
        }

        /// How badly the four guards would stand here: not all as high, on a slope, or hidden from behind by a bump.
        float Uneven(Vector3 at, Vector3 village)
        {
            float low = at.y, high = at.y, steep = 0f;
            for (int i = 0; i < 4; i++)
            {
                var p = GuardAt(at, village, i);
                low = Mathf.Min(low, p.y);
                high = Mathf.Max(high, p.y);
                steep += Mathf.Max(0f, 0.95f - Island.Normal(p.x, p.z).y) * 120f;
            }
            return (high - low) * 12f + steep;
        }

        /// Places for this many round the top, on the level ground, the nearest first.
        List<Vector3> Spots(int many)
        {
            var found = new List<Vector3> { top };
            // (Not down a slope, unless there isn't room enough up here.)
            for (float steep = 0.94f; found.Count < many && steep > 0.5f; steep -= 0.08f)
                for (float r = 2f; r < 11f && found.Count < many; r += 0.7f)
                    for (int i = 0; i < 16 && found.Count < many; i++)
                    {
                        var p = Ground(top + Around(i * 22.5f + r * 40f) * r);
                        if (Island.Normal(p.x, p.z).y < steep || Mathf.Abs(p.y - top.y) > 3f || game.island.InObstacle(p + Vector3.up * 0.1f, 0.5f, out _) || found.Exists(f => Flat(f, p) < 2.3f)) continue;
                        found.Add(p);
                    }
            while (found.Count < many) found.Add(Ground(top + Around(found.Count * 137.5f) * 6f));
            return found;
        }

        void Piece(Transform on, string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(on, name, MeshKit.Cached("ending " + on.name + " " + name, build), CellAssets.part, c);

        /// A tower of logs in a ring of stones, burning high.
        void BigFire()
        {
            var root = new GameObject("huge fire").transform;
            root.SetParent(scenery, false);
            root.position = fire;
            Piece(root, "stones", Island.RockColor, b =>
            {
                for (int i = 0; i < 18; i++) { float a = i * 20f; MeshKit.Sphere(b, MeshKit.TRS(Around(a) * 2.7f + Vector3.up * 0.15f, new Vector3(i * 13f, i * 50f, 0f), new Vector3(0.55f, 0.42f, 0.45f) * (1f + 0.2f * Mathf.Sin(i * 2.3f))), 9, 6, 0.16f, i + 1); }
            });
            Piece(root, "ashes", new Color(0.17f, 0.14f, 0.16f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(2.5f, 0.2f, 2.5f)), 16, 6, 0.08f, 5));
            Piece(root, "logs", Island.Bark, b => { for (int i = 0; i < 9; i++) StrangerHuts.Stick(b, Around(i * 40f) * 2f, Around(i * 40f + 25f) * 0.35f + Vector3.up * (2.9f + 0.4f * (i % 3)), 0.24f, 0.17f); });
            Piece(root, "burnt ends", new Color(0.11f, 0.08f, 0.09f), b => { for (int i = 0; i < 9; i++) { Vector3 p = Around(i * 40f) * 2f, q = Around(i * 40f + 25f) * 0.35f + Vector3.up * (2.9f + 0.4f * (i % 3)); StrangerHuts.Stick(b, Vector3.Lerp(p, q, 0.6f), Vector3.LerpUnclamped(p, q, 1.02f), 0.205f, 0.18f); } });
            bigFlames = new GameObject("flames").transform;
            bigFlames.SetParent(root, false);
            for (int i = 0; i < 4; i++)
            {
                var f = Firelight.Flames(bigFlames);
                f.localPosition = i == 0 ? new Vector3(0f, 0.7f, 0f) : Around(i * 120f) * 0.95f + Vector3.up * 0.25f;
            }
        }

        const float PoleTall = 1.75f;

        /// A torch in the ground, lit from this moment on (seconds since the scene began).
        void Plant(Vector3 at, float lit)
        {
            at = Ground(at);
            if (Island.Depth(at.x, at.z) > 0.2f || game.island.InObstacle(at, 0.5f, out _) || game.home.buildings.Exists(b => Flat(b.at, at) < Buildings.Of(b.kind).radius + 0.4f)) return;
            var t = new GameObject("torch").transform;
            t.SetParent(scenery, false);
            t.position = at;
            Piece(t, "pole", Island.Bark, b => MeshKit.Cone(b, MeshKit.TRS(Vector3.down * 0.3f, new Vector3(-90f, 0f, 0f), Vector3.one), 7, 0.07f, PoleTall + 0.3f, 0.09f));
            var f = Firelight.Flames(t);
            f.localPosition = Vector3.up * PoleTall;
            f.gameObject.SetActive(false);
            torches.Add(new Torch { at = at, flames = f, lit = lit });
        }

        /// The way from one place to another on foot, with rounded corners, a point every meter. (Straight, if there is none.)
        List<Vector3> WayTo(Vector3 a, Vector3 b)
        {
            var line = new List<Vector3> { a };
            var found = new List<Vector3>();
            if (game.finder.Snap(a, 8f, out var p) && game.finder.Snap(b, 8f, out var q) && game.finder.Find(p, q, found)) line.AddRange(found);
            line.Add(b);
            for (int k = 0; k < 2; k++)
            {
                var round = new List<Vector3> { line[0] };
                for (int i = 0; i + 1 < line.Count; i++)
                {
                    float cut = Mathf.Min(0.25f, 3f / Mathf.Max(0.01f, Flat(line[i], line[i + 1])));
                    round.Add(Vector3.Lerp(line[i], line[i + 1], cut));
                    round.Add(Vector3.Lerp(line[i], line[i + 1], 1f - cut));
                }
                round.Add(line[line.Count - 1]);
                line = round;
            }
            var points = new List<Vector3>();
            float left = 0f;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                float far = Flat(line[i], line[i + 1]);
                for (; left < far; left += 1f) points.Add(Ground(Vector3.Lerp(line[i], line[i + 1], left / far)));
                left -= far;
            }
            points.Add(Ground(line[line.Count - 1]));
            // (Room for two abreast past trees, rocks and huts. The ends stay where they are.)
            for (int k = 0; k < 4; k++)
            {
                for (int i = 1; i + 1 < points.Count; i++)
                {
                    var at = k > 0 && k < 3 ? (points[i - 1] + points[i] * 2f + points[i + 1]) * 0.25f : points[i];
                    points[i] = Aside(at);
                }
            }
            return points;
        }

        /// This place, or if a tree, a rock or a hut is there, just beside that.
        Vector3 Aside(Vector3 at)
        {
            foreach (var o in game.island.obstacles)
            {
                var d = new Vector2(at.x, at.z) - o.at;
                float need = o.radius + 1.7f, off = d.magnitude;
                if (off >= need || at.y > o.top) continue;
                d = off > 0.05f ? d / off : Vector2.right;
                (at.x, at.z) = (o.at.x + d.x * need, o.at.y + d.y * need);
            }
            return Ground(at);
        }

        static bool Can(Member m) => m.state != Member.State.Dead && !m.Gone && !m.aboard;

        /// Everybody of these, the chiefs first, then one of each tribe in turn.
        static List<Member> Mixed(IEnumerable<Village> of)
        {
            var groups = of.Where(v => v != null).Select(v => v.members.Where(Can).ToList()).ToList();
            var line = groups.SelectMany(g => g.Where(m => m.chief)).ToList();
            for (int i = 0; groups.Exists(g => g.Count > i); i++) foreach (var g in groups) if (i < g.Count && !g[i].chief) line.Add(g[i]);
            return line;
        }

        /// They stand in rings round the huge fire, the chiefs in the middle one.
        void Rings(List<Member> who)
        {
            int next = 0;
            for (int ring = 0; next < who.Count && ring < 10; ring++)
            {
                float r = FirstRing + ring * RingGap;
                bool goes = true;
                for (float a = 0f; a < 360f; a += 5f) goes &= RoomAt(Ground(fire + Around(a) * r), 0.35f);
                int room = Mathf.FloorToInt(2f * Mathf.PI * r / 2.7f), here = goes ? Mathf.Min(room, who.Count - next) : room;
                // (Where huts stand in the way, the others dance on the spot between them.)
                for (int i = 0; i < here && next < who.Count; i++)
                {
                    float angle = i * 360f / here;
                    if (!goes && !RoomAt(Ground(fire + Around(angle) * r))) continue;
                    actors.Add(new Actor { m = who[next], ring = ring, angle = angle, goes = goes, place = next++ });
                }
            }
        }

        /// Is there room for a dancer here, clear of huts, trees and water?
        bool RoomAt(Vector3 p, float room = 1f)
        {
            if (Island.Depth(p.x, p.z) > -0.05f || game.island.InObstacle(p + Vector3.up * 0.1f, room, out _)) return false;
            return !game.home.buildings.Exists(b => b.kind != BuildingKind.Bridge && Flat(b.at, p) < Buildings.Of(b.kind).radius + room);
        }

        static float RingOf(Actor a) => FirstRing + a.ring * RingGap;

        IEnumerable<StrangerTribe> Friends => game.strangers.tribes.Where(t => t.Standing == Standing.Friend && t.village != null);

        void StageGathering()
        {
            Rings(Mixed(new[] { game.home }.Concat(Friends.Select(t => t.village)).Append(game.pack)));
            Dancing = true;
        }

        void StageNight()
        {
            // The guards go up the hill (somebody else has to, if there are too few).
            var guards = game.home.members.Where(m => Can(m) && !m.chief && m.grown >= 1f).OrderByDescending(m => m.job == Job.Guard).ThenByDescending(m => m.job == Job.Hunter).ToList();
            int many = Mathf.Min(4, Mathf.Max(guards.Count(m => m.job == Job.Guard), (guards.Count + 1) / 2));
            guards = guards.Take(many).ToList();
            Rings(Mixed(new[] { game.home }.Concat(Friends.Select(t => t.village)).Append(game.pack)).Where(m => !guards.Contains(m)).ToList());
            // They look at the village without a fire that is seen best (or where it was).
            var over = game.strangers.tribes.Where(t => t.Standing != Standing.Friend).OrderBy(t => Hidden(top, t)).First().at;
            for (int i = 0; i < guards.Count; i++)
            {
                var a = new Actor { m = guards[i], onHill = true, place = i, look = over };
                a.spot = GuardAt(top, over, i);
                if (i == 0 || i == 3) GiveTorch(a);
                actors.Add(a);
            }
            watched = over;
            Dancing = true;
        }

        /// The dark village that is watched, or that the march goes by.
        public Vector3 watched;
        int[] shotStart;

        /// Out of the village, past a village whose fire is out, and up to the hilltop.
        void StageMarch()
        {
            way.Clear();
            var by = game.strangers.tribes.Where(t => t.village != null).OrderBy(t => Flat(t.at, game.home.at) + Flat(t.at, top)).FirstOrDefault();
            var first = way;
            var out_ = game.home.at + Vector3.ProjectOnPlane((by != null ? by.at : top) - game.home.at, Vector3.up).normalized * 4f;
            int passed;
            if (by != null)
            {
                // (Not through its fire: past it, on the side they come from.)
                var beside = Aside(by.at + Vector3.ProjectOnPlane(top - by.at + (game.home.at - by.at), Vector3.up).normalized * 7f);
                first.AddRange(WayTo(out_, beside));
                passed = way.Count;
                way.AddRange(WayTo(beside, top).Skip(1));
                watched = by.at;
            }
            else
            {
                way.AddRange(WayTo(out_, top));
                passed = way.Count / 2;
                watched = way[passed];
            }
            var line = game.home.members.Where(Can).OrderByDescending(m => m.chief).ThenByDescending(m => m.job == Job.Guard).ToList();
            if (game.pack != null) line.AddRange(game.pack.members.Where(Can));
            // The last bit, everybody goes to a place of their own round the top.
            int cut = Mathf.Min(way.Count - 2, 9);
            way.RemoveRange(way.Count - cut, cut);
            var spots = Spots(line.Count);
            for (int i = 0; i < line.Count; i++)
            {
                var a = new Actor { m = line[i], marches = true, place = i };
                a.spot = spots[i];
                a.look = a.spot + (i == 0 ? top - way[way.Count - 1] : a.spot - top);
                // A torch for every other one, a drum for some between them.
                if (line[i].village == game.home && line[i].grown >= 1f)
                {
                    if (i == 0 || i % 3 == 1) GiveTorch(a);
                    else if (i % 3 == 2) GiveDrum(a);
                }
                actors.Add(a);
            }
            int column = Mathf.CeilToInt(Column);
            shotStart = new[] { Mathf.Min(column + 2, way.Count - 1), Mathf.Clamp(passed + column / 2 - 12, 0, way.Count - 1), Mathf.Max(0, way.Count - 24) };
            // Torches all round the coast: they are lit one after the other while the camera rises.
            const int coast = 96;
            for (int i = 0; i < coast; i++)
            {
                float turn = i * 360f / coast;
                var d = Around(turn);
                float r = Island.CoastAt(d.x, d.z) - 3f;
                for (int k = 0; k < 30 && Island.Depth(d.x * r, d.z * r) > -0.4f; k++) r -= 1f;
                Plant(d * r, 0f);
                if (torches.Count > 0 && torches[torches.Count - 1].lit == 0f) torches[torches.Count - 1].lit = -1f - i / (float)coast;
            }
        }

        const float Gap = 2.1f;
        float Column => actors.Count > 0 ? actors.Count(a => a.marches) * 0.5f * Gap : 0f;

        void GiveTorch(Actor a)
        {
            a.torch = Firelight.Branch(scenery, out a.flames);
        }

        /// A drum on its back, with two sticks that beat it.
        void GiveDrum(Actor a)
        {
            var b = a.m.body;
            a.m.wear.Show(Job.None);
            var p = b.Surface(0.42f, 0f, out var up);
            a.drum = new GameObject("drum").transform;
            a.drum.SetParent(b.Torso, false);
            a.drum.localPosition = p;
            a.drum.localRotation = Quaternion.FromToRotation(Vector3.up, up);
            a.drum.localScale = Vector3.one * b.PartSize;
            Matrix4x4 Up(float y) => MeshKit.TRS(Vector3.up * y, new Vector3(-90f, 0f, 0f), Vector3.one);
            Piece(a.drum, "wood", Island.Bark, k => MeshKit.Cone(k, Up(-0.05f), 14, 0.24f, 0.42f, 0.3f));
            Piece(a.drum, "hide", new Color(0.95f, 0.86f, 0.7f), k => MeshKit.Cone(k, Up(0.36f), 14, 0.315f, 0.05f, 0.3f));
            Village.Piece(a.drum, "cloth", MeshKit.Cached("ending drum band", k => MeshKit.Cone(k, Up(0.12f), 14, 0.285f, 0.1f, 0.3f)), CellAssets.part, game.home.Colour);
            a.sticks = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var s = a.sticks[i] = new GameObject("stick").transform;
                s.SetParent(a.drum, false);
                s.localPosition = new Vector3(i == 0 ? -0.5f : 0.5f, 0.5f, 0f);
                float way = i == 0 ? 1f : -1f;
                Village.Piece(s, "stick", MeshKit.Cached("ending drum stick " + i, k =>
                {
                    StrangerHuts.Stick(k, Vector3.zero, new Vector3(0.42f * way, -0.02f, 0f), 0.022f, 0.022f);
                    MeshKit.Sphere(k, MeshKit.TRS(new Vector3(0.42f * way, -0.02f, 0f), Vector3.zero, Vector3.one * 0.055f), 8, 6);
                }), CellAssets.part, Island.Bark);
            }
        }

        // ---------- The scene ----------

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        static readonly float[][] ShotTimes = { new[] { 7f, 11f }, new[] { 7f, 7f, 13f }, new[] { 9f, 9f } };
        float ShotTime => ShotTimes[(int)kind][shot];
        int Shots => ShotTimes[(int)kind].Length;

        public void Step(float dt, bool held)
        {
            if (phase == Phase.None) return;
            clock += dt;
            all += dt;
            if (phase < Phase.Card && staged && skip.Step(dt, held)) { ShowCard(); SetFade(0f); }
            switch (phase)
            {
                case Phase.FadeIn:
                    if (!staged && clock >= FadeTime * 0.5f) { SetFade(1f); Stage(); clock = FadeTime * 0.5f; }
                    else SetFade(clock < FadeTime * 0.5f ? clock / (FadeTime * 0.5f) : 2f - clock / (FadeTime * 0.5f));
                    if (clock >= FadeTime) { SetFade(0f); Next(Phase.Scene); }
                    break;
                case Phase.Scene:
                    // (A short dip into the dark between two pictures.)
                    float half = CutTime * 0.5f;
                    bool last = shot == Shots - 1;
                    SetFade(Mathf.Max(shot > 0 ? 1f - clock / half : 0f, last ? 0f : 1f - (ShotTime - clock) / half));
                    if (clock < ShotTime) break;
                    if (!last) { shot++; Next(Phase.Scene); marched = 0f; break; }
                    SetFade(0f);
                    (riseFrom, riseLook) = (from, look);
                    Next(Phase.Rise);
                    break;
                case Phase.Rise:
                    if (clock >= RiseTime) ShowCard();
                    break;
                case Phase.FadeOut:
                    SetFade(clock / (FadeTime * 0.5f));
                    if (clock >= FadeTime * 0.5f) { Finish(); return; }
                    break;
            }
            if (!staged) { Shine(dt); return; }
            if (Dancing)
            {
                danced += dt;
                var song = game.party.music.source;
                if (song != null && song.isPlaying) danced += (Mathf.Repeat(song.time - danced + 0.5f / FireParty.Tempo, 1f / FireParty.Tempo) - 0.5f / FireParty.Tempo) * Mathf.Min(1f, dt * 4f);
            }
            if (phase < Phase.Card) Move(dt);
            Burn(dt);
            PlaceCamera();
            Shine(dt);
        }

        /// The time of day that goes with it.
        float DayTime()
        {
            float up = phase == Phase.Rise ? clock / RiseTime : phase > Phase.Rise ? 1f : 0f;
            if (kind == Kind.Gathering) return Mathf.Lerp(DayCycle.SunsetAt, 0.668f, up);
            if (kind == Kind.LongNight) return DayCycle.MidnightAt;
            return shot == 0 ? Mathf.Lerp(0.6f, 0.625f, clock / ShotTimes[1][0]) : shot == 1 ? 0.65f : 0.68f;
        }

        void Shine(float dt)
        {
            if (staged) game.day.time = DayTime();
            game.day.Step(0f, staged ? look : game.view.focus);
        }

        /// The part of the dance: on the spot, round one way, on the spot, round the other way.
        int Circling { get { int part = Mathf.FloorToInt(Beat / 8f) % 4; return part == 1 ? 1 : part == 3 ? -1 : 0; } }
        float turned;

        void Move(float dt)
        {
            if (Dancing) turned += Circling * 1.5f * dt;
            if (kind == Kind.March) marched += MarchPace * dt;
            foreach (var a in actors)
            {
                if (a.ring >= 0) StepRing(a, dt);
                else if (a.marches) StepMarch(a, dt);
                else
                {
                    Place(a.m, a.spot, a.look);
                    a.m.body.move = 0;
                    Pose(a.m, dt, 0f);
                }
                if (a.torch != null) Firelight.Hold(a.torch, a.flames, a.m.body, a.m.size, all + a.place);
                if (a.sticks != null)
                    for (int i = 0; i < 2; i++) a.sticks[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * 38f * Mathf.Abs(Mathf.Sin((all * FireParty.Tempo + i * 0.5f) * Mathf.PI * 0.5f)));
            }
            // Those who stay in the dark villages only stand and look at what goes by.
            foreach (var v in dark)
                foreach (var m in v.members)
                {
                    if (!Can(m)) continue;
                    if (kind == Kind.March && actors.Count > 0) m.Face(actors[0].m.Position, dt);
                    m.body.move = 0;
                    Pose(m, dt, 0f);
                }
        }

        void Pose(Member m, float dt, float speed)
        {
            m.body.walk = speed <= 0.01f ? 0f : Mathf.Clamp01(speed / Mathf.Max(0.1f, m.Speed));
            m.body.Tick(dt, speed / m.size);
            if (m.far.Near) m.body.Animate(all + m.seed * 0.01f);
            else m.far.Pose();
        }

        static void Place(Member m, Vector3 at, Vector3 lookAt)
        {
            var d = Vector3.ProjectOnPlane(lookAt - at, Vector3.up);
            m.transform.SetPositionAndRotation(at, d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d) : m.transform.rotation);
        }

        void StepRing(Actor a, float dt)
        {
            // (Every other ring goes round the other way.)
            int way = a.ring % 2 == 0 ? 1 : -1, circling = a.goes ? Circling * way : 0;
            float r = RingOf(a);
            var at = Ground(fire + Around(a.angle + (a.goes ? turned * way * Mathf.Rad2Deg / r : 0f)) * r);
            float pace = circling != 0 ? 1.5f : 0f;
            Place(a.m, at, fire);
            Dance(a);
            // (The one that does the backslide goes round backwards.)
            if (circling != 0) a.m.transform.rotation *= Quaternion.Euler(0f, (circling > 0 ? 80f : -80f) * (a.m.body.dance == Dances.Backslide ? -1f : 1f), 0f);
            a.m.body.carried = circling != 0;
            Pose(a.m, dt, pace);
        }

        void Dance(Actor a)
        {
            a.m.body.move = CreatureBody.Together;
            a.m.body.moveTime = Beat;
            a.m.body.dance = a.place * 7 % Dances.Count;
            a.m.body.carried = false;
        }

        /// This far along the way.
        Vector3 Along(float far)
        {
            far = Mathf.Clamp(far, 0f, way.Count - 1.001f);
            int i = (int)far;
            return Vector3.Lerp(way[i], way[i + 1], far - i);
        }

        /// How far the chief is.
        public float Head => shotStart == null ? 0f : shotStart[Mathf.Min(shot, 2)] + marched;

        void StepMarch(Actor a, float dt)
        {
            // The chief alone in front, the others two by two.
            float far = Head - (a.place == 0 ? 0f : (a.place + 1) / 2 * Gap);
            float over = far - (way.Count - 2f);
            Vector3 at, ahead;
            if (over <= 0f)
            {
                at = Along(far);
                ahead = Along(far + 2f);
                var d = Vector3.ProjectOnPlane(ahead - at, Vector3.up).normalized;
                var side = a.place == 0 ? Vector3.zero : Vector3.Cross(Vector3.up, d) * (a.place % 2 == 0 ? 0.95f : -0.95f);
                // (Behind the start of the way they are still in the village.)
                if (far < 0f) at += d * far;
                at += side;
                ahead = at + d;
            }
            else
            {
                var end = way[way.Count - 1];
                float whole = Mathf.Max(0.1f, Flat(end, a.spot));
                if (over >= whole)
                {
                    // Up there: it is their island now.
                    if (!Dancing) Dancing = true;
                    Place(a.m, a.spot, a.look);
                    Dance(a);
                    Pose(a.m, dt, 0f);
                    return;
                }
                at = Vector3.Lerp(end, a.spot, over / whole);
                ahead = a.spot;
            }
            a.m.body.move = 0;
            at.y = game.finder.GroundY(at.x, at.z);
            var was = a.m.transform.rotation;
            Place(a.m, at, ahead);
            if (marched > MarchPace * 0.1f) a.m.transform.rotation = Quaternion.RotateTowards(was, a.m.transform.rotation, 260f * dt);
            Pose(a.m, dt, MarchPace);
        }

        void Burn(float dt)
        {
            float rise = phase == Phase.Rise ? clock / RiseTime : phase > Phase.Rise ? 1f : 0f;
            // (From far up the flames are drawn bigger, or nobody would see them.)
            float big = Mathf.Lerp(0.55f, 4.2f, Smooth(rise)), night = game.day.Night;
            for (int i = 0; i < torches.Count; i++)
            {
                var t = torches[i];
                float lit = t.lit >= 0f ? Mathf.Clamp01((all - t.lit) * 2f) : Mathf.Clamp01((rise * 1.35f - (-t.lit - 1f) - 0.2f) * 8f);
                Firelight.Flicker(t.flames, all + i * 1.3f, big * lit);
            }
            if (bigFlames != null)
            {
                float jump = 1f + (Dancing ? 0.06f * Mathf.Abs(Mathf.Cos(Beat * Mathf.PI)) : 0f);
                int i = 0;
                foreach (Transform f in bigFlames) Firelight.Flicker(f, all + i * 1.7f, (i++ == 0 ? 2.5f : 1.6f) * jump * Mathf.Lerp(1f, 3f, Smooth(rise)));
                LightAt = fire + Vector3.up * 4f;
                glow.Set(LightAt, night, 1.9f, all);
                if (phase < Phase.Card) game.look.Fire(fire + Vector3.up, 2.2f, night, dt);
            }
            else if (actors.Count > 0)
            {
                LightAt = actors[0].m.Middle + Vector3.up * 1.5f;
                glow.Set(LightAt, night, 0.4f, all);
            }
        }

        /// The small lights: carried torches first, then those in the ground.
        public void Lamps(List<Vector3> into)
        {
            foreach (var a in actors) if (a.torch != null) into.Add(a.flames.position + Vector3.up * 0.4f);
            foreach (var t in torches) if (t.flames.gameObject.activeSelf && Flat(t.at, look) < 90f) into.Add(t.at + Vector3.up * (PoleTall + 0.5f));
        }

        /// Is this a village whose fire is out?
        public bool Dark(Village v) => Active && v != null && dark.Contains(v);

        // ---------- The camera ----------

        /// The best place to look at this from: about this far off and high, as near to this side as can be, with nothing between.
        /// swing: it goes round by this much from there, which should be free as well.
        Vector3 Eye(Vector3 at, Vector3 side, float far, float high, float swing = 0f)
        {
            side = Vector3.ProjectOnPlane(side, Vector3.up).normalized;
            var best = at;
            float least = float.MaxValue;
            for (float turn = -165f; turn <= 180f; turn += 15f)
            {
                var first = at;
                float bad = Mathf.Abs(turn) * 0.03f;
                for (int s = 0; s < (swing > 0f ? 4 : 1); s++)
                {
                    var p = at + Quaternion.Euler(0f, turn + swing * s / 3f, 0f) * side * far;
                    p.y = Mathf.Max(at.y + high, Mathf.Max(Island.Height(p.x, p.z), Island.WaterY(p.x, p.z)) + 1.8f);
                    if (s == 0) first = p;
                    bad += Mathf.Max(0f, p.y - at.y - high) * 0.5f;
                    for (float k = 0f; k < 0.85f; k += 0.08f)
                    {
                        var q = Vector3.Lerp(p, at + Vector3.up * 1.2f, k);
                        // (Close to the camera the whole crown of a tree must be out of the way.)
                        if (game.island.InObstacle(q, k < 0.5f ? 4f : 1.4f, out _)) bad += 3f;
                        if (game.home.buildings.Exists(b => Flat(b.at, q) < Buildings.Of(b.kind).radius + 3f && q.y < b.at.y + 7f)) bad += 3f;
                        if (Island.Height(q.x, q.z) > q.y - 0.5f) bad += 3f;
                    }
                }
                if (bad < least) (least, best) = (bad, first);
            }
            return best;
        }

        int eyeFor = -1;
        Vector3 eye, eyeLook;

        void PlaceCamera()
        {
            float k = phase == Phase.Scene ? Mathf.Clamp01(clock / ShotTime) : 0f;
            if (phase <= Phase.Scene)
            {
                bool fresh = eyeFor != shot;
                eyeFor = shot;
                if (HasFire && (shot == 0 && kind == Kind.LongNight || shot == 1 && kind == Kind.Gathering))
                {
                    // Slowly round the dancers, and a little higher.
                    // (From the sea, over the roofs.)
                    if (fresh) eye = Eye(fire, fire, 21f, 10f, 50f) - fire;
                    from = fire + Quaternion.Euler(0f, 50f * k, 0f) * new Vector3(eye.x, 0f, eye.z) + Vector3.up * Mathf.Lerp(9f, 13f, Smooth(k));
                    look = fire + Vector3.up * 1.6f;
                }
                else if (HasFire && kind == Kind.Gathering)
                {
                    // From the land, down toward the village and the sea.
                    if (fresh) eye = Eye(fire, -fire, 42f, 13f) - fire;
                    from = fire + new Vector3(eye.x, 0f, eye.z) * Mathf.Lerp(1f, 0.62f, Smooth(k)) + Vector3.up * Mathf.Lerp(eye.y, 10f, Smooth(k));
                    look = fire + Vector3.up * 2.2f;
                }
                else if (kind == Kind.LongNight)
                {
                    // Over the shoulders of the guards.
                    var to = Vector3.ProjectOnPlane(watched - top, Vector3.up).normalized;
                    from = top - to * Mathf.Lerp(GuardsFar + 0.8f, GuardsFar - 0.8f, k) + Vector3.Cross(Vector3.up, to) * Mathf.Lerp(-0.9f, 0.9f, k) + Vector3.up * GuardsHigh;
                    look = Vector3.Lerp(from, watched, 0.5f);
                    look.y = Mathf.Lerp(from.y, watched.y + 2f, 0.5f) - Flat(from, look) * 0.02f;
                }
                else if (shot < 2)
                {
                    // From the side, going along with them a little.
                    var mid = Along(shotStart[shot] + MarchPace * ShotTime * 0.5f - Column * 0.35f);
                    if (fresh)
                    {
                        var ahead = Vector3.ProjectOnPlane(Along(shotStart[shot] + 8f) - Along(shotStart[shot]), Vector3.up).normalized;
                        // (So that the dark village is behind them.)
                        var side = shot == 1 && Flat(mid, watched) > 1f ? mid - watched : Vector3.Cross(Vector3.up, ahead);
                        eye = Eye(mid, side.normalized + ahead * 0.7f, 15f, 4.2f);
                        eyeLook = ahead;
                    }
                    from = eye + eyeLook * Mathf.Lerp(-1.5f, 1.5f, k);
                    look = mid + eyeLook * Mathf.Lerp(-3f, 3f, k) + Vector3.up * 0.9f;
                }
                else
                {
                    // On the hilltop, looking at them as they come up.
                    var up = Vector3.ProjectOnPlane(top - way[Mathf.Max(0, way.Count - 14)], Vector3.up).normalized;
                    if (fresh) eye = Eye(top, up, 15f, 5f) - top;
                    from = top + Quaternion.Euler(0f, 40f * Smooth(k), 0f) * new Vector3(eye.x, 0f, eye.z) + Vector3.up * Mathf.Lerp(eye.y, eye.y + 3f, k);
                    look = top + Vector3.up * 0.8f;
                }
                from.y = Mathf.Max(from.y, Island.Height(from.x, from.z) + 1.6f);
            }
            else
            {
                // Up and up, until all of it is there.
                float r = phase == Phase.Rise ? Mathf.Clamp01(clock / RiseTime) : 1f, slow = Smooth(r);
                float sea = Mathf.Lerp(1f, SeaMore, slow);
                game.island.sea.localScale = new Vector3(seaSize.x * sea, seaSize.y, seaSize.z * sea);
                Overview(game.view.Cam.aspect, out var high, out var down);
                from = Vector3.Lerp(riseFrom, high, slow * slow);
                from.y = Mathf.Lerp(riseFrom.y, high.y, slow);
                look = Vector3.Lerp(riseLook, down, slow);
            }
            var cam = game.view.Cam;
            Far = Vector3.Distance(from, look);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
            cam.farClipPlane = Mathf.Max(farClip, Far * 3f);
            // (The haze stays behind the island.)
            RenderSettings.fogStartDistance = 90f + Far * 1.25f;
            RenderSettings.fogEndDistance = 330f + Far * 2.4f;
            game.view.focus = Ground(look);
        }

        /// Where the last picture is taken from, on a screen of this shape: all of the island, to the right of the card.
        static void Overview(float aspect, out Vector3 high, out Vector3 down)
        {
            float far = Mathf.Max(610f, 880f / aspect);
            down = new Vector3(-0.31f * 0.466f * aspect * far, 0f, -12f);
            high = down + new Vector3(0f, 0.92f, -0.39f) * far;
        }

        void SetFade(float a) => fade.color = new Color(0.02f, 0.03f, 0.06f, Mathf.Clamp01(a));

        // ---------- The card, and what comes after ----------

        void ShowCard()
        {
            if (riseFrom == Vector3.zero) (riseFrom, riseLook) = (from, look);
            Next(Phase.Card);
            skip.Reset();
            title.text = TitleOf(kind);
            card.gameObject.SetActive(true);
            UiKit.EnsureEventSystem();
            Dismiss();
            seen = true;
            if (!trial && AutoSave.On) game.Save();
        }

        /// Everybody back to where they were. (Nobody can be seen from up there.)
        void Dismiss()
        {
            foreach (var a in actors)
            {
                if (a.torch != null) CellAssets.Kill(a.torch.gameObject);
                if (a.drum == null) continue;
                CellAssets.Kill(a.drum.gameObject);
                a.m.wear.Show(a.m.job);
            }
            actors.Clear();
            foreach (var w in before)
            {
                if (w.m == null) continue;
                w.m.transform.SetPositionAndRotation(w.at, w.turn);
                w.m.gameObject.SetActive(w.on);
                (w.m.body.move, w.m.body.moveTime, w.m.body.dance, w.m.body.carried, w.m.body.walk) = (w.move, w.moveTime, w.dance, w.carried, w.walk);
            }
            before.Clear();
        }

        void ToMenu()
        {
            if (phase != Phase.Card) return;
            MainMenu.Load(MainMenu.SceneName);
        }

        void ToWar()
        {
            if (phase == Phase.Card) game.ToWar(trial);
        }

        /// Keep playing: back to the village, the next morning.
        void GoOn()
        {
            if (phase != Phase.Card) return;
            card.gameObject.SetActive(false);
            Next(Phase.FadeOut);
        }

        void Finish()
        {
            Dismiss();
            if (staged) game.island.sea.localScale = seaSize;
            game.home.burning = 1f;
            game.home.Flicker(0f);
            foreach (var v in dark) { v.burning = 1f; v.Flicker(0f); }
            dark.Clear();
            torches.Clear();
            way.Clear();
            if (scenery != null) CellAssets.Kill(scenery.gameObject);
            scenery = bigFlames = null;
            glow = null;
            shotStart = null;
            staged = Dancing = false;
            eyeFor = -1;
            riseFrom = Vector3.zero;
            wait = 0f;
            Next(Phase.None);
            SetFade(0f);
            card.gameObject.SetActive(false);
            canvas.enabled = false;
            game.view.Cam.farClipPlane = farClip;
            game.day.time = DayCycle.DawnAt;
            game.view.LookAt(game.home.at, TribeCamera.VillageDistance);
            game.view.Snap();
            game.hud.Canvas.enabled = true;
            game.mode = TribeStageGame.Mode.Playing;
            game.hud.Event("A new morning. The island is yours: play on for as long as you like. When you want to go on: Esc, then War stage.", 12f);
        }
    }

    public partial class Strangers
    {
        /// All four tribes ashore and settled at once, so that this ending comes (for testing).
        public void SettleAll(TribeEnding.Kind kind)
        {
            for (int i = 0; i < tribes.Count; i++)
            {
                var t = tribes[i];
                if (t.Standing == Standing.Sailing || t.Standing == Standing.Settling)
                {
                    foreach (var m in t.village.members) { m.Board(false); m.Found(); }
                    foreach (var h in t.models) Rise(h, 1f);
                }
                if (t.Standing == Standing.AtSea) Settle(t, t.people);
                if (t.village != null && !t.village.HasFire)
                {
                    PutRaft(t, 1f);
                    t.village.LightFire();
                    for (int k = t.models.Count; k < (t.people + 2) / 3; k++)
                        if (HutSpot(t) is Vector3 spot) { t.huts.Add(spot); t.models.Add(PutHut(t, spot)); }
                    foreach (var m in t.village.members) if (t.village.Seat(m, out var seat)) m.transform.position = m.goal = seat;
                }
                if (t.village == null) continue;
                t.village.burning = 1f;
                End(t);
                (t.feast, t.angry, t.raidIn, t.raid) = (0, 0f, -1f, 0);
                foreach (var m in t.village.members) { m.LeaveFeast(); m.EndFight(); }
                bool friend = kind == TribeEnding.Kind.Gathering || kind == TribeEnding.Kind.LongNight && i % 2 == 0;
                t.standing = (int)(friend ? Standing.Friend : Standing.PaysYou);
                t.friends = friend ? SharedIsland.GrowTime : 0f;
                t.payIn = PayEvery;
            }
        }
    }
}
