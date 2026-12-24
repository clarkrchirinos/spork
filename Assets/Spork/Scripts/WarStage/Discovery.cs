using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.WarStage
{
    /// How the war stage begins. The chief bangs rocks together over a heap of grey powder, until it catches; outside, the
    /// explosion comes out of the windows and the door; inside again, the hut and the chief are black with soot, and a light bulb
    /// appears above its head. Then a card, which leads to the gun maker. Holding any key skips to the card.
    public class Discovery : MonoBehaviour
    {
        public enum Phase { None, Powder, Blast, Black, Card }
        /// What it holds the rocks with.
        public enum Grip { Arms, FrontFeet, Mouth }

        public const float PowderTime = 9f, BlastTime = 6.8f, BlackTime = 8.4f;
        /// When the rocks meet: twice softly, three times hard. The last one lights it.
        public static readonly float[] Bangs = { 1.9f, 2.8f, 5.2f, 5.9f, 6.6f };
        const int Soft = 2;
        public static float Caught => Bangs[Bangs.Length - 1];
        /// In the second scene: when it goes off. In the third: when its eyes open, when it coughs, when it has its idea.
        public const float Boom = 1.5f, Wake = 1.2f, IdeaAt = 4.6f;
        public static readonly float[] Coughs = { 2.7f, 3.14f };
        public const string Title = "Black powder!", Words = "Your chief has a very bright idea.\nIt wants to build a gun!";
        /// The room is this high above the island.
        const float RoomHigh = 300f;
        /// How tall and how long the chief is made for the room.
        const float ChiefTall = 1.3f, ChiefLong = 1.9f;

        public Phase phase;
        public float clock;
        public Canvas canvas;
        public Image fade;
        public HoldToSkip skip;
        public RectTransform card;
        public Text title, words;
        public Button makeButton, menuButton, villageButton;
        public bool CardShowing => phase == Phase.Card;

        public PowderHut.Room room;
        public PowderHut.Outside hut;
        public CreatureBody chief;
        public Transform headdress, dress;
        public Grip grip;
        /// Everything in the room and the chief are black.
        public bool Black { get; private set; }
        /// How far the bulb has popped up (1: it is there; a little more while it springs).
        public float Bulb { get; private set; }
        /// How far apart the two rocks are now, and where they meet.
        public float Apart { get; private set; }
        public Vector3 Heap { get; private set; }

        /// Somebody of the village who sees it.
        public class Folk
        {
            public CreatureBody body;
            public Vector3 at, home;
            public Quaternion turn;
            public float delay, hop, since = 99f;
            /// In a hut, while the village is attacked.
            public bool hidden;
        }
        public readonly List<Folk> folk = new List<Folk>();

        WarStageGame game;
        Transform fires;
        readonly List<Transform> flames = new List<Transform>();
        float all, scale, chestY, leanMost, nodMost, highest;
        Vector3 chiefAt, headAt;
        readonly Dictionary<Transform, (Vector3 at, Quaternion turn)> rest = new Dictionary<Transform, (Vector3, Quaternion)>();
        Vector3 eyeWay;

        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        Puffs Puff => game.look.puffs;

        // ---------- Setting up ----------

        public void Init(WarStageGame g)
        {
            game = g;
            var host = new GameObject("Discovery screen");
            host.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            skip = new HoldToSkip(canvas.transform);
            card = UiKit.Box(canvas.transform, "Card", UiKit.Panel, UiKit.Round).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, -250f), new Vector2(496f, 250f));
            title = UiKit.Label(card, Title, 36, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -96f), new Vector2(-14f, -24f));
            words = UiKit.Label(card, Words, 24, UiKit.Ink, TextAnchor.MiddleCenter);
            words.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -222f), new Vector2(-14f, -100f));
            makeButton = UiKit.Btn(card, "make", "Make your gun", 24, UiKit.Accent, UiKit.AccentInk, () => { if (CardShowing) game.OpenMaker(); });
            ((RectTransform)makeButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 182f), new Vector2(190f, 248f));
            menuButton = UiKit.Btn(card, "main menu", "Main menu", 24, UiKit.ButtonBg, UiKit.Ink, () => { if (CardShowing) game.ToMenu(); });
            ((RectTransform)menuButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 104f), new Vector2(190f, 170f));
            villageButton = UiKit.Btn(card, "village", "Back to my village", 24, UiKit.ButtonBg, UiKit.Ink, () => { if (CardShowing) game.ToVillage(); });
            ((RectTransform)villageButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 26f), new Vector2(190f, 92f));
            foreach (var b in new[] { makeButton, menuButton, villageButton }) b.navigation = new Navigation { mode = Navigation.Mode.None };
            card.gameObject.SetActive(false);
        }

        /// seen: it was all seen before, so only the card shows.
        public void Begin(bool seen)
        {
            villageButton.gameObject.SetActive(game.HasVillage);
            hut = PowderHut.MakeOutside(game.transform, game.Colour);
            hut.root.SetPositionAndRotation(game.hutAt, game.hutTurn);
            room = PowderHut.MakeRoom(transform, game.Colour);
            room.root.position = new Vector3(game.hutAt.x, RoomHigh, game.hutAt.z);
            fires = new GameObject("blast").transform;
            fires.SetParent(transform, false);
            foreach (var _ in hut.openings) { var f = Firelight.Flames(fires); f.gameObject.SetActive(false); flames.Add(f); }
            foreach (var t in room.loose.Append(room.lantern).Append(room.table)) rest[t] = (t.localPosition, t.localRotation);
            MakeChief();
            FindView();
            MakeFolk();
            all = 0f;
            skip.Reset();
            if (seen) ShowCard();
            else Next(Phase.Powder);
            Pose(0f);
        }

        /// How tall the chief really is, outside.
        public float ChiefHeight => chief.Height;

        void MakeChief()
        {
            var go = new GameObject("chief");
            go.transform.SetParent(room.root, false);
            chief = go.AddComponent<CreatureBody>();
            chief.Build(game.data.war.chief);
            headdress = Headdress.Put(chief, game.Colour, TribeDress.Home);
            dress = TribeDress.Put(chief, TribeDress.Home, game.Colour);
            scale = Mathf.Min(ChiefTall / Mathf.Max(0.2f, chief.Height), ChiefLong / Mathf.Max(0.2f, chief.Skin.Length));
            go.transform.localScale = Vector3.one * scale;
            Hold();
        }

        CreatureLeg[] front;
        readonly Transform[] arms = new Transform[2];

        /// Works out what it holds the rocks with, how high the table has to be and where it stands behind it.
        void Hold()
        {
            var d = chief.design;
            arms[0] = arms[1] = null;
            foreach (var p in d.parts)
                if (CreaturePartCatalog.Get(p.id)?.grab == true && Mathf.Abs(Mathf.DeltaAngle(0f, p.around)) is > 5f and < 175f)
                {
                    int k = Mathf.DeltaAngle(0f, p.around) > 0f ? 0 : 1;
                    if (arms[k] == null) arms[k] = chief.PartModel(p.uid).Find("swing");
                }
            var pairs = d.legs.Where(l => !l.Left && d.FindLeg(l.pairUid) != null).OrderByDescending(l => l.along).ToList();
            front = pairs.Count >= 2 ? new[] { pairs[0], d.FindLeg(pairs[0].pairUid) } : null;
            grip = arms[0] != null && arms[1] != null ? Grip.Arms : front != null ? Grip.FrontFeet : Grip.Mouth;
            leanMost = grip == Grip.FrontFeet ? -32f : grip == Grip.Arms ? -20f : d.legs.Count > 0 ? 6f : 22f;
            // (Its front half bends down again, so that it looks at what it does.)
            nodMost = grip == Grip.FrontFeet ? 50f : grip == Grip.Arms ? 18f : 38f;
            var t = chief.transform;
            t.localPosition = Vector3.zero;
            void Try() { chief.lean = new Vector3(leanMost, 0f, 0f); chief.nod = nodMost; chief.Animate(0f); }
            Try();
            // (Its mouth comes down to the table, not to the floor.)
            while (grip == Grip.Mouth && leanMost > -20f && room.root.InverseTransformPoint(chief.MouthPoint).y < 0.5f) { leanMost -= 2f; Try(); }
            highest = Top(out _);
            // Where it can hold them, seen from its own middle.
            float reach, ahead;
            Vector3 from;
            if (grip == Grip.Mouth)
            {
                from = room.root.InverseTransformPoint(chief.MouthPoint);
                chestY = Mathf.Clamp(from.y - 0.14f, 0.3f, 1.2f);
                ahead = from.z;
            }
            else
            {
                if (grip == Grip.Arms)
                {
                    from = room.root.InverseTransformPoint((arms[0].position + arms[1].position) * 0.5f);
                    reach = Vector3.Distance(arms[0].position, arms[0].Find("hand").position) * 1.45f;
                }
                else
                {
                    from = room.root.InverseTransformPoint((chief.LegJoints(front[0].uid).hip + chief.LegJoints(front[1].uid).hip) * 0.5f);
                    reach = front[0].Reach * scale * 0.93f;
                }
                chestY = Mathf.Clamp(from.y - 0.12f, 0.42f, 0.95f);
                float down = from.y - chestY;
                ahead = from.z + Mathf.Max(0.12f, Mathf.Sqrt(Mathf.Max(0f, reach * reach - down * down)) - 0.1f);
            }
            Heap = new Vector3(0f, chestY, 0.05f);
            chiefAt = new Vector3(0f, 0f, Heap.z - ahead);
            t.localPosition = chiefAt;
            // (The rocks meet just above the powder.)
            float top = chestY - (grip == Grip.Mouth ? 0.18f : 0.22f);
            room.table.localScale = new Vector3(1f, top, 1f);
            room.table.localPosition = new Vector3(Heap.x, 0f, Heap.z);
            room.heap.localPosition = new Vector3(Heap.x, top, Heap.z);
            rest[room.table] = (room.table.localPosition, Quaternion.identity);
            chief.holds = grip != Grip.FrontFeet ? null : l =>
            {
                if (!holding || l.uid != front[0].uid && l.uid != front[1].uid) return null;
                float s = l.Left ? -1f : 1f;
                var rock = room.rocks[l.Left ? 1 : 0].position;
                return (rock + new Vector3(s * 0.13f, 0.01f, -0.03f), Quaternion.Euler(0f, 0f, s * -72f));
            };
            chief.lean = Vector3.zero;
            chief.nod = 0f;
            chief.Animate(0f);
        }

        /// The others stand round the fire, some of them near the hut, and out of the way of the camera.
        void MakeFolk()
        {
            var looks = game.data.creature;
            int many = Mathf.Clamp(game.Others, 4, 11);
            Vector3 fire = game.fireAt, from = Eye(eyeWay, ViewFar);
            for (int i = 0, tries = 0; folk.Count < many && tries < 90; tries++, i++)
            {
                // (Every other one where it can be seen, on both sides of the hut.)
                bool near = i % 2 == 0;
                var seen = Quaternion.Euler(0f, (i % 4 == 0 ? 1f : -1f) * (21f + i * 5 % 13), 0f) * -eyeWay;
                var p = near ? from + seen * (6.5f + i * 7 % 6) : fire + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (2.9f + 0.5f * (i % 3));
                p = game.Ground(p);
                // Nobody stands before the lens, or on its way in at the door.
                Vector3 off = p - game.Ground(from), door = p - game.hutAt, ahead = game.hutTurn * Vector3.forward;
                if (off.magnitude < 4f || off.magnitude < ViewFar + 1f && Vector3.Angle(Vector3.ProjectOnPlane(off, Vector3.up), -eyeWay) < 20f) continue;
                if (Vector3.Dot(door, ahead) > 0f && Vector3.Cross(ahead, Vector3.ProjectOnPlane(door, Vector3.up)).magnitude < 2f && door.magnitude < 8f) continue;
                if (!game.Free(p, 0.8f) || folk.Exists(f => (f.at - p).magnitude < 2.3f) || (p - game.hutAt).magnitude < 4.2f) continue;
                var go = new GameObject("villager");
                go.transform.SetParent(transform, false);
                var b = go.AddComponent<CreatureBody>();
                CellAssets.shareTints = true;
                try { b.Build(looks); }
                finally { CellAssets.shareTints = false; }
                TribeDress.Put(b, TribeDress.Home, game.Colour);
                b.groundAt = q => Island.Height(q.x, q.z);
                var to = Vector3.ProjectOnPlane(fire - p, Vector3.up);
                var turn = Quaternion.LookRotation(near ? Vector3.ProjectOnPlane(p - game.hutAt, Vector3.up) : to);
                go.transform.SetPositionAndRotation(p, turn);
                folk.Add(new Folk { body = b, at = p, home = p, turn = turn, delay = 0.05f + 0.07f * (folk.Count * 3 % 5), hop = 0.7f + 0.25f * (folk.Count % 3) });
            }
        }

        const float ViewFar = 11f, ViewHigh = 2.7f;

        /// The side from which the door and the windows can be seen best, with nothing in between.
        void FindView()
        {
            float least = float.MaxValue;
            for (float turn = -75f; turn <= 75f; turn += 5f)
            {
                var way = game.hutTurn * Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                var eye = Eye(way, ViewFar);
                // (Best a little to the side where the shed isn't.)
                float bad = Mathf.Abs(turn + 28f) * 0.05f + Mathf.Abs(eye.y - game.hutAt.y - ViewHigh) * 1.5f;
                for (float k = 0f; k < 0.8f; k += 0.05f)
                {
                    var q = Vector3.Lerp(eye, game.hutAt + Vector3.up * 1.2f, k);
                    if (game.island.InObstacle(q, k < 0.4f ? 2.6f : 0.7f, out _)) bad += 3f;
                    if (Island.Height(q.x, q.z) > q.y - 0.4f) bad += 3f;
                    if ((game.Ground(q) - game.fireAt).magnitude < 2f) bad += 2f;
                }
                if (bad < least) (least, eyeWay) = (bad, way);
            }
        }

        Vector3 Eye(Vector3 way, float far)
        {
            var p = game.hutAt + way * far;
            p.y = Mathf.Max(game.hutAt.y + ViewHigh, Island.Height(p.x, p.z) + 1.5f);
            return p;
        }

        // ---------- Every moment ----------

        void Next(Phase p)
        {
            phase = p;
            clock = 0f;
            done = 0;
            if (p == Phase.Black) Blacken();
        }

        /// How many of this scene's bangs, puffs and coughs have been.
        int done;
        bool holding;

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        public void Step(float dt, bool held)
        {
            if (phase == Phase.None) return;
            clock += dt;
            all += dt;
            if (phase < Phase.Card && skip.Step(dt, held)) { game.noises.Hush(); ShowCard(); Pose(dt); return; }
            if (phase == Phase.Powder && clock >= PowderTime) Next(Phase.Blast);
            else if (phase == Phase.Blast && clock >= BlastTime) Next(Phase.Black);
            else if (phase == Phase.Black && clock >= BlackTime) ShowCard();
            Pose(dt);
        }

        void Blacken()
        {
            if (Black) return;
            Black = true;
            Puff.Clear();
            PowderHut.Soot(room.root, 1f);
            // Thrown about: jars over, the lantern out, the table askew, the crown not quite straight, and no powder left.
            for (int i = 0; i < room.loose.Count; i++)
            {
                var t = room.loose[i];
                if (i % 3 == 1) continue;
                t.localRotation = Quaternion.Euler(0f, i * 70f, i % 2 == 0 ? 84f : -80f);
                t.localPosition += Vector3.up * 0.1f;
            }
            PowderHut.Paint(room.lamp, new Color(0.03f, 0.03f, 0.03f));
            room.heap.gameObject.SetActive(false);
            room.table.localPosition = new Vector3(-0.8f, 0.5f, 0.3f);
            room.table.localRotation = Quaternion.Euler(0f, 24f, 80f);
            headdress.localRotation = Quaternion.Euler(0f, 0f, 9f);
            float s = grip == Grip.Mouth ? 0.5f : 0.75f;
            room.rocks[0].localPosition = new Vector3(s, 0.1f, 0.55f);
            room.rocks[1].localPosition = new Vector3(-s - 0.15f, 0.1f, 0.35f);
        }

        void ShowCard()
        {
            Next(Phase.Card);
            Blacken();
            skip.Reset();
            card.gameObject.SetActive(true);
            UiKit.EnsureEventSystem();
            game.Discovered();
        }

        void Pose(float dt)
        {
            bool inside = phase != Phase.Blast;
            game.Light(inside ? phase == Phase.Powder ? 0.5f : Mathf.Lerp(1f, 0.55f, Bulb) : 1f);
            if (room.root.gameObject.activeSelf != inside) room.root.gameObject.SetActive(inside);
            if (phase == Phase.Powder) Powder(dt);
            else if (phase == Phase.Blast) Blast(dt);
            else Idea(dt, phase == Phase.Card ? BlackTime + clock : clock);
        }

        // ---------- The rocks and the powder ----------

        /// How far apart the rocks are (0: they meet), and how hard it is banging.
        static (float apart, float hard) Swing(float t)
        {
            float apart = 1f;
            int next = 0;
            for (int i = 0; i < Bangs.Length; i++)
            {
                float d = t - Bangs[i];
                if (d > 0f) next = Mathf.Min(i + 1, Bangs.Length - 1);
                // Slowly back, and quickly together.
                apart = Mathf.Min(apart, d < 0f ? Mathf.Pow(Mathf.Clamp01(-d / 0.2f), 1.4f) : Smooth(d / 0.38f));
            }
            return (apart, next < Soft ? 0.55f : 1f);
        }

        void Powder(float dt)
        {
            float t = clock;
            holding = true;
            var (apart, hard) = Swing(t);
            Apart = apart * hard;
            float fizz = Part(t, Caught, PowderTime);
            // It stops in between and tilts its head: why doesn't it do anything?
            float puzzled = Smooth((t - 3.35f) / 0.35f) * (1f - Smooth((t - 4.5f) / 0.35f));
            // When it catches it leans back and stares.
            float back = Smooth((t - Caught - 0.35f) / 0.4f);
            bool legs = chief.design.legs.Count > 0;
            float up = grip == Grip.Mouth ? leanMost - (legs ? 10f : 26f) * hard * apart : leanMost - 7f * hard * apart;
            chief.nod = (grip == Grip.Mouth ? nodMost * (1f - 0.75f * hard * apart) : nodMost - 6f * hard * apart) - 22f * puzzled * (grip == Grip.Mouth ? 0f : 1f) - 14f * back;
            chief.lean = new Vector3(up - 9f * back, -5f * puzzled, 17f * puzzled + 1.6f * back * Mathf.Sin(t * 47f));
            chief.transform.localPosition = chiefAt + new Vector3(0f, 0f, -0.16f * back);
            chief.lookAt = room.root.TransformPoint(Heap + new Vector3(0f, -0.1f, 0.05f));
            foreach (var e in chief.eyes) { e.wide = 26f * back; e.shut = t < Caught && Mathf.Abs(t - Bangs[done < Bangs.Length ? done : 0]) < 0.07f ? 0.7f : 0f; }
            Rocks(apart, hard, back);
            chief.Tick(dt, 0f);
            chief.Animate(all);
            if (grip == Grip.Arms) Reach();
            if (grip == Grip.Mouth) InMouth(back);

            while (done < Bangs.Length && t >= Bangs[done]) Bang(done++);
            if (fizz > 0f)
            {
                game.noises.Fizzing();
                PowderHut.Paint(room.embers, new Color(3f, 0.85f, 0.12f) * (Mathf.Pow(fizz, 0.6f) * (0.8f + 0.2f * Mathf.Sin(t * 31f))));
                int n = Mathf.FloorToInt((t - Caught) * 34f) - Mathf.FloorToInt((t - dt - Caught) * 34f);
                for (int i = 0; i < n; i++) Spark(1.2f + 2.2f * fizz, 0.5f + 0.4f * fizz);
                if (n > 0) Puff.Add(At(Heap), new Vector3(Puff.R(-0.15f, 0.15f), 0.7f, Puff.R(-0.15f, 0.15f)), 1f, 0.05f, 0.3f, new Color(0.7f, 0.68f, 0.7f, 0.3f));
            }
            else PowderHut.Paint(room.embers, new Color(0.09f, 0.09f, 0.1f));
            PowderHut.Paint(room.lamp, new Color(1.7f, 0.85f, 0.28f) * (1f + 0.06f * Mathf.Sin(all * 8f)));
            room.lantern.localRotation = Quaternion.Euler(2.5f * Mathf.Sin(all * 1.3f), 0f, 2f * Mathf.Sin(all * 1.7f));
            var glow = Color.Lerp(new Color(1f, 0.6f, 0.28f) * 0.85f, new Color(1f, 0.55f, 0.2f) * 2.6f * (1f + 0.25f * Mathf.Sin(t * 37f)), fizz);
            Firelight.Shine(Vector3.Lerp(room.lantern.position + Vector3.down * 0.9f, At(Heap) + new Vector3(0f, 0.25f, 0.2f), Smooth(fizz * 4f)), 7f, glow);

            // Slowly closer; then, as it fizzes, quickly back and out of the door.
            float near = Smooth(t / 5f), out_ = Mathf.Pow(Part(t, Caught + 0.7f, PowderTime), 2f);
            float low = Heap.y - 0.45f, middle = (low + highest) * 0.5f, far = Heap.z - 0.25f + Far(low, highest);
            var from = Vector3.Lerp(new Vector3(0.75f, middle + 0.62f, far + 0.3f), new Vector3(0.5f, middle + 0.42f, far - 0.05f), near);
            from = Vector3.Lerp(from, new Vector3(0f, 1.25f, 4.3f), out_);
            Look(from, Vector3.Lerp(new Vector3(0f, middle, -0.25f), new Vector3(0f, 1.05f, -0.2f), out_), Jolt(t));
            SetFade(Color.black, Mathf.Max(1f - t / 0.9f, 0f));
        }

        /// A little shake of the view with every bang.
        static float Jolt(float t)
        {
            float k = 0f;
            for (int i = 0; i < Bangs.Length; i++) if (t >= Bangs[i]) k = Mathf.Max(k, (i < Soft ? 0.007f : 0.02f) * Mathf.Exp(-(t - Bangs[i]) * 9f));
            return k;
        }

        Vector3 At(Vector3 inRoom) => room.root.TransformPoint(inRoom);

        void Spark(float speed, float life) => Puff.Add(At(Heap), new Vector3(Puff.R(-1f, 1f), Puff.R(0.3f, 1.5f), Puff.R(-0.8f, 1f)) * speed, life * Puff.R(0.6f, 1.2f), 0.034f, 0.01f, new Color(1f, Puff.R(0.6f, 0.9f), 0.3f, 1f), 5f, 1f);

        void Bang(int i)
        {
            bool hard = i >= Soft;
            game.noises.Play(Noise.Rocks, null, hard ? 1f : 0.6f);
            Puff.Add(At(Heap + new Vector3(0f, 0.05f, 0.12f)), Vector3.zero, 0.16f, hard ? 0.3f : 0.14f, 0.05f, new Color(1f, 0.85f, 0.45f, 0.9f), 0f, 1f);
            for (int k = 0; k < (hard ? 16 : 7); k++) Spark(hard ? 2f : 1.3f, hard ? 0.5f : 0.35f);
            // The powder is knocked about, too.
            for (int k = 0; k < (hard ? 5 : 2); k++) Puff.Add(At(Heap + new Vector3(Puff.R(-0.15f, 0.15f), -0.12f, Puff.R(-0.1f, 0.1f))), new Vector3(Puff.R(-0.6f, 0.6f), 0.35f, Puff.R(-0.6f, 0.6f)), 0.9f, 0.05f, hard ? 0.22f : 0.13f, new Color(0.5f, 0.5f, 0.54f, 0.35f));
        }

        void Rocks(float apart, float hard, float back)
        {
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f, far = apart * hard;
                var at = Heap + new Vector3(s * (0.125f + 0.2f * far), 0.02f + 0.2f * far, 0f);
                at = Vector3.Lerp(at, Heap + new Vector3(s * 0.4f, 0.26f, -0.2f), back);
                room.rocks[i].localPosition = at;
                room.rocks[i].localRotation = Quaternion.Euler(0f, s * 20f, s * (12f + 25f * far));
            }
        }

        /// The arms go to the rocks (and stretch a little, if they have to).
        void Reach()
        {
            for (int i = 0; i < 2; i++)
            {
                var swing = arms[i];
                var hand = swing.Find("hand");
                swing.localScale = Vector3.one;
                Vector3 now = hand.position - swing.position, want = room.rocks[i].position + new Vector3(i == 0 ? 0.1f : -0.1f, 0f, -0.04f) - swing.position;
                swing.rotation = Quaternion.FromToRotation(now, want) * swing.rotation;
                swing.localScale = Vector3.one * Mathf.Clamp(want.magnitude / now.magnitude, 0.75f, 1.7f);
            }
        }

        /// One rock in its mouth, the other lies in the powder.
        void InMouth(float back)
        {
            room.rocks[1].localPosition = Heap + new Vector3(0f, -0.1f, 0f);
            room.rocks[1].localRotation = Quaternion.identity;
            var at = room.root.InverseTransformPoint(chief.MouthPoint);
            // (Where the two meet, whatever its neck does.)
            at = Vector3.Lerp(Heap + new Vector3(0f, 0.12f, 0f), at, Mathf.Clamp01(Mathf.Max(Apart * 3f, back)));
            room.rocks[0].localPosition = at;
            room.rocks[0].localRotation = Quaternion.Euler(20f, 40f, 10f);
        }

        // ---------- The explosion ----------

        void Blast(float dt)
        {
            float t = clock, since = t - Boom;
            bool gone = since >= 0f;
            float force = gone ? Mathf.Exp(-since * 1.1f) : 0f;
            // (Heard from outside.)
            if (!gone) game.noises.Fizzing(0.5f);
            if (gone && done == 0) { done = 1; GoOff(); }
            for (int i = 0; i < hut.openings.Count; i++)
            {
                var o = hut.openings[i];
                // Out in a moment, then smaller and smaller; the door burns longest.
                float big = !gone ? 0f : o.size * (Mathf.Min(1f, since / 0.09f) * Mathf.Lerp(1.6f, 0f, Part(since, 0.15f, i == 0 ? 2.6f : 1.7f)) + 0.1f * Mathf.Sin(since * 23f + i) * force);
                Vector3 way = hut.root.TransformDirection(o.out_), at = hut.root.TransformPoint(o.at);
                flames[i].position = at + way * (o.size * (0.25f + 1.1f * Smooth(since / 0.25f) * force)) + Vector3.down * 0.55f * o.size;
                Firelight.Flicker(flames[i], all + i, Mathf.Max(0f, big));
                PowderHut.Paint(o.dark, gone ? Color.Lerp(new Color(0.05f, 0.03f, 0.03f), new Color(4f, 1.7f, 0.4f), Mathf.Exp(-since * 1.3f) * (0.85f + 0.15f * Mathf.Sin(since * 30f + i))) : HutLife.DoorDay);
                // Smoke goes on coming.
                if (gone && Puff.R(0f, 1f) < dt * 17f * o.size * Mathf.Lerp(1f, 0.45f, Part(since, 0f, 4f)))
                    Puff.Add(at + way * 0.2f + Vector3.up * 0.2f, way * Puff.R(0.7f, 1.6f) + Vector3.up * Puff.R(0.9f, 1.7f) + LandLook.Wind * 0.6f, Puff.R(2f, 3.2f), 0.3f * o.size, Puff.R(1f, 1.5f) * o.size, Smoke(0.55f));
            }
            // The roof hops, comes down, hops once more, and stays a little crooked.
            float hop = !gone ? 0f : since < 0.6f ? 1.05f * Mathf.Sin(since / 0.6f * Mathf.PI) : since < 0.9f ? 0.16f * Mathf.Sin((since - 0.6f) / 0.3f * Mathf.PI) : 0f;
            float tilt = gone ? 9f * Mathf.Sin(Mathf.Min(1f, since / 0.6f) * Mathf.PI) + 3f * Smooth(since / 0.6f) : 0f;
            foreach (var r in hut.roof)
            {
                r.localPosition = new Vector3(-StrangerHuts.HomeAside, hop, 0f);
                r.localRotation = Quaternion.Euler(tilt * 0.6f, 0f, tilt);
            }
            for (int i = 0; i < hut.flags.Count; i++)
            {
                // They hang in the evening air, and fly out flat when it goes off.
                float calm = 6f * Mathf.Sin(all * 1.6f + i), wild = force * (26f * Mathf.Sin(all * 27f + i * 2f));
                float away = i == 0 ? 180f : 0f;
                hut.flags[i].localRotation = Quaternion.Euler(wild * 0.5f, away + calm + wild - 50f * force * (i == 0 ? -1f : 1f), gone ? 22f * force * Mathf.Sin(all * 19f + i) : -8f + 3f * Mathf.Sin(all * 1.1f + i));
            }
            foreach (var f in folk) Startle(f, since, dt);
            Firelight.Shine(hut.root.TransformPoint(hut.openings[0].at + new Vector3(0f, 0.6f, 1.2f)), 24f, gone ? new Color(1f, 0.5f, 0.17f) * (7f * Mathf.Exp(-since * 1.8f) + 0.5f * force) : new Color(1f, 0.55f, 0.22f) * 0.06f);

            // Back a little further, a shock; then in at the smoking door.
            float close = Mathf.Pow(Part(t, 4.7f, BlastTime), 1.7f);
            var eye = Eye(eyeWay, Mathf.Lerp(ViewFar - 2.6f, ViewFar, Smooth(t / 1.4f)));
            var door = hut.root.TransformPoint(hut.openings[0].at + new Vector3(0f, 0.2f, 0.75f));
            var target = Vector3.Lerp(game.hutAt + Vector3.up * 1.75f, hut.root.TransformPoint(hut.openings[0].at + new Vector3(0f, 0.15f, -0.5f)), Smooth(close * 1.6f));
            // (Round to the front of the door first, so that it doesn't go through the wall.)
            var before = hut.root.TransformPoint(hut.openings[0].at + new Vector3(0f, 0.9f, 5f));
            var on = Vector3.Lerp(Vector3.Lerp(eye, before, close), Vector3.Lerp(before, door, close), close);
            on.y = Mathf.Max(on.y, Island.Height(on.x, on.z) + 0.7f);
            LookWorld(on, target, gone ? 0.24f * Mathf.Exp(-since * 2.6f) : 0f);
            // A flash; and black smoke before the lens at the end.
            if (gone && since < 0.5f) SetFade(new Color(1f, 0.93f, 0.75f), 0.8f * Mathf.Exp(-since * 11f));
            else SetFade(new Color(0.03f, 0.028f, 0.03f), Mathf.Max(Smooth(Part(t, BlastTime - 0.75f, BlastTime - 0.05f)), 1f - t / 0.12f));
        }

        static Color Smoke(float thick) => new Color(0.16f, 0.14f, 0.16f, thick);

        void GoOff()
        {
            var black = hut.root;
            game.noises.Play(Noise.Boom);
            PowderHut.Soot(black, 0.42f);
            foreach (var o in hut.openings)
            {
                Vector3 at = black.TransformPoint(o.at), way = black.TransformDirection(o.out_);
                Vector3 Off(float much) => new Vector3(Puff.R(-1f, 1f), Puff.R(-0.6f, 1f), Puff.R(-1f, 1f)) * much;
                for (int i = 0; i < Mathf.RoundToInt(26f * o.size); i++)
                    Puff.Add(at + Off(0.2f), (way * Puff.R(3f, 11f) + Off(2.2f)) * Mathf.Lerp(0.6f, 1f, o.size), Puff.R(0.4f, 0.9f), 0.3f * o.size, Puff.R(0.9f, 1.6f) * o.size, new Color(1f, Puff.R(0.35f, 0.75f), Puff.R(0.05f, 0.2f), 0.95f), 0f, 1f);
                for (int i = 0; i < Mathf.RoundToInt(14f * o.size); i++)
                    Puff.Add(at + Off(0.2f) + way * 0.4f, way * Puff.R(1.5f, 4.5f) + Off(1f) + Vector3.up * 0.8f, Puff.R(1.6f, 3f), 0.4f * o.size, Puff.R(1.1f, 1.9f) * o.size, Smoke(0.72f));
                // Sparks, and bits of reed.
                for (int i = 0; i < Mathf.RoundToInt(12f * o.size); i++) Puff.Add(at, way * Puff.R(3f, 8f) + Off(2.5f) + Vector3.up * 2f, Puff.R(0.7f, 1.4f), 0.055f, 0.02f, new Color(1f, 0.75f, 0.3f, 1f), 7f, 1f);
            }
            var top = game.hutAt + Vector3.up * 1.9f + black.right * -StrangerHuts.HomeAside;
            for (int i = 0; i < 22; i++)
            {
                float a = i * 0.2856f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Puff.Add(top + d * 2f, d * Puff.R(1.5f, 4f) + Vector3.up * Puff.R(2f, 5f), Puff.R(0.9f, 1.6f), 0.07f, 0.05f, StrangerHuts.Thatch, 8f);
                if (i % 2 == 0) Puff.Add(top + d * 1.8f, d * Puff.R(1f, 2.4f) + Vector3.up * 0.6f, Puff.R(1.2f, 2.2f), 0.4f, 1.2f, Smoke(0.5f));
            }
            Puff.Burst(game.hutAt, 2.8f, 20, 3.4f, 1.3f, 0.8f, LandLook.Dust(game.hutAt, 0.45f));
        }

        // ---------- Afterwards ----------

        /// It is over and you go outside: the room goes, the black hut and the village stay.
        public void Leave()
        {
            phase = Phase.None;
            Puff.Clear();
            canvas.gameObject.SetActive(false);
            room.root.gameObject.SetActive(false);
            foreach (var f in flames) f.gameObject.SetActive(false);
            PowderHut.Soot(hut.root, 0.42f);
            foreach (var o in hut.openings) PowderHut.Paint(o.dark, new Color(0.03f, 0.02f, 0.02f));
            foreach (var r in hut.roof)
            {
                r.localPosition = new Vector3(-StrangerHuts.HomeAside, 0f, 0f);
                r.localRotation = Quaternion.Euler(1.8f, 0f, 3f);
            }
            foreach (var f in folk) { f.body.armReach = 0f; f.body.lean = Vector3.zero; }
        }

        /// The village while you walk about: it stands there, looks at you when you come near, and jumps when somebody shoots close by.
        public void Village(float dt, Vector3 you)
        {
            all += dt;
            var landing = game.camps?.landing;
            bool danger = landing != null && landing.Danger, cheers = landing != null && landing.Cheering;
            for (int i = 0; i < hut.flags.Count; i++) hut.flags[i].localRotation = Quaternion.Euler(0f, (i == 0 ? 180f : 0f) + 6f * Mathf.Sin(all * 1.6f + i), -8f + 3f * Mathf.Sin(all * 1.1f + i));
            foreach (var f in folk)
            {
                f.since += dt;
                float pace = Hide(f, danger, dt);
                if (f.hidden) continue;
                // (Saved: they jump for joy.)
                if (cheers && pace == 0f && f.since > 0.62f + f.delay) f.since = 0f;
                bool near = (you - f.at).magnitude < 9f, scared = f.since < 2.5f && !cheers || danger;
                if (near && pace == 0f)
                {
                    var to = Vector3.ProjectOnPlane(you - f.at, Vector3.up);
                    if (to.sqrMagnitude > 0.1f) f.turn = Quaternion.RotateTowards(f.turn, Quaternion.LookRotation(to), 90f * dt);
                }
                float high = f.since < 0.5f ? 0.6f * f.hop * Mathf.Sin(f.since / 0.5f * Mathf.PI) : 0f;
                f.body.transform.SetPositionAndRotation(f.at + Vector3.up * high, f.turn);
                f.body.airborne = high > 0.02f;
                f.body.lookAt = near ? you + Vector3.up : (Vector3?)null;
                foreach (var e in f.body.eyes) e.wide = scared ? 22f : 0f;
                f.body.Tick(dt, pace / f.body.transform.localScale.x);
                f.body.Animate(all + f.delay * 40f);
            }
        }

        /// Into the nearest hut while they attack the village, and back to its place afterwards. Gives back how fast it goes.
        float Hide(Folk f, bool danger, float dt)
        {
            if (f.hidden)
            {
                if (danger) return 0f;
                f.hidden = false;
                f.body.gameObject.SetActive(true);
            }
            var to = danger ? game.DoorNear(f.at) : f.home;
            var way = Vector3.ProjectOnPlane(to - f.at, Vector3.up);
            if (way.magnitude < 0.3f)
            {
                if (!danger) return 0f;
                f.hidden = true;
                f.body.gameObject.SetActive(false);
                return 0f;
            }
            float pace = danger ? 4.2f : 1.6f;
            var step = way.normalized * Mathf.Min(pace * dt, way.magnitude);
            // Round the fire.
            var off = Vector3.ProjectOnPlane(f.at + step - game.fireAt, Vector3.up);
            if (off.magnitude < 1.4f && off.magnitude > 0.01f) step += Vector3.Cross(Vector3.up, off).normalized * pace * dt + off.normalized * (1.4f - off.magnitude);
            f.at = game.Ground(f.at + step);
            f.turn = Quaternion.RotateTowards(f.turn, Quaternion.LookRotation(way), 400f * dt);
            return pace;
        }

        /// It goes about its evening; at the bang it jumps in the air, turns round there, and stares at the hut.
        void Startle(Folk f, float since, float dt)
        {
            float k = since - f.delay;
            var to = Quaternion.LookRotation(Vector3.ProjectOnPlane(game.hutAt - f.at, Vector3.up));
            float high = 0f;
            if (k > 0f) high = k < 0.55f ? f.hop * Mathf.Sin(k / 0.55f * Mathf.PI) : k < 0.85f ? 0.25f * f.hop * Mathf.Sin((k - 0.55f) / 0.3f * Mathf.PI) : 0f;
            var turn = Quaternion.Slerp(f.turn, to, Smooth(k / 0.45f));
            f.body.transform.SetPositionAndRotation(f.at + Vector3.up * high, turn);
            f.body.airborne = high > 0.02f;
            f.body.armReach = k > 0f ? Mathf.Exp(-k * 0.8f) : 0f;
            f.body.lean = new Vector3(k > 0.85f ? -7f * Mathf.Exp(-(k - 0.85f) * 0.5f) : 0f, 0f, 0f);
            foreach (var e in f.body.eyes) e.wide = k > 0f ? 24f : 0f;
            f.body.lookAt = k > 0f ? game.hutAt + Vector3.up * 1.3f : (Vector3?)null;
            f.body.Tick(dt, 0f);
            f.body.Animate(all + f.delay * 40f);
        }

        // ---------- The idea ----------

        void Idea(float dt, float t)
        {
            holding = false;
            float idea = t - IdeaAt;
            if (idea > 0f && idea <= dt && phase == Phase.Black) game.noises.Play(Noise.Idea);
            // It pops up, a little too big at first, and settles.
            Bulb = idea <= 0f ? 0f : Mathf.Max(0f, 1f - Mathf.Exp(-idea * 7f) * Mathf.Cos(idea * 15f));
            bool on = Bulb > 0.001f;
            float cough = 0f;
            foreach (float c in Coughs) if (t >= c) cough = Mathf.Max(cough, Mathf.Sin(Mathf.Clamp01((t - c) / 0.32f) * Mathf.PI));
            // It hangs its head, coughs, and looks up when it has its idea.
            float glad = Smooth((idea - 0.1f) / 0.35f);
            chief.transform.localPosition = chiefAt + new Vector3(0f, 0f, -0.1f);
            chief.lean = new Vector3(Mathf.Lerp(5f, -9f, glad) + 7f * cough, 0f, 4f * Mathf.Sin(Mathf.Clamp01((t - 1.7f) / 0.8f) * Mathf.PI * 2f) * (1f - glad));
            chief.nod = Mathf.Lerp(7f, -16f, glad) + 9f * cough;
            chief.bounce = idea > 0f ? Mathf.Clamp01(1f - idea / 0.9f) : 0f;
            foreach (var e in chief.eyes)
            {
                // Shut at first; then open, and two blinks: what was that?
                float shut = 1f - Smooth((t - Wake) / 0.14f);
                foreach (float b in new[] { 1.75f, 2.1f }) shut = Mathf.Max(shut, 1f - Mathf.Abs(t - b) / 0.11f);
                e.shut = Mathf.Clamp01(Mathf.Max(shut, cough * 0.9f));
                e.wide = 14f * glad;
            }
            if (headAt == Vector3.zero) FindHead();
            // (It looks at you, until there is something to look at.)
            chief.lookAt = idea > 0.05f ? At(headAt) + Vector3.forward * 0.5f : At(new Vector3(0f, 1.3f, 2.4f));
            chief.Tick(dt, 0f);
            chief.Animate(all);
            while (done < Coughs.Length && t >= Coughs[done])
            {
                done++;
                chief.MouthVisual?.Act(all);
                if (phase == Phase.Card) continue;
                // (The one sound has both coughs in it.)
                if (done == 1) game.noises.Play(Noise.Cough);
                for (int i = 0; i < 7; i++) Puff.Add(chief.MouthPoint, new Vector3(Puff.R(-0.35f, 0.35f), Puff.R(0f, 0.5f), Puff.R(0.7f, 1.4f)), Puff.R(0.9f, 1.5f), 0.05f, Puff.R(0.16f, 0.3f), new Color(0.62f, 0.6f, 0.62f, 0.55f));
            }
            // What hangs in the air clears.
            if (phase == Phase.Black && t < 3f && Puff.R(0f, 1f) < dt * 16f * (1f - t / 3f))
                Puff.Add(At(new Vector3(Puff.R(-1.6f, 1.6f), Puff.R(0.1f, 1.6f), Puff.R(-1.2f, 1f))), new Vector3(Puff.R(-0.2f, 0.2f), 0.35f, Puff.R(-0.1f, 0.2f)), Puff.R(1.2f, 2.4f), 0.4f, Puff.R(0.7f, 1.1f), new Color(0.3f, 0.28f, 0.3f, 0.3f));

            if (room.bulb.gameObject.activeSelf != on) room.bulb.gameObject.SetActive(on);
            if (on)
            {
                room.bulb.localPosition = headAt + Vector3.up * (0.03f * Mathf.Sin(all * 2.2f));
                room.bulb.localScale = Vector3.one * Bulb;
                room.rays.localRotation = Quaternion.Euler(0f, 0f, 5f * Mathf.Sin(all * 1.9f));
                room.rays.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(all * 5f));
            }
            // It lights the black room. Before that there is only what comes in at the windows.
            float light = Mathf.Min(1.15f, Bulb);
            Firelight.Shine(on ? room.bulb.position + new Vector3(0f, 0.1f, 0.45f) : At(new Vector3(0f, 1.9f, 2f)), 8f, on ? new Color(1f, 0.84f, 0.55f) * (4f * light) : new Color(0.95f, 0.88f, 0.95f) * 1.15f);

            float near = Smooth(t / BlackTime), aside = phase == Phase.Card ? Smooth(clock / 0.8f) : 0f;
            // First its face; when it has its idea there is room for the bulb, too.
            float wide = Smooth((t - 3.7f) / 1f), low = Mathf.Max(-0.05f, headAt.y - 1.95f), high = headAt.y + Mathf.Lerp(-0.2f, 0.72f, wide), middle = (low + high) * 0.5f;
            var from = new Vector3(0f, middle + 0.12f, headAt.z + Far(low, high) + 0.25f * (1f - near));
            // (With the card on the left, the chief is to the right of it.)
            var look = new Vector3(0f, middle, headAt.z) + Vector3.right * 0.75f * aside;
            Look(from, look, 0f);
            SetFade(new Color(0.03f, 0.028f, 0.03f), phase == Phase.Card ? 0f : 1f - Smooth(t / 1.3f));
        }

        /// How far away the camera has to be to see from here to there.
        float Far(float low, float high) => (high - low) * 0.54f / Mathf.Tan(game.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);

        /// The top of its headdress, in the room.
        float Top(out float z)
        {
            float top = 0f;
            z = 0f;
            foreach (var r in headdress.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                float y = room.root.InverseTransformPoint(b.max).y;
                if (y > top) (top, z) = (y, room.root.InverseTransformPoint(b.center).z);
            }
            return top;
        }

        /// Where the bulb hangs: just above the top of its headdress.
        void FindHead()
        {
            var (lean, nod) = (chief.lean, chief.nod);
            (chief.lean, chief.nod) = (new Vector3(-9f, 0f, 0f), -16f);
            chief.Animate(all);
            float top = Top(out float z);
            headAt = new Vector3(0f, Mathf.Min(top + 0.2f, 2.75f), z + 0.1f);
            (chief.lean, chief.nod) = (lean, nod);
        }

        // ---------- The camera ----------

        void Look(Vector3 from, Vector3 at, float shake) => LookWorld(At(from), At(at), shake);

        void LookWorld(Vector3 from, Vector3 at, float shake)
        {
            var wobble = new Vector3(Mathf.Sin(all * 71f), Mathf.Sin(all * 83f + 1f), Mathf.Sin(all * 59f + 2f)) * shake;
            game.cam.transform.SetPositionAndRotation(from + wobble, Quaternion.LookRotation(at + wobble * 0.4f - from));
        }

        void SetFade(Color c, float a) => fade.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
    }
}
