using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Menu;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.WarStage
{
    /// How the war stage ends, once all four islands are settled and you are home. It is the other half of the story it began with:
    /// the families that sailed away long ago come back. The tribes you beat lay down their guns and fly your flag, those you made
    /// peace with jump for joy; at night all of them dance round one fire; then boats go to and fro between the islands, and a card
    /// says what comes next. From there you can go on playing.
    public partial class SailingStory
    {
        /// It is the end that is told, not the beginning.
        public bool ending;
        public bool CardShowing { get; private set; }
        public RectTransform card;
        public Text title, about;
        public Button laterButton, goOnButton, menuButton;
        public CreatorMusic music;
        /// The chiefs, and the ones who come with them (the first of each raft is a chief).
        public readonly List<Transform> homeRafts = new List<Transform>();
        public readonly List<Figure> guests = new List<Figure>();
        public Transform bonfire;
        readonly Transform[] cloths = new Transform[5], poles = new Transform[5];
        /// Where a gun was when it was let go.
        readonly Dictionary<Figure, (Vector3 at, Quaternion turn)> dropped = new Dictionary<Figure, (Vector3, Quaternion)>();
        bool ashore, flagHeard;

        /// The middle of the dance on your beach, and its two rings.
        const float FireZ = -8.5f, Inner = 4.1f, Outer = 7.1f;

        /// How things stand with a tribe (as in Town.Save: 1 peace, 2 beaten). Only looked at: as it goes best.
        public bool Friends(int tribe)
        {
            int state = game.data.war.TownOf(tribe == 4 ? 0 : tribe).state;
            return state == 1 || state == 0 && !Loves(tribe);
        }
        static readonly int[] Tribes = { Kin.Walls, Kin.Guns, Kin.Best, 4 };

        public string Summary
        {
            get
            {
                int friends = Tribes.Count(Friends);
                return friends == 0 ? "All four towns gave up." : friends == 1 ? "One town made peace,\nand three gave up." : friends == 2 ? "Two towns made peace,\nand two gave up." : "The towns made peace.";
            }
        }

        // ---------- Who is in it ----------

        void MakeHomecoming()
        {
            var war = game.data.war;
            var home = sets[0];
            you = Make(home, war.chief, TribeDress.Home, colours[0], true, 0f, -2.2f, 0f);
            foreach (var (x, z, yaw) in new[] { (1.9f, -1.7f, -8f), (-4.4f, -1.2f, 16f), (4.6f, -3.2f, -14f) }) wavers.Add(Make(home, war.chief, TribeDress.Home, colours[0], false, x, z, yaw));
            for (int i = 1; i < 5; i++)
            {
                int style = Mathf.Clamp(i == 4 ? war.town.tribe.hut : war.isles[i - 1].tribe.hut, 0, 3);
                var d = Kin.Of(war.chief, Of(i), colours[i]);
                var raft = StrangerHuts.Raft(home.root, colours[i]);
                raft.name = "raft that comes home";
                homeRafts.Add(raft);
                foreach (int k in new[] { 0, 3, 4 })
                {
                    var f = Make(home, d, style, colours[i], k == 0, 0f, 0f, 0f);
                    f.at = StrangerHuts.Places[k] + new Vector3(0f, 0f, k == 0 ? -0.4f : 0f);
                    f.phase = i * 1.7f + k;
                    f.root.SetParent(raft, false);
                    guests.Add(f);
                }

                // On their own beach.
                var s = sets[i];
                s.hutNow = new GameObject("hut now").transform;
                s.hutNow.SetParent(s.root, false);
                s.hutNow.SetPositionAndRotation(s.On(-6.2f, -9.5f) + Vector3.down * 0.12f, s.Facing(24f));
                StrangerHuts.Hut(style, s.hutNow, colours[i]);
                Campfire(s);
                Bunting(s, colours[i]);
                GunDesign Gun(int n) => Loves(i) ? GunDesign.Ready(n % 2 == 1 ? GunType.Pistol : i == Kin.Guns ? GunType.Shotgun : GunType.Sniper, colours[i]) : null;
                years[i] = new List<Figure> { Make(s, d, style, colours[i], true, 0f, -3f, 14f, Gun(0)) };
                crowd[i] = new List<Figure>();
                foreach (var (x, z, yaw) in new[] { (-3.2f, -4.4f, 30f), (3.3f, -4.6f, -22f), (-1.6f, -6.6f, 14f), (1.9f, -6.9f, -6f) }) crowd[i].Add(Make(s, d, style, colours[i], false, x, z, yaw, Gun(crowd[i].Count)));
                if (Friends(i)) continue;
                poles[i] = new GameObject("your flag").transform;
                poles[i].SetParent(s.root, false);
                poles[i].SetPositionAndRotation(s.On(-2.2f, -4.4f), s.Facing(170f));
                Camps.Part(poles[i], "story pole", new Color(0.36f, 0.24f, 0.19f), m => StrangerHuts.Stick(m, Vector3.down * 0.5f, new Vector3(0f, 3.5f, 0f), 0.1f, 0.07f));
                cloths[i] = new GameObject("cloth holder").transform;
                cloths[i].SetParent(poles[i], false);
                Camps.Cloth(cloths[i], colours[0]);
            }

            bonfire = new GameObject("bonfire").transform;
            bonfire.SetParent(home.root, false);
            bonfire.position = home.On(0f, FireZ);
            Camps.Part(bonfire, "logs bonfire", StrangerHuts.Log, b =>
            {
                for (int k = 0; k < 9; k++)
                {
                    var d = Quaternion.Euler(0f, k * 40f, 0f) * Vector3.forward;
                    StrangerHuts.Stick(b, d * 1.15f + Vector3.down * 0.15f, d * 0.12f + Vector3.up * 1.5f, 0.13f, 0.09f);
                }
            });
            home.flames = Firelight.Flames(bonfire);
            home.flames.position = bonfire.position + Vector3.up * 0.25f;
        }

        void MakeCard()
        {
            card = UiKit.Box(canvas.transform, "Card", UiKit.Panel, UiKit.Round).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, -250f), new Vector2(496f, 250f));
            title = UiKit.Label(card, "The war is over", 36, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -96f), new Vector2(-14f, -24f));
            about = UiKit.Label(card, Summary + "\nWhat will become of you all?", 24, UiKit.Ink, TextAnchor.MiddleCenter);
            about.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -210f), new Vector2(-14f, -100f));
            laterButton = UiKit.Btn(card, "many years later", "Many years later", 24, UiKit.Accent, UiKit.AccentInk, () => { if (CardShowing) game.ToModern(); });
            ((RectTransform)laterButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 182f), new Vector2(190f, 248f));
            goOnButton = UiKit.Btn(card, "keep playing", "Keep playing", 24, UiKit.ButtonBg, UiKit.Ink, () => { if (CardShowing) Finish(); });
            ((RectTransform)goOnButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 104f), new Vector2(190f, 170f));
            menuButton = UiKit.Btn(card, "main menu", "Main menu", 24, UiKit.ButtonBg, UiKit.Ink, () => { if (CardShowing) game.ToMenu(); });
            ((RectTransform)menuButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 26f), new Vector2(190f, 92f));
            foreach (var b in new[] { laterButton, goOnButton, menuButton }) b.navigation = new Navigation { mode = Navigation.Mode.None };
            card.gameObject.SetActive(false);
            // The song of the fire dance. (It fades out when it is all over.)
            music = game.gameObject.AddComponent<CreatorMusic>();
            music.Build(MenuSounds.DanceTuneName, MenuSounds.DanceMusicBase);
            music.isOpen = () => !done && shot >= Shot.Feast;
        }

        void ShowCard()
        {
            CardShowing = true;
            clock = Mathf.Max(clock, EndsAfter);
            shot = Shot.Together;
            skip.Reset();
            words.text = "";
            fade.color = Color.clear;
            card.gameObject.SetActive(true);
            UiKit.EnsureEventSystem();
            game.Ended();
        }

        // ---------- The pictures ----------

        void ShowEnding(float t, float dt)
        {
            int beach = shot switch { Shot.WallsEnd => 1, Shot.GunsEnd => 2, Shot.BestEnd => 3, Shot.VillageEnd => 4, Shot.Together => -1, _ => 0 };
            for (int i = 0; i < sets.Count; i++) if (sets[i].root.gameObject.activeSelf != (i == beach)) sets[i].root.gameObject.SetActive(i == beach);
            if (map.gameObject.activeSelf != (beach < 0)) map.gameObject.SetActive(beach < 0);
            float slow = Smooth(t / Lasts[(int)shot]);
            if (beach > 0) Settled(beach, t, dt, slow);
            else if (beach < 0) Together(t, dt);
            else if (shot == Shot.Return) Return(t, dt, slow);
            else Feast(t, dt, slow);
        }

        /// They sail in towards your beach, and everybody waves.
        void Return(float t, float dt, float slow)
        {
            var home = sets[0];
            Light(0.585f);
            Firelight.Shine(home.shore, 1f, Color.clear);
            bonfire.gameObject.SetActive(false);
            float near = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 6.2f), 1.7f);
            for (int i = 0; i < homeRafts.Count; i++)
            {
                Float(home, homeRafts[i], new[] { -4.2f, 5.6f, -13.5f, 15f }[i], Mathf.Lerp(new[] { 36f, 41f, 46f, 50f }[i], new[] { 11.5f, 14f, 16.5f, 19f }[i], near), 180f, 1.1f);
                if (near < 0.93f) Wake(homeRafts[i], dt, 1.2f);
            }
            foreach (var f in Dancers) f.sings = true;
            foreach (var f in guests) Aboard(f, dt, true);
            Stand(home, you, dt, Mathf.Abs(Mathf.Sin(clock * 5f)) * 0.32f * Part(t, 2.2f, 2.8f), true, 8f);
            foreach (var w in wavers) Stand(home, w, dt, Mathf.Abs(Mathf.Sin(clock * 5.4f + w.phase)) * 0.26f, w != wavers[1]);
            Look(home, Vector3.Lerp(V(2.6f, 1.9f, -7.4f), V(4.2f, 3.6f, -10.4f), slow), Vector3.Lerp(V(-0.4f, 1.8f, 8f), V(-0.2f, 1.7f, 10f), slow), 48f);
        }

        /// On their own beach: they lay down what guns they have and your flag goes up, or they jump for joy.
        void Settled(int i, float t, float dt, float slow)
        {
            var s = sets[i];
            Light(0.03f);
            Fire(s, 1f);
            if (t < 0.1f) flagHeard = false;
            bool friends = Friends(i);
            var all = years[i].Concat(crowd[i]).ToList();
            float glad = friends ? Part(t, 0.2f, 0.5f) : 0.55f * Part(t, 1.7f, 2.1f);
            for (int j = 0; j < all.Count; j++)
            {
                var f = all[j];
                f.sings = glad > 0f;
                Stand(s, f, dt, Mathf.Abs(Mathf.Sin(clock * 5.3f + j * 0.9f)) * 0.55f * glad, glad > 0f && j % 2 == 0, 10f * Mathf.Sin(clock * 3.4f + j) * glad);
                // Down with it, one after the other.
                if (f.gun != null && t >= 0.45f + j * 0.16f) LayDown(s, f, j, Mathf.Clamp01((t - 0.45f - j * 0.16f) / 0.45f));
            }
            if (!friends)
            {
                float up = Smooth(Part(t, 0.5f, 1.9f));
                cloths[i].localPosition = Vector3.up * Mathf.Lerp(0.9f, 2.95f, up);
                cloths[i].localRotation = Quaternion.Euler(0f, 9f * Mathf.Sin(clock * 2.6f), 3f * Mathf.Sin(clock * 4.1f));
            }
            if (!flagHeard && t >= 0.4f)
            {
                flagHeard = true;
                game.noises.Play(friends ? Noise.Cheer : Noise.Flag);
            }
            if (glad > 0.3f) Bits(s, friends ? colours[i] : colours[0], dt);
            Look(s, Vector3.Lerp(V(4.4f, 1.9f, 4.4f), V(2f, 2.2f, 4.5f), slow), V(-0.6f, 1.6f, -4f), 52f);
        }

        /// Its gun goes from its shoulder down to the sand before it.
        void LayDown(Set s, Figure f, int j, float k)
        {
            if (!dropped.TryGetValue(f, out var was))
            {
                dropped[f] = was = (f.gun.position, f.gun.rotation);
                f.gun.SetParent(s.root, true);
            }
            var lies = s.On(f.at.x + 0.45f, f.at.z + 1.5f) + Vector3.up * 0.07f;
            var turn = s.Facing(70f + j * 47f) * Quaternion.Euler(0f, 0f, 90f);
            f.gun.SetPositionAndRotation(Vector3.Lerp(was.at, lies, Smooth(k)) + Vector3.up * (0.35f * Mathf.Sin(k * Mathf.PI)), Quaternion.Slerp(was.turn, turn, Smooth(k)));
        }

        /// Bits of coloured cloth in the air.
        void Bits(Set s, Color colour, float dt)
        {
            var puffs = game.look.puffs;
            for (foam += dt * 26f; foam > 1f; foam--)
                puffs.Add(s.On(puffs.R(-5f, 5f), puffs.R(-7f, 0f)) + Vector3.up * puffs.R(3.4f, 4.6f), new Vector3(puffs.R(-0.6f, 0.6f), puffs.R(-0.4f, 0.4f), puffs.R(-0.6f, 0.6f)), puffs.R(1.4f, 2.4f), 0.09f, 0.08f, puffs.R(0f, 1f) < 0.5f ? colour : new Color(1f, 0.84f, 0.4f), 1.2f);
        }

        /// Everybody who dances: you and the four chiefs near the fire, all the others round them.
        public IEnumerable<Figure> Dancers => guests.Where((_, i) => i % 3 == 0).Prepend(you).Concat(wavers).Concat(guests.Where((_, i) => i % 3 != 0));

        void Feast(float t, float dt, float slow)
        {
            var home = sets[0];
            Light(0.665f);
            bonfire.gameObject.SetActive(true);
            if (!ashore)
            {
                ashore = true;
                foreach (var f in guests)
                {
                    f.root.SetParent(home.root, true);
                    f.body.groundAt = q => Mathf.Max(Island.Height(q.x, q.z), -5f);
                }
            }
            for (int i = 0; i < homeRafts.Count; i++) Float(home, homeRafts[i], new[] { -7f, 7.5f, -14f, 15f }[i], 9.5f + i, 170f + i * 9f, 0.5f);
            int n = 0;
            foreach (var f in Dancers)
            {
                bool inner = n < 5;
                float round = inner ? 5f : 11f, a = ((inner ? n : n - 5) / round * 360f + (inner ? 9f : -7f) * clock) * Mathf.Deg2Rad, r = inner ? Inner : Outer;
                f.at = V(Mathf.Cos(a) * r, 0f, FireZ + Mathf.Sin(a) * r);
                // (Towards the fire, swinging to and fro with the song.)
                f.yaw = Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg;
                float beat = t * FireParty.Tempo + (n % 2) * 0.5f;
                Stand(home, f, dt, Mathf.Abs(Mathf.Sin(beat * Mathf.PI)) * 0.42f, n % 3 == 0, 16f * Mathf.Sin(beat * Mathf.PI));
                n++;
            }
            Firelight.Flicker(home.flames, clock, 2.3f);
            Firelight.Shine(bonfire.position + Vector3.up * 2f, 30f, Firelight.Colour.linear * (3.4f * (1f + 0.09f * Mathf.Sin(clock * 9f) + 0.06f * Mathf.Sin(clock * 15f))));
            var puffs = game.look.puffs;
            if (puffs.R(0f, 1f) < dt * 24f) puffs.Add(bonfire.position + new Vector3(puffs.R(-0.6f, 0.6f), puffs.R(1.2f, 2.2f), puffs.R(-0.6f, 0.6f)), new Vector3(puffs.R(-0.7f, 0.7f), puffs.R(2f, 4.4f), puffs.R(-0.7f, 0.7f)), puffs.R(1.2f, 2.4f), 0.06f, 0.02f, new Color(1f, 0.62f, 0.2f, 1f), -0.4f, 1f);
            Look(home, Vector3.Lerp(V(10.5f, 3.4f, 1.5f), V(4f, 8.2f, 5.5f), slow), V(0f, 1.3f, FireZ), 50f);
        }

        /// How wide the four islands are together, with some sea round them.
        const float AllIslands = 54f;

        /// Boats go to and fro between the four islands.
        void Together(float t, float dt)
        {
            Light(0.02f);
            for (int i = 0; i < toyBoats.Count; i++)
            {
                float go = Mathf.Repeat(t * 0.13f + i * 0.31f, 2f);
                bool back = go > 1f;
                float on = Smooth(back ? 2f - go : go);
                var way = (OnWay(i + 1, Mathf.Min(1f, on + 0.02f)) - OnWay(i + 1, Mathf.Max(0f, on - 0.02f))) * (back ? -1f : 1f);
                toyBoats[i].localPosition = OnWay(i + 1, on) + Vector3.up * (0.05f + 0.03f * Mathf.Sin(clock * 2.1f + i));
                toyBoats[i].localRotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(clock * 1.5f + i));
                toyBoats[i].localScale = Vector3.one * 0.26f;
            }
            foreach (var hut in toyHuts) hut.localScale = Vector3.one * 0.42f;
            foreach (var (dot, _, _) in dots) dot.localScale = Vector3.one;
            // Higher and higher; with the card on the left the islands are to the right of it.
            float s = Smooth(t / 7f), aside = CardShowing ? Smooth((clock - EndsAfter) / 0.9f) : 0f;
            Vector3 eye = Vector3.Lerp(V(0.5f, 9f, -13f), V(1.5f, 22f, -18f), s), see = Vector3.Lerp(V(0f, 0f, 4f), V(1.5f, 0f, 9f), s);
            if (aside > 0f)
            {
                // (So far away that all of them fit in what the card leaves free, however wide the screen is.)
                float taken = Mathf.Min(0.7f, card.offsetMax.x / Mathf.Max(1f, ((RectTransform)canvas.transform).rect.width));
                float wide = AllIslands / (1f - taken), far = Mathf.Max(38f, wide / (2f * Mathf.Tan(24f * Mathf.Deg2Rad) * game.cam.aspect));
                var there = V(2.7f - wide * taken * 0.5f, 0f, 9f);
                see = Vector3.Lerp(see, there, aside);
                eye = Vector3.Lerp(eye, there + V(0f, 0.63f, -0.776f).normalized * far, aside);
            }
            eye = map.TransformPoint(eye);
            see = map.TransformPoint(see);
            game.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(see - eye));
            game.cam.fieldOfView = 48f;
        }
    }
}
