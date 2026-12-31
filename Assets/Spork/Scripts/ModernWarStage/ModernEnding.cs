using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Menu;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.ModernWarStage
{
    /// How the modern war stage ends. At dawn every people stands on the beach. The scaffold falls away, and your ship rises over your
    /// streets, then the island, then all the islands, until there is only the curve of the world and the stars. Any key held skips to
    /// the card: how the cities became yours, what you have designed, and that the space stage comes next.
    public class ModernEnding : MonoBehaviour
    {
        public enum Shot { Dawn, LetGo, Streets, Island, Sea, Curve }
        public static readonly float[] Lasts = { 6f, 6.6f, 6.4f, 5.4f, 5.4f, 6.4f };
        public static float Whole => Lasts.Sum();
        /// When the scaffold begins to fall, the fires begin to burn, and the ship leaves the ground.
        const float Falls = 0.7f, Fires = 2.2f, Leaves = 3.6f;
        const float SpaceHigh = 6000f, WorldBig = 330f, WorldFar = 270f;
        public const int Most = 28;

        public Shot shot { get; private set; }
        public float clock { get; private set; }
        public bool CardShowing { get; private set; }
        public Canvas canvas;
        public HoldToSkip skip;
        public Button flyOnButton, goOnButton, menuButton;
        public Text title, about;
        RectTransform card;
        Image fade;
        CreatorMusic music;
        ModernWarGame game;
        Shipyard yard;
        VehicleBody Ship => yard.ship;
        Action then;
        bool over;
        float all, wide, near, far, sunYaw;
        int done;
        Material sky;
        CameraClearFlags clear;

        class One { public CreatureBody body; public Vector3 at; public float yaw, phase; public bool chief; }
        readonly List<One> crowd = new List<One>();
        /// (For the checks: how many stand there, and of how many peoples.)
        public int Crowd => crowd.Count;
        public int Peoples { get; private set; }
        Vector3 crowdAt, dawnFrom, goFrom, streetFrom, flyWay, cityAt;
        float roof;

        // The curve of the world.
        Transform space, ball, sun;
        Material ballStuff;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);
        Puffs Puff => game.look.puffs;

        // ---------- Setting up ----------

        public void Init(ModernWarGame g, Shipyard y, Action whenOver)
        {
            (game, yard, then) = (g, y, whenOver);
            (wide, near, far) = (g.cam.fieldOfView, g.cam.nearClipPlane, g.cam.farClipPlane);
            (sky, clear, sunYaw) = (RenderSettings.skybox, g.cam.clearFlags, g.day.sun.transform.eulerAngles.y);
            var host = new GameObject("Ending screen");
            host.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            skip = new HoldToSkip(canvas.transform);
            Gather();
            Places();
            MakeSpace();
            MakeCard();
            Next(Shot.Dawn);
            // (What is still held from before counts only when it has been let go.)
            Step(0f, true);
        }

        /// Everybody finds a place on the beach before the ship: your chief, each of the twelve peoples, and your own.
        void Gather()
        {
            var t = yard.transform;
            var free = new List<Vector3>();
            foreach (float least in new[] { 15.6f, 10f })
            {
                for (float r = least; r < 46f && free.Count < Most; r += 2.1f)
                    for (int k = 0; k < 15 && free.Count < Most; k++)
                    {
                        float z = (k % 2 == 0 ? 1f : -1f) * (0.9f + k / 2 * 1.9f) + (Mathf.RoundToInt(r * 10f) % 2 - 0.5f) * 0.7f;
                        var p = t.TransformPoint(-r, 0f, z);
                        p.y = game.world.Height(p.x, p.z);
                        if (p.y < Island.SeaY + 0.12f || p.y > 6.5f || game.world.Depth(p.x, p.z) > -0.1f || game.world.Blocked(p, 0.7f)) continue;
                        if (game.cities.Exists(c => c.buildings.Exists(b => Flat(b.at - p).magnitude < b.Info.radius + 0.6f))) continue;
                        if (game.fleet.yours.Concat(game.fleet.others).Any(v => v.Land && Flat(v.at - p).magnitude < 2.4f) || free.Exists(q => Flat(q - p).magnitude < 1.7f)) continue;
                        free.Add(p);
                    }
                if (free.Count >= 13) break;
            }
            var war = game.data.war;
            var chief = war != null && war.version > 0 ? war.chief : game.data.creature;
            var who = new List<(CreatureDesign design, Color colour, int people)> { (chief, game.Colour, 0) };
            foreach (var c in game.civs.all) who.Add((game.pretend.CreatureOf(c.id), game.pretend.ColourOf(c.id), c.id));
            who.Add((game.data.creature, game.Colour, 0));
            for (int i = 1; i < 4; i++) who.Add((Kin.Of(chief, i, war != null && war.isles.Count >= i ? TribeColours.All[Mathf.Clamp(war.isles[i - 1].colour, 0, TribeColours.All.Length - 1)] : game.Colour), game.Colour, 0));
            who.Add((game.data.creature, game.Colour, 0));
            foreach (var c in game.civs.all) who.Add((game.pretend.CreatureOf(c.id), game.pretend.ColourOf(c.id), c.id));
            CellAssets.shareTints = true;
            try
            {
                for (int i = 0; i < Mathf.Min(free.Count, who.Count); i++)
                {
                    var b = new GameObject("on the beach " + i).AddComponent<CreatureBody>();
                    b.transform.SetParent(transform, false);
                    b.Build(who[i].design);
                    if (i == 0) Headdress.Put(b, game.Colour, TribeDress.Home);
                    b.transform.localScale = Vector3.one * Mathf.Min(1f, (i == 0 ? 1.75f : Townsfolk.Tall) / Mathf.Max(0.2f, b.Height));
                    b.groundAt = p => game.world.Height(p.x, p.z);
                    crowd.Add(new One { body = b, at = free[i], phase = i * 1.7f, chief = i == 0, yaw = Quaternion.LookRotation(Flat(yard.transform.position - free[i])).eulerAngles.y });
                }
            }
            finally { CellAssets.shareTints = false; }
            Peoples = who.Take(crowd.Count).Select(w => w.people).Distinct().Count();
            crowdAt = crowd.Count == 0 ? t.TransformPoint(-20f, 0f, 0f) : crowd.Aggregate(Vector3.zero, (a, c) => a + c.at) / crowd.Count;
        }

        /// Is nothing in between there? Hills, trees and houses.
        int Hidden(Vector3 from, Vector3 to)
        {
            int bad = 0;
            float far_ = (to - from).magnitude;
            for (float d = 1.5f; d < far_ - 9f; d += 1.5f)
            {
                var p = Vector3.Lerp(from, to, d / far_);
                float h = game.world.Top(p.x, p.z);
                if (p.y < h + 0.5f) bad += 3;
                else if (p.y < h + 7f && game.world.Blocked(p, 0.9f)) bad++;
                else if (game.cities.Exists(c => c.buildings.Exists(b => p.y < b.at.y + b.High + 1f && Flat(b.at - p).magnitude < b.Info.radius + 0.4f))) bad++;
            }
            return bad;
        }

        /// Where the camera stands for the scenes that stay in one place.
        void Places()
        {
            Vector3 middle = yard.Middle, sea = yard.Sea, along = yard.Along;
            float best = float.MaxValue;
            foreach (float back in new[] { 8f, 11f, 14f, 6f })
                foreach (float side in new[] { 7f, -7f, 2f, -2f, 12f, -12f })
                    foreach (float up in new[] { 3f, 4.5f, 6.5f, 9f })
                    {
                        var p = crowdAt - sea * back + along * side;
                        p.y = game.world.Top(p.x, p.z) + up;
                        float score = 4f * (Hidden(p, middle) + Hidden(p, middle + along * 9f) + Hidden(p, middle - along * 9f)) + up * 0.6f + Mathf.Abs(back - 11f) * 0.2f + (Mathf.Abs(side) < 3f ? 1f : 0f) + (game.world.Blocked(p, 1.5f) ? 20f : 0f);
                        if (score < best) (best, dawnFrom) = (score, p);
                    }
            best = float.MaxValue;
            foreach (float z in new[] { 24f, -24f, 28f, -28f })
                foreach (float x in new[] { 15f, 21f, 10f })
                {
                    var p = yard.transform.TransformPoint(x, 0f, z);
                    p.y = Mathf.Max(Island.SeaY + 2.4f, game.world.Top(p.x, p.z) + 2f);
                    float score = 4f * (Hidden(p, middle) + Hidden(p, crowdAt + Vector3.up * 2f)) + Mathf.Abs(x - 15f) * 0.2f + (game.world.Height(p.x, p.z) > Island.SeaY - 0.3f ? 6f : 0f);
                    if (score < best) (best, goFrom) = (score, p);
                }
            // Over the nearest city of yours, away from the yard.
            var city = game.cities.Where(c => c.owner == 0).DefaultIfEmpty(game.city).OrderBy(c => (c.at - middle).sqrMagnitude).First();
            cityAt = city.at;
            flyWay = Flat(cityAt - yard.transform.position).normalized;
            if (flyWay == Vector3.zero) flyWay = -sea;
            roof = city.Hall != null ? city.Hall.at.y + city.Hall.High : cityAt.y + 9f;
            best = float.MaxValue;
            for (float turn = -70f; turn <= 70f; turn += 10f)
                foreach (float off in new[] { 12f, 16f, 20f, 25f, 9f })
                {
                    var p = cityAt + Quaternion.Euler(0f, turn, 0f) * flyWay * off;
                    p.y = game.world.Top(p.x, p.z) + 2.1f;
                    float room = 9f;
                    foreach (var b in city.buildings) room = Mathf.Min(room, Flat(b.at - p).magnitude - b.Info.radius);
                    if (room < 1f || game.world.Blocked(p, 1f)) continue;
                    float score = Mathf.Abs(turn) * 0.06f + Mathf.Abs(off - 16f) * 0.25f + Mathf.Max(0f, 4f - room) * 1.5f + 2f * Hidden(p, cityAt - flyWay * 20f + Vector3.up * 24f) + (Mathf.Abs(turn) < 15f ? 3f : 0f);
                    if (score < best) (best, streetFrom) = (score, p);
                }
            if (best == float.MaxValue) { streetFrom = cityAt + flyWay * 26f; streetFrom.y = game.world.Top(streetFrom.x, streetFrom.z) + 9f; }
        }

        void MakeSpace()
        {
            space = new GameObject("space").transform;
            space.SetParent(transform, false);
            space.position = Vector3.up * SpaceHigh;
            var flat = Cell.Sea.Look("SpaceDots");
            PlanetView.AddStars(space, flat, 700, Vector3.zero, 700f, 11, new List<Transform>(), new List<(float, float, float)>());
            sun = MenuArt.Card("the sun", space, Cell.Sea.Look("SpaceSun"), null, Color.white, -45);
            ballStuff = new Material(Cell.Sea.Look("HomePlanet")) { name = "The world", hideFlags = HideFlags.DontSave };
            ball = MenuArt.Card("the world", space, ballStuff, null, Color.white, -40);
            ball.localScale = Vector3.one * WorldBig * 2f / PlanetView.PlanetFill;
            space.gameObject.SetActive(false);
        }

        // ---------- The card ----------

        static string Listed(List<string> all) => all.Count == 0 ? "" : all.Count == 1 ? all[0] : string.Join(", ", all.Take(all.Count - 1)) + " and " + all[all.Count - 1];
        static string Many(int n, string one, string many) => n == 1 ? "1 " + one : n + " " + many;

        /// How the cities became yours.
        public static string Won(IEnumerable<int> ways)
        {
            var w = ways.ToList();
            int force = w.Count(x => x == 1), bought = w.Count(x => x == 2), joined = w.Count(x => x == 3);
            var said = new List<string>();
            if (joined > 0) said.Add($"{joined} joined you");
            if (bought > 0) said.Add($"you bought {bought}");
            if (force > 0) said.Add($"you won {force} in battle");
            string s = Listed(said);
            return s == "" ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1) + (force + bought + joined < w.Count ? "." : ".");
        }

        /// What is of your own making, not from the first pages.
        string Designed()
        {
            var m = game.data.modern;
            // (A page that can't be built yet is nothing you have made.)
            int Own(int kind) { var from = Design.StartersOf(kind, game.Colour).Select(d => JsonUtility.ToJson(d)).ToList(); return m.Book(kind).Count(d => d.Missing() == null && !from.Contains(JsonUtility.ToJson(d))); }
            int houses = m.houses.Sum(h => { string first = JsonUtility.ToJson(HouseDesign.Starter((CityKind)h.kind, game.Colour)); return h.pages.Count(p => p != null && p.Missing() == null && JsonUtility.ToJson(p) != first); });
            var said = new List<string>();
            if (Own(0) is int a && a > 0) said.Add(Many(a, "vehicle", "vehicles"));
            if (Own(1) is int b && b > 0) said.Add(Many(b, "boat", "boats"));
            if (Own(2) is int c && c > 0) said.Add(Many(c, "aircraft", "aircraft"));
            if (houses > 0) said.Add(Many(houses, "building", "buildings"));
            return said.Count == 0 ? "" : "You designed " + Listed(said) + ".";
        }

        public string Summary
        {
            get
            {
                var ways = game.towns.all.Where(t => t.place.index != 0 && !(t.place.founded && t.place.first == 0)).Select(t => t.place.won);
                string won = Won(ways), designed = Designed();
                return $"The <b>{Ship.design.name}</b> flies, with room for {Ship.design.Numbers().carries} friends.\n\n" + (won == "" ? "" : "How the cities became yours:\n" + won + "\n\n") + (designed == "" ? "" : designed + "\n\n") + "Your ship waits up here: fly on to the stars.";
            }
        }

        void MakeCard()
        {
            card = UiKit.Box(canvas.transform, "Card", UiKit.Panel, UiKit.Round).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, -309f), new Vector2(516f, 309f));
            title = UiKit.Label(card, "To the stars!", 38, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -92f), new Vector2(-14f, -24f));
            about = UiKit.Label(card, "", 22, UiKit.Ink, TextAnchor.UpperCenter);
            about.supportRichText = true;
            about.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(24f, 270f), new Vector2(-24f, -104f));
            flyOnButton = UiKit.Btn(card, "fly on", "Fly on", 24, UiKit.Accent, UiKit.AccentInk, () => { if (CardShowing) game.FlyOn(); });
            ((RectTransform)flyOnButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 184f), new Vector2(190f, 250f));
            goOnButton = UiKit.Btn(card, "keep playing", "Keep playing", 24, UiKit.ButtonBg, UiKit.Ink, () => { if (CardShowing) End(); });
            ((RectTransform)goOnButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 106f), new Vector2(190f, 172f));
            menuButton = UiKit.Btn(card, "main menu", "Main menu", 24, UiKit.ButtonBg, UiKit.Ink, () => { if (CardShowing) MainMenu.Load(MainMenu.SceneName); });
            ((RectTransform)menuButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 28f), new Vector2(190f, 94f));
            foreach (var b in new[] { flyOnButton, goOnButton, menuButton }) b.navigation = new Navigation { mode = Navigation.Mode.None };
            card.gameObject.SetActive(false);
            music = gameObject.AddComponent<CreatorMusic>();
            music.Build(MenuSounds.TuneName, 0.45f);
            music.isOpen = () => !over && !game.air.Has("Music/Stars");
        }

        void ShowCard()
        {
            if (shot != Shot.Curve) Next(Shot.Curve);
            clock = Mathf.Max(clock, 3f);
            CardShowing = true;
            skip.Reset();
            fade.color = Color.clear;
            about.text = Summary;
            card.gameObject.SetActive(true);
            UiKit.EnsureEventSystem();
            game.Flown();
        }

        // ---------- Every moment ----------

        void Next(Shot s)
        {
            (shot, clock, done) = (s, 0f, 0);
            Puff.Clear();
            Firelight.Dark();
            bool inSpace = s == Shot.Curve;
            space.gameObject.SetActive(inSpace);
            foreach (var c in crowd) c.body.gameObject.SetActive(s <= Shot.LetGo);
            for (int k = 0; k < 4; k++) yard.scaffold[k].gameObject.SetActive(s <= Shot.LetGo);
            var cam = game.cam;
            (cam.fieldOfView, cam.nearClipPlane, cam.farClipPlane) = s switch { Shot.Dawn => (57f, 0.2f, 3000f), Shot.LetGo => (50f, 0.2f, 3000f), Shot.Streets => (62f, 0.2f, 3000f), Shot.Curve => (42f, 0.3f, 2500f), _ => (50f, 1f, 9000f) };
            RenderSettings.skybox = inSpace ? Cell.Sea.Look("SpaceSky") : sky;
            cam.clearFlags = inSpace ? CameraClearFlags.Skybox : clear;
            RenderSettings.fog = !inSpace;
        }

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        public void Step(float dt, bool held)
        {
            if (over) return;
            clock += dt;
            all += dt;
            if (!CardShowing)
            {
                if (skip.Step(dt, held)) ShowCard();
                else if (clock >= Lasts[(int)shot]) { if (shot == Shot.Curve) ShowCard(); else Next(shot + 1); }
            }
            float t = clock, whole = Lasts[(int)shot];
            switch (shot)
            {
                case Shot.Dawn: Dawn(t, dt, Smooth(t / whole)); break;
                case Shot.LetGo: Let(t, dt); break;
                case Shot.Streets: Streets_(t / whole, dt); break;
                case Shot.Island: Above(t / whole, dt); break;
                case Shot.Sea: High(t / whole, dt); break;
                default: Curve(t, dt); break;
            }
            // (Dark at the very beginning; white where the clouds close; otherwise it only blinks.)
            float first = shot == Shot.Dawn ? 1.2f : 0.35f, last = shot == Shot.Sea ? 1.3f : 0.35f;
            float k = CardShowing ? 0f : Mathf.Clamp01(Mathf.Max(1f - t / first, shot == Shot.Curve ? 0f : 1f - (whole - t) / last));
            bool white = shot == Shot.Sea && t > 1f || shot == Shot.Curve;
            var c = white ? new Color(0.93f, 0.95f, 1f) : new Color(0.03f, 0.02f, 0.03f);
            fade.color = new Color(c.r, c.g, c.b, k);
        }

        void Play(string sound, Vector3 at, float loud, float pause = 1f) => game.sounds.War(sound, at, loud, pause);

        void Look(Vector3 from, Vector3 at) => game.cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));

        /// The light at this time of the day, from this side; how far one sees; and what is alive down there.
        void World(float time, float sunFrom, Vector3 focus, float distance, float dt)
        {
            var day = game.day;
            var e = day.sun.transform.eulerAngles;
            day.sun.transform.rotation = Quaternion.Euler(e.x, sunFrom, 0f);
            day.Show(time);
            (game.view.focus, game.view.distance) = (focus, distance);
            RenderSettings.fogStartDistance = 160f + distance * 1.5f;
            RenderSettings.fogEndDistance = 950f + distance * 3f;
            game.StepLook(dt);
        }

        float SunSide(float turn) => Quaternion.LookRotation(-yard.Sea).eulerAngles.y + turn;

        void People(float dt, float glad)
        {
            for (int i = 0; i < crowd.Count; i++)
            {
                var c = crowd[i];
                float hop = Mathf.Abs(Mathf.Sin(all * 5.1f + c.phase)) * 0.4f * glad;
                c.body.transform.SetPositionAndRotation(c.at + Vector3.up * (0.1f + hop), Quaternion.Euler(0f, c.yaw + 7f * Mathf.Sin(all * 1.3f + c.phase), 0f));
                c.body.armReach = glad > 0.2f || i % 3 == 0 ? 0.55f + 0.35f * Mathf.Sin(all * 6f + c.phase) : 0f;
                c.body.lookAt = Ship.transform.position + Vector3.up * 3f;
                foreach (var e in c.body.eyes) e.wide = 12f * glad;
                c.body.Tick(dt, 0f);
                c.body.Animate(all + c.phase);
            }
        }

        /// Everybody stands on the beach, and in the first light the ship is waiting.
        void Dawn(float t, float dt, float slow)
        {
            World(Mathf.Lerp(0.95f, 0.972f, slow), SunSide(118f), yard.transform.position, 40f, dt);
            People(dt, 0.25f * Smooth(Part(t, 3f, 4f)));
            Ship.transform.localPosition = Vector3.zero;
            var from = dawnFrom + yard.Sea * 2.5f * slow + Vector3.up * (0.6f - 0.6f * slow);
            Look(from, Vector3.Lerp(crowdAt + Vector3.up * 1.5f, yard.Middle + Vector3.up * 1.2f, 0.38f + 0.34f * slow));
            if (done == 0 && t > 3f) { done = 1; Play("Cheer", yard.Middle, 0.25f); }
        }

        /// The scaffold falls away on all sides, the fires burn, and it leaves the ground.
        void Let(float t, float dt)
        {
            World(Mathf.Lerp(0.972f, 0.985f, t / Lasts[1]), SunSide(52f), yard.transform.position, 40f, dt);
            for (int k = 0; k < 4; k++)
            {
                float since = Mathf.Max(0f, t - Falls - k * 0.22f), down = Mathf.Min(1f, 0.75f * since * since), sink = Mathf.Max(0f, since - 1.5f);
                float side = k < 2 ? 1f : -1f, end = k % 2 == 0 ? 1f : -1f;
                var s = yard.scaffold[k];
                // (Outwards into the water; those at the side of the beach fall along it, not on anybody.)
                s.localRotation = side > 0f ? Quaternion.Euler(0f, 0f, -96f * down) : Quaternion.Euler(94f * down * end, 0f, 0f);
                var foot = V(6.3f * side, 0f, k % 2 == 0 ? 0.9f : -8.1f);
                var slide = side > 0f ? V(3.2f * down, -0.4f * down, 0f) : V(-1.2f * down, -0.4f * down, end * (end > 0f ? 9f : 4f) * down);
                s.localPosition = foot + slide - Vector3.up * sink * sink * 1.6f;
                if (sink > 2.2f) s.gameObject.SetActive(false);
                if (done == k && since > 1.15f)
                {
                    done++;
                    Play(k % 2 == 0 ? "Rocks" : "Gate", yard.Middle, 0.3f, 0.1f);
                    for (int i = 0; i < 16; i++)
                    {
                        var p = s.TransformPoint(side * Puff.R(0f, 1f), Puff.R(2f, 8f), Puff.R(0f, 7f));
                        p.y = Island.SeaY + 0.2f;
                        Puff.Add(p, new Vector3(Puff.R(-1.5f, 1.5f), Puff.R(2f, 5.5f), Puff.R(-1.5f, 1.5f)), Puff.R(0.6f, 1.2f), 0.3f, 1.1f, new Color(1f, 1f, 1f, 0.7f), 7f);
                    }
                }
            }
            float power = Smooth(Part(t, Fires, Leaves + 0.6f)), up = Mathf.Max(0f, t - Leaves), high = 0.55f * up * up * Mathf.Lerp(1f, 1.5f, Part(up, 1f, 3f));
            float shake = 0.035f * power * Mathf.Clamp01(1f - up * 0.6f);
            Ship.transform.localPosition = V(shake * Mathf.Sin(all * 51f), high + shake * Mathf.Sin(all * 43f), 0f);
            Ship.transform.localRotation = Quaternion.Euler(-3f * Smooth(up / 2f), 0f, 1.2f * Mathf.Sin(all * 1.7f) * Smooth(up));
            Fire(power, dt, 0f);
            // Steam rolls out over the water.
            if (power > 0.05f && Puff.R(0f, 1f) < dt * 55f * power * Mathf.Clamp01(1.6f - high / 14f))
            {
                float a = Puff.R(0f, Mathf.PI * 2f);
                var way = yard.Sea * Mathf.Cos(a) + yard.Along * Mathf.Sin(a) * 1.4f;
                Puff.Add(yard.transform.position + way * Puff.R(3f, 8f) + Vector3.up * 0.3f, way * Puff.R(3f, 7f) + Vector3.up * Puff.R(0.2f, 0.9f), Puff.R(1.4f, 2.6f), 1f, Puff.R(3f, 5f), new Color(1f, 0.95f, 0.92f, 0.42f));
            }
            People(dt, Smooth(Part(t, Leaves - 0.4f, Leaves + 0.6f)));
            if (done == 4 && t >= Leaves) { done = 5; Play("Cheer", yard.Middle, 0.55f); }
            var see = Vector3.Lerp(yard.Middle, Vector3.Lerp(crowdAt, yard.Middle, 0.55f), 0.3f) + Vector3.up * high * 0.72f;
            Look(goFrom + Vector3.up * high * 0.12f, see);
        }

        /// The fires, their light, and their sound.
        void Fire(float power, float dt, float back)
        {
            Ship.Burn(power, all, dt, game.cam, back);
            Firelight.Shine(Ship.transform.position + Vector3.up * -0.5f, 26f, new Color(1f, 0.6f, 0.28f) * (2.6f * power * (1f + 0.08f * Mathf.Sin(all * 21f))));
            if (power > 0.1f && shot < Shot.Sea) game.sounds.War("Volcano", game.cam.transform.position + game.cam.transform.forward * 60f, 0.3f * power, CityAir.find("Liftoff") != null ? 60f : 5f, "Liftoff");
        }

        void Fly(Vector3 at, Vector3 way, float nose, float roll)
        {
            Ship.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(way).normalized) * Quaternion.Euler(-nose, 0f, roll));
        }

        /// Seen from the square: it comes over the roofs, right over your head.
        void Streets_(float k, float dt)
        {
            float off = Vector3.Dot(streetFrom - cityAt, flyWay), over_ = Mathf.Lerp(-66f, off - 7f, k);
            var p = cityAt + flyWay * over_;
            p.y = Mathf.Max(roof + 10f, game.world.Top(p.x, p.z) + 13f) + 9f * k;
            World(Mathf.Lerp(0.985f, 0.995f, k), Quaternion.LookRotation(flyWay).eulerAngles.y + 60f, cityAt, 40f, dt);
            Fly(p, flyWay, 5f, 2.5f * Mathf.Sin(all * 1.1f));
            Fire(0.75f, dt, 0.35f);
            // (Until it is over the camera; then one looks after it a little.)
            float follow = Smooth(k * 1.15f);
            var roofs = cityAt - flyWay * 14f + Vector3.up * 9f;
            var see = Vector3.Lerp(roofs, p, Mathf.Lerp(0.45f, 0.95f, follow));
            var way = see - streetFrom;
            float pitch = Mathf.Min(74f, Mathf.Asin(Mathf.Clamp(way.normalized.y, -1f, 1f)) * Mathf.Rad2Deg), yaw = Quaternion.LookRotation(Flat(cityAt - flyWay * 14f - streetFrom)).eulerAngles.y;
            float turn = Mathf.DeltaAngle(yaw, Quaternion.LookRotation(Flat(way)).eulerAngles.y);
            game.cam.transform.SetPositionAndRotation(streetFrom, Quaternion.Euler(-pitch, yaw + Mathf.Clamp(turn, -45f, 45f), 0f));
            if (done == 0 && k > 0.35f) { done = 1; Play("Cheer", cityAt, 0.35f); }
        }

        /// From before and above: your city under it, and then the island, get smaller.
        void Above(float k, float dt)
        {
            float high = Mathf.Lerp(48f, 330f, k * k * 0.8f + 0.2f * k), on = Mathf.Lerp(10f, 120f, k);
            var p = cityAt + flyWay * on;
            p.y = high;
            var side = Vector3.Cross(Vector3.up, flyWay);
            World(0f, Quaternion.LookRotation(flyWay).eulerAngles.y + 60f, cityAt, 60f + high * 0.8f, dt);
            Fly(p, flyWay, 9f, 3f * Mathf.Sin(all * 0.9f));
            Fire(0.85f, dt, 0.3f);
            var from = p + flyWay * Mathf.Lerp(36f, 27f, k) + side * Mathf.Lerp(14f, 9f, k) + Vector3.up * Mathf.Lerp(24f, 46f, k);
            Look(from, p - flyWay * 9f - side * 6f - Vector3.up * 7f);
        }

        /// Nearly from straight above: all the islands, and then clouds.
        void High(float k, float dt)
        {
            float high = Mathf.Lerp(420f, 1500f, k);
            var p = Vector3.Lerp(cityAt + flyWay * 120f, Vector3.zero, Smooth(k * 1.2f));
            p.y = high;
            var side = Vector3.Cross(Vector3.up, flyWay);
            World(0f, Quaternion.LookRotation(flyWay).eulerAngles.y + 60f, Vector3.zero, high, dt);
            RenderSettings.fogStartDistance = 1200f;
            RenderSettings.fogEndDistance = 7000f;
            Fly(p, flyWay, 14f, 3f * Mathf.Sin(all * 0.9f));
            Fire(1f, dt, 0.3f);
            var from = p + flyWay * 9f + side * 3f + Vector3.up * 74f;
            Look(from, p - flyWay * 5f - side * 14f);
            // Clouds that it flies up through.
            float many = Mathf.Lerp(5f, 46f, Part(k, 0.25f, 0.85f));
            for (float n = many * dt; Puff.R(0f, 1f) < n; n--)
            {
                float a = Puff.R(0f, Mathf.PI * 2f), r = Puff.R(9f, 40f);
                Puff.Add(p + new Vector3(Mathf.Cos(a) * r, Puff.R(-8f, 26f), Mathf.Sin(a) * r), Vector3.down * Puff.R(20f, 45f), Puff.R(0.9f, 1.5f), 5f, Puff.R(12f, 20f), new Color(1f, 1f, 1f, 0.55f), 0f, 1f);
            }
        }

        /// The curve of the world, the sun behind its edge, and the ship on its way to the stars.
        void Curve(float t, float dt)
        {
            float gone = 1f - Mathf.Exp(-t * 0.16f), rise = Smooth(t / 9f);
            var o = space.position;
            game.day.sun.transform.rotation = Quaternion.Euler(26f, 312f, 0f);
            (game.day.sun.color, game.day.sun.intensity) = (new Color(1f, 0.93f, 0.84f), 2f);
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.36f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.32f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.62f, 0.42f, 0.62f);
            game.OutOfTheAir();
            game.cam.transform.SetPositionAndRotation(o, Quaternion.Euler(1.5f, 0f, 0f));
            (game.view.focus, game.view.distance) = (o, 60f);
            float edge = Mathf.Lerp(-34f, -46f, rise);
            ball.position = o + V(60f, edge - WorldBig, WorldFar);
            ballStuff.SetFloat("_Spin", 2.4f + all * 0.004f);
            ballStuff.SetVector("_Light", new Vector4(0.62f, 0.66f, 0.18f, 0f));
            // (It comes up half way behind the edge.)
            sun.position = o + V(205f, (edge - 18f) * 1.22f + Mathf.Lerp(-34f, 7f, Smooth(t / 6f)), WorldFar + 60f);
            sun.localScale = Vector3.one * 190f;
            // (To the right, where the card leaves room.)
            var at = o + Vector3.Lerp(V(4f, -8f, 28f), V(24f, 3f, 78f), gone) + V(0f, 0.3f * Mathf.Sin(all * 0.8f), 0f);
            Ship.transform.SetPositionAndRotation(at, Quaternion.LookRotation(V(0.62f, 0.3f, 0.95f)) * Quaternion.Euler(0f, 0f, -11f + 3f * Mathf.Sin(all * 0.6f)));
            Ship.Burn(0.85f, all, dt, game.cam, 1f);
            Firelight.Dark();
            Puff.Step(dt);
        }

        // ---------- Over ----------

        /// Down again: you go on playing.
        void End()
        {
            if (over) return;
            over = true;
            Puff.Clear();
            Firelight.Dark();
            (game.cam.fieldOfView, game.cam.nearClipPlane, game.cam.farClipPlane, game.cam.clearFlags) = (wide, near, far, clear);
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            var sun_ = game.day.sun.transform;
            sun_.rotation = Quaternion.Euler(sun_.eulerAngles.x, sunYaw, 0f);
            game.day.Apply();
            yard.Back();
            then();
        }

        void OnDestroy() { if (ballStuff != null) CellAssets.Kill(ballStuff); }
    }
}
