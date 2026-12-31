using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.ModernWarStage;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// All there is to do on a planet's ground: its animals, the scanner, things to find, your weapons and the challenge.
    public class Explore : MonoBehaviour
    {
        /// How far the scanner reaches, how long its ring runs, and how long the names stay.
        public const float ScanFar = 90f, ScanTakes = 1.3f, NamesStay = 9f;
        public const int BeastShells = 25, PlantShells = 10, WonderShells = 60, TreasureShells = 100, Treasures = 3;

        public Visit visit;
        public SpaceStageGame game;
        public Site site;
        public PlanetPlan plan;
        public Beasts beasts;
        /// The town of those who live here (null: nobody does).
        public Village town;
        /// What one sees of a world that wakes.
        public WakeSights sights;
        /// How far your scanner reaches.
        float Scans => ScanFar * Harbor.Scan(game.space);
        public Arms arms;
        public Glow glow;
        public Sparks sparks;
        public LandLook look;
        public Dare dare;
        /// Pirates over the town (null: none are here).
        public RaidSky raid;
        /// What the Smother has there (null: this world is free).
        public SmotherGround smother;
        /// The tall light where the challenge begins (null: this world has none).
        public Vector3? light;
        public bool scanPressed;
        /// 0 awake; else how far you are into sinking down and waking in your ship (seconds).
        public float faint;
        public float clock;

        public class Mark { public System.Func<Vector3?> at; public string name, about; public Color colour; public float from, until; }
        public readonly List<Mark> marks = new List<Mark>();
        public class Treasure { public Vector3 at; public int number; public string name; public Transform t; }
        public readonly List<Treasure> treasures = new List<Treasure>();
        System.Random dice;
        float scan = -1f, lightRest, restless;
        Vector3 scanAt;
        bool pays;
        readonly List<ITarget> targets = new List<ITarget>();
        static readonly int ScanId = Shader.PropertyToID("_SporkScan"), ScanFarId = Shader.PropertyToID("_SporkScanFar");

        public float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        public Vector3 You => visit.player.transform.position + Vector3.up * visit.player.body.Height * 0.55f;
        public Vector3 Feet => visit.player.transform.position;
        public bool CanAct => visit.part == Visit.Part.Walk && faint <= 0f && !Watching;
        /// The heart of the Smother bursts out of the ground, and you can only watch.
        public bool Watching => smother != null && smother.boss != null && smother.boss.Scene;
        public bool Scanning => scan >= 0f;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        public Color Dust(Vector3 at, float thick) { var c = Color.Lerp(site.land.Ground(at.x, at.z, out _), new Color(0.95f, 0.92f, 0.9f), 0.3f); c.a = thick; return c; }

        /// The color of loose stone here: a little paler than the ground, so that one sees it.
        public Color Stone { get { var c = Color.Lerp(Color.Lerp(plan.mid, plan.high, 0.45f), new Color(0.72f, 0.7f, 0.7f), 0.45f); Color.RGBToHSV(c, out float h, out float s, out float v); return Color.HSVToRGB(h, s * 0.8f, Mathf.Max(0.62f, v)); } }

        /// Everybody a weapon can reach.
        public List<ITarget> Targets()
        {
            targets.Clear();
            foreach (var b in beasts.all) targets.Add(b);
            if (dare != null) targets.AddRange(dare.Targets);
            if (raid != null) targets.AddRange(raid.flyers);
            if (smother != null) { targets.AddRange(smother.roots); targets.Add(smother.knot); if (smother.boss != null) { targets.AddRange(smother.boss.arms); targets.AddRange(smother.boss.sprouts); } }
            return targets;
        }

        /// A free, dry, even spot that one can walk to, so far from the ship (null: none was found).
        public static Vector3? Spot(Site s, System.Random dice, float least, float most, float clear, Vector3? round = null)
        {
            var l = s.land;
            for (int i = 0; i < 60; i++)
            {
                float a = (float)dice.NextDouble() * 6.283f, r = Mathf.Sqrt(Mathf.Lerp(least * least, most * most, (float)dice.NextDouble()));
                var p = (round ?? Vector3.zero) + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float from = Flat(p).magnitude;
                if (from > Landforms.Walk - 4f || from < 21f) continue;
                int c = Landforms.CellOf(p.x, p.z);
                if (!l.reached[c] || l.easy[c] || l.InTown(p.x, p.z, 3f + clear) || l.Depth(p.x, p.z) > -0.12f || l.Normal(p.x, p.z, 1.2f).y < 0.78f) continue;
                bool free = true;
                foreach (int k in l.Near(p.x, p.z)) { float room = l.rocks[k].radius + clear; free &= (l.rocks[k].at - new Vector2(p.x, p.z)).sqrMagnitude > room * room; }
                if (!free) continue;
                p.y = l.Height(p.x, p.z);
                return p;
            }
            return null;
        }

        // ---------- Getting ready ----------

        /// (While the ship still dives.)
        public static Explore Begin(Visit v, Site site)
        {
            var x = new GameObject("Things to do").AddComponent<Explore>();
            x.transform.SetParent(v.transform, false);
            x.gameObject.SetActive(false);
            // (The planet as it was when its ground was made.)
            (x.visit, x.game, x.site, x.plan) = (v, v.game, site, site.plan);
            x.dice = new System.Random(v.plan.Key * 131 + (int)(v.plan.seed.y * 100f));
            if (Dares.Of(x.plan) != null) x.light = Spot(x.site, x.dice, 32f, 60f, 3f) ?? Spot(x.site, x.dice, 24f, 150f, 1f);
            // (Under the felt no challenge shines.)
            if (x.plan.felt > (int)Smother.Grown.Sprout) x.light = null;
            for (int i = 0; i < Treasures; i++)
            {
                var at = Spot(x.site, x.dice, i == 0 ? 34f : i == 1 ? 60f : 105f, i == 0 ? 72f : i == 1 ? 130f : 220f, 1.2f);
                var name = Finds.TreasureName(x.plan, i);
                if (at != null && !v.game.space.finds.Contains(Finds.Key(x.plan, 10 + i))) x.treasures.Add(new Treasure { at = at.Value, number = i, name = name });
            }
            x.beasts = Beasts.Begin(x.site, x.transform);
            if (x.site.land.hasTown && v.game.peoples != null) x.town = Village.Begin(x, x.plan.Yours ? v.game.worlds.Mine : v.game.peoples.Of(x.plan));
            x.smother = SmotherGround.Begin(x);
            return x;
        }
        public bool Raise(float ms) => beasts.Raise(ms) && (town == null || town.Raise(ms)) && (smother == null || smother.Raise(ms));

        public void Arrive(LandLook l)
        {
            look = beasts.look = l;
            gameObject.SetActive(true);
            glow = Glow.Make(game.cam);
            glow.transform.SetParent(transform, false);
            sparks = Sparks.Make(game.cam);
            sparks.transform.SetParent(transform, false);
            sparks.ground = site.HeightAt;
            arms = Arms.Make(this);
            sights = WakeSights.Make(this);
            foreach (var t in treasures)
            {
                t.t = Thing("treasure", Finds.TreasureModel(t.number));
                t.t.position = t.at + Vector3.up * 0.75f;
            }
            beasts.bitten = (much, from) => { visit.player.Hurt(much); visit.cam.Shake(0.7f); restless = 0f; var away = Flat(Feet - from).normalized; visit.player.velocity += away * 6f; };
        }

        public Transform Thing(string name, Mesh m, Transform under = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(under != null ? under : transform, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = plan.felt > 0 && under != null ? felt != null ? felt : felt = SmotherShapes.Look(1) : Sea.Look("Works");
            return t;
        }
        /// Houses the felt can lie on.
        Material felt;

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            var eye = game.cam.transform.position;
            bool out_ = visit.part == Visit.Part.Walk || visit.part == Visit.Part.Board;
            beasts.Step(dt, eye, out_ && faint <= 0f && !game.talk.On && !Watching ? visit.player : null);
            glow.Begin();
            if (town != null) town.Step(dt, out_ ? visit.player : null, game.talk.On);
            if (scanPressed && CanAct) Scan();
            scanPressed = false;
            StepScan(dt);
            StepThings(dt, eye);
            sights.Step(dt, eye);
            StepDare(dt);
            if (smother != null) smother.Step(dt, eye);
            if (raid == null && town != null && town.Yours && game.raids.OnFoot && game.raids.Now.key == plan.Key) raid = RaidSky.Make(this);
            if (raid != null) { raid.Step(dt); if (raid.Done) { CellAssets.Kill(raid.gameObject); raid = null; } }
            if (out_) arms.Step(dt);
            glow.Done();
            sparks.Step(dt);
            // Out of danger one gets well by oneself.
            restless += dt;
            if (out_ && restless > 6f && visit.player.health > 0f) visit.player.Heal(0.07f * dt);
            if (out_) Faint(dt);
        }

        /// A shot from the sky came down beside you.
        public void Struck(float much, Vector3 from)
        {
            visit.player.Hurt(much);
            visit.cam.Shake(0.6f);
            restless = 0f;
            visit.player.velocity += Flat(Feet - from).normalized * 4f;
        }

        void Faint(float dt)
        {
            var p = visit.player;
            if (faint <= 0f)
            {
                if (p.health > 0f) return;
                faint = 0.001f;
                arms.Drop();
                if (dare != null) Lose("");
            }
            float was = faint;
            faint += dt;
            if (was < 1f && faint >= 1f)
            {
                visit.Eyes(false);
                var at = site.rampFoot + Vector3.back * 2.5f;
                at.y = site.HeightAt(at.x, at.z);
                (p.transform.position, p.transform.rotation, p.velocity, p.vy, p.health, p.stamina) = (at, Quaternion.Euler(0f, 180f, 0f), Vector3.zero, 0f, 1f, 1f);
                visit.cam.yaw = 180f;
                visit.cam.Snap();
                beasts.Calm();
                game.hud.events.Add("You wake up in your ship. All you found is still there.", 8f);
            }
            if (faint > 2f) faint = 0f;
        }
        /// How dark the picture is while you sink down.
        public float Dark => faint <= 0f ? 0f : Mathf.Clamp01(faint < 1f ? faint / 0.8f : (2f - faint) / 0.8f);

        // ---------- The scanner ----------

        void Scan()
        {
            if (scan >= 0f) return;
            (scan, scanAt) = (0f, Feet);
            game.sounds.Once("Scan");
            Shader.SetGlobalFloat(ScanFarId, Harbor.Scan(game.space));
            marks.Clear();
            var fresh = new List<(int n, string name, int shells)>();
            void Found(int n, string name, string about, System.Func<Vector3?> at, float far, Color c, int shells)
            {
                bool isNew = n >= 0 && !game.space.finds.Contains(Finds.Key(plan, n));
                marks.Add(new Mark { at = at, name = name, about = n >= 10 ? "walk to it" : isNew ? "new" : about, colour = c, from = clock + When(far), until = clock + When(far) + NamesStay });
                if (isNew && n < 10) fresh.Add((n, name, shells));
            }
            foreach (var k in beasts.kinds)
            {
                Beast best = null;
                float least = Scans;
                foreach (var b in beasts.all) if (b.There && b.kind == k && (b.At - scanAt).magnitude - b.radius < least) (least, best) = ((b.At - scanAt).magnitude - b.radius, b);
                if (best != null) Found(k.number, k.name, k.fierce ? "fierce" : "", () => best.There ? best.At + Vector3.up * (best.high + 0.5f) : (Vector3?)null, least, k.fierce ? new Color(1f, 0.55f, 0.42f) : new Color(0.72f, 1f, 0.76f), BeastShells);
            }
            if (smother != null && !smother.done)
            {
                var rose = new Color(1f, 0.66f, 0.7f);
                foreach (var p in smother.roots.Append(smother.knot))
                {
                    float far = (p.at - scanAt).magnitude;
                    if (p.There && far < Scans) Found(-1, p.root ? "A root of the Smother" : smother.heart ? "The heart of the Smother" : "The knot of the Smother", p.Shut ? "shut" : "burn it", () => p.There ? p.head != null ? p.head + Vector3.up * 2.6f : p.at + Vector3.up * (p.high + 0.8f) : (Vector3?)null, far, rose, 0);
                }
                foreach (var b in smother.smombies.Concat(smother.wardens).Where(b => b.There && (b.At - scanAt).magnitude < Scans).OrderBy(b => (b.At - scanAt).sqrMagnitude).Take(3)) Found(-1, b.kind.name, "", () => b.There ? b.At + Vector3.up * (b.high + 0.5f) : (Vector3?)null, (b.At - scanAt).magnitude, rose, 0);
            }
            for (int s = 0; s < 3; s++)
            {
                float least = Scans;
                (int sort, Vector3 at, float high)? best = null;
                foreach (var g in site.growths.plants) if (g.sort == s && (g.at - scanAt).magnitude < least) (least, best) = ((g.at - scanAt).magnitude, g);
                if (best != null) { var top = best.Value.at + Vector3.up * Mathf.Min(best.Value.high + 0.6f, 9f); Found(4 + s, Finds.PlantName(plan, s), "", () => top, least, new Color(0.7f, 0.9f, 1f), PlantShells); }
            }
            var w = site.growths.wonderAt;
            if (plan.wonder != Wonder.None && w != Vector3.zero && (w - scanAt).magnitude < Scans + site.growths.wonderSize) Found(8, PlanetPlan.Called(plan.wonder), "", () => w + Vector3.up * 8f, Mathf.Min(Scans, (w - scanAt).magnitude), new Color(1f, 0.86f, 0.55f), WonderShells);
            foreach (var t in treasures) if ((t.at - scanAt).magnitude < Scans) Found(10 + t.number, t.name, "", () => treasures.Contains(t) ? t.at + Vector3.up * 1.7f : (Vector3?)null, (t.at - scanAt).magnitude, new Color(1f, 0.82f, 0.35f), 0);
            if (light is Vector3 l && dare == null && !game.space.dared.Contains(plan.Key) && (l - scanAt).magnitude < Scans) Found(-1, "A challenge", "", () => dare == null ? l + Vector3.up * 3.4f : (Vector3?)null, (l - scanAt).magnitude, Spork.UI.UiKit.Accent, 0);
            if (fresh.Count > 0)
            {
                int shells = fresh.Sum(f => f.shells);
                foreach (var f in fresh) game.space.finds.Add(Finds.Key(plan, f.n));
                game.space.shells += shells;
                pays = true;
                var names = fresh.Select(f => $"<b>{f.name}</b>").ToList();
                game.hud.events.Add($"New in your book: {(names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names.Last())}.  +{shells} shells", 10f);
            }
            else if (marks.Count == 0) game.hud.events.Add("Nothing near you. Walk on, and scan again.", 5f);
            game.hud.Scanned();
        }

        /// The ring starts slowly at your feet, and gets faster. When it has come that far:
        const float Eases = 1.7f;
        float When(float far) => ScanTakes * 1.12f * Mathf.Pow(Mathf.Clamp01(far / (Scans * 1.12f)), 1f / Eases);

        void StepScan(float dt)
        {
            if (scan >= 0f)
            {
                scan += dt;
                float k = scan / (ScanTakes * 1.12f);
                Shader.SetGlobalVector(ScanId, new Vector4(scanAt.x, scanAt.y, scanAt.z, k >= 1f ? 0f : Mathf.Pow(k, Eases) * Scans * 1.12f));
                if (k >= 1f) { scan = -1f; if (pays) { pays = false; game.sounds.Once("Find"); game.Keep(); } }
            }
            marks.RemoveAll(m => clock > m.until);
        }

        // ---------- Things that lie about, and steam ----------

        void StepThings(float dt, Vector3 eye)
        {
            var gold = new Color(1f, 0.74f, 0.28f);
            for (int i = treasures.Count - 1; i >= 0; i--)
            {
                var t = treasures[i];
                t.t.SetPositionAndRotation(t.at + Vector3.up * (0.8f + 0.12f * Mathf.Sin(clock * 1.7f + i)), Quaternion.Euler(0f, clock * 40f + i * 90f, 0f));
                float far = (t.at - eye).magnitude;
                if (far < 130f) { glow.Orb(t.t.position, 1.15f, gold * 0.35f); glow.Star(t.t.position + Vector3.up * 0.3f, 0.45f + 0.25f * Mathf.Sin(clock * 2.3f + i * 2f), gold); }
                if (!CanAct || Flat(t.at - Feet).magnitude > 1.5f + visit.player.Radius || Mathf.Abs(t.at.y - Feet.y) > 2.5f) continue;
                treasures.RemoveAt(i);
                CellAssets.Kill(t.t.gameObject);
                game.space.finds.Add(Finds.Key(plan, 10 + t.number));
                game.space.shells += TreasureShells;
                game.sounds.Once("Find");
                for (int k = 0; k < 26; k++) look.puffs.Add(t.at + Vector3.up * 0.8f, new Vector3(R(-2f, 2f), R(1f, 4f), R(-2f, 2f)), 1f, 0.16f, 0.03f, new Color(1f, 0.88f, 0.5f, 0.95f), 4f, 1f);
                game.hud.events.Add($"You found <b>{t.name.ToLower()}</b>.  +{TreasureShells} shells", 8f);
                game.hud.Scanned();
                game.Keep();
            }
            // Geysers blow one after the other.
            var vents = site.growths.vents;
            for (int i = 0; i < vents.Count; i++)
            {
                float t = Mathf.Repeat(clock + i * 3.7f, 11f);
                if (t > 2.6f || (vents[i] - eye).magnitude > 120f || (steam += dt) < 0.03f) continue;
                steam = 0f;
                float k = Mathf.Sin(Mathf.Clamp01(t / 2.6f) * Mathf.PI);
                look.puffs.Add(vents[i], new Vector3(R(-0.8f, 0.8f), 11f * k + 3f, R(-0.8f, 0.8f)), 1.8f, 0.5f, 3f, new Color(0.96f, 0.98f, 1f, 0.42f), 5f);
            }
        }
        float steam;

        // ---------- The challenge ----------

        void StepDare(float dt)
        {
            bool won = game.space.dared.Contains(plan.Key);
            if (light is Vector3 l && dare == null)
            {
                var c = won ? new Color(0.35f, 0.9f, 0.6f) * 0.35f : new Color(1f, 0.72f, 0.24f);
                glow.Pillar(l - Vector3.up * 0.3f, won ? 26f : 58f, won ? 1.3f : 2.6f, c);
                glow.Patch(site, l, 3f, c * (won ? 1f : 0.8f + 0.2f * Mathf.Sin(clock * 2.4f)));
                if (!won) for (int i = 0; i < 2; i++) { float k = Mathf.Repeat(clock * 0.3f + i * 0.5f, 1f); glow.Ring(l + Vector3.up * k * 5f, Vector3.up, 2.2f * (1f - k * 0.4f), 0.1f, c * (1f - k), 32); }
                float far = Flat(l - Feet).magnitude;
                if (far > 5.5f) lightRest = 0f;
                if (won || !CanAct || lightRest > 0f || far > 2.4f || Mathf.Abs(l.y - Feet.y) > 3f) return;
                dare = Dares.Make(Dares.Of(plan).Value, this);
                dare.Begin();
                game.hud.events.Add($"<b>{Dares.Name(dare.sort)}</b>", 5f);
                return;
            }
            if (dare == null) return;
            dare.clock += dt;
            dare.Step(dt);
            if (dare.lost == null && dare.time > 0f && dare.clock > dare.time) dare.lost = "Time is up.";
            if (dare.won) Win();
            else if (dare.lost != null) Lose(dare.lost);
        }

        void Win()
        {
            int shells = Dares.Pays(dare.sort);
            string name = Dares.Name(dare.sort);
            dare.Tidy(true);
            dare = null;
            game.space.dared.Add(plan.Key);
            game.space.shells += shells;
            game.hud.events.Add($"<b>{name}</b>: you did it!  +{shells} shells", 10f);
            for (int i = 0; i < 60; i++) look.puffs.Add(You + new Vector3(R(-1f, 1f), R(-0.5f, 0.8f), R(-1f, 1f)), new Vector3(R(-4f, 4f), R(3f, 8f), R(-4f, 4f)), 1.6f, 0.2f, 0.04f, Color.HSVToRGB(R(0f, 1f), 0.45f, 1f), 7f, 1f);
            visit.player.body.bounce = 1f;
            for (int i = 1; i < Arms.Many; i++) if (Arms.After[i] == game.space.dared.Count) game.hud.events.Add($"A new weapon: the <b>{Arms.Name((Weapon)i).ToLower()}</b>. Press <b>{i + 1}</b>.", 14f);
            game.hud.Dared();
            game.Keep();
        }

        void Lose(string why)
        {
            dare.Tidy(false);
            dare = null;
            lightRest = 1f;
            if (why != "") game.hud.events.Add(why + " Step into the light to try again.", 8f);
        }

        void OnDestroy() { Shader.SetGlobalVector(ScanId, Vector4.zero); if (felt != null) CellAssets.Kill(felt); }
    }
}
