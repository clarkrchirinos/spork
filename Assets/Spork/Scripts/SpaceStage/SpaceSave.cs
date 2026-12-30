using System.Collections.Generic;
using Spork.Creature;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// What the space stage knows of your game. (It is written into the saved game from piece 4 on.)
    [System.Serializable]
    public class SpaceSave
    {
        /// Nobody brings more shells along than this, so that all begin about the same.
        public const float MostShells = 10000f;
        /// 2: with the scanner and the challenges on the golden line. 3: with the peoples. 4: with waking planets, towns and ship parts. 5: with raids on your towns. 6: with the Smother.
        public const int Version = 6;
        /// From here on a people is your friend, trusts you a little, or is wronged.
        public const float Friend = 50f, Fine = 10f, Wronged = -25f;

        public int version, seed, step, lesson;
        public float shells;
        public int star;
        /// Where the ship is, seen from that star's sun, and which way it looks.
        public Vector3 at, way;
        public Design ship;
        /// Which planets you have looked at from near (their numbers: PlanetPlan.Key).
        public List<int> seen = new List<int>();
        /// Which ones you have walked on.
        public List<int> walked = new List<int>();
        /// Those whose challenge you have won.
        public List<int> dared = new List<int>();
        /// What the scanner has found, and the treasures picked up (see Finds.Key).
        public List<int> finds = new List<int>();
        /// The stars you have been to, how good your engine is, and the star your course is set for (0: none; else its number + 1).
        public List<int> stars = new List<int>();
        public int engine, course;
        /// The names you gave.
        public List<Named> names = new List<Named>();
        [System.Serializable] public class Named { public int key; public string name; }

        // ---------- The peoples ----------

        /// Your own creatures from earlier games, who live out there in this one.
        public List<CreatureDesign> own = new List<CreatureDesign>();
        /// How each people feels about you.
        public List<Bond> bonds = new List<Bond>();
        [System.Serializable]
        public class Bond
        {
            public int people;
            /// -100 to 100.
            public float mood;
            /// You have talked; how many wishes you granted; how much they have told you; how often you hit them; pirates who gave up.
            public bool met, tamed;
            /// They have joined you against the Smother.
            public bool sworn;
            public int helped, told, struck;
        }
        /// What is in your hold: so many of each good.
        public List<int> hold = new List<int>();
        /// The wishes you have promised to grant.
        public List<Wish> wishes = new List<Wish>();
        /// Stars somebody has told you of (they have their sign on the map).
        public List<int> heard = new List<int>();
        /// How many bands you have beaten, and how long the next one waits at least (seconds).
        public int bands;
        public float raidIn;
        /// The raid on one of your towns that is under way, and how long until there may be one again (seconds).
        public Raid raid = new Raid();
        public float raidNext = Raids.First;
        /// How far the Smother has come.
        public SmotherSave smother = new SmotherSave();

        // ---------- Your worlds, and what your ship can do ----------

        /// What you have made of each world; and the worlds that are awake through you.
        public List<Change> changed = new List<Change>();
        public List<int> woken = new List<int>();
        /// How strong each thing in your ship is, 0 to 3 (see Harbor; the engine has its own number).
        public List<int> fittings = new List<int>();

        public Bond With(People p)
        {
            // (Smombies have forgotten who anybody is.)
            if (p.number == Smother.SmombieNumber) return new Bond { people = p.number, mood = -100f };
            var b = bonds.Find(x => x.people == p.number);
            if (b == null) bonds.Add(b = new Bond { people = p.number, mood = p.temper switch { Temper.Friendly => 15f, Temper.Pirates => -60f, _ => 0f } });
            return b;
        }
        public float Mood(People p) => With(p).mood;
        public bool Sworn(People p) => bonds.Exists(b => b.people == p.number && b.sworn);
        public void Hear(int star) { if (!heard.Contains(star)) heard.Add(star); }
        public void Please(People p, float by) { var b = With(p); b.mood = Mathf.Clamp(b.mood + by, -100f, 100f); }
        /// They shoot at you when they see you.
        public bool Foe(People p) => p.temper == Temper.Pirates ? !With(p).tamed : With(p).mood <= Wronged;
        /// May you land on their world?
        public bool Welcome(People p) => !Foe(p) && (p.temper == Temper.Friendly || p.temper == Temper.Pirates || With(p).mood >= (p.temper == Temper.Proud ? 20f : Fine));

        /// (What is missing in older games, or odd.)
        void Mend(SaveData d)
        {
            while (hold.Count < Trade.Goods) hold.Add(0);
            while (fittings.Count < Harbor.Many) fittings.Add(0);
            for (int i = 0; i < fittings.Count; i++) fittings[i] = Mathf.Clamp(fittings[i], 0, Harbor.Best);
            engine = Mathf.Clamp(engine, 0, Harbor.Best);
            for (int i = 0; i < hold.Count; i++) hold[i] = Mathf.Clamp(hold[i], 0, Harbor.Room(this));
            changed.RemoveAll(c => c == null || !c.Whole);
            foreach (var c in changed)
            {
                for (int i = 0; i < 4; i++) c[(Waking.Step)i] = Mathf.Clamp01(c[(Waking.Step)i]);
                c.houses = Mathf.Clamp(c.houses, 0, Worlds.Full);
                c.guns = Mathf.Clamp(c.guns, 0, Raids.MostGuns);
            }
            raid ??= new Raid();
            if (raid.On && (raid.people < 0 || raid.people >= PeopleDesigns.Many || raid.ships < 1 || !changed.Exists(c => c.key == raid.key && c.houses > 0))) raid = new Raid();
            (raid.ships, raid.left, raid.harm) = (Mathf.Clamp(raid.ships, 0, Skies.MostFoes), Mathf.Clamp(raid.left, 0f, Raids.WarnMost), Mathf.Clamp01(raid.harm));
            raidNext = Mathf.Clamp(raidNext, 0f, Raids.Quiet * 2f);
            smother ??= new SmotherSave();
            (smother.next, smother.help) = (Mathf.Clamp(smother.next, 0f, Smother.Stunned), Mathf.Clamp(smother.help, 0f, Smother.HelpEvery));
            (smother.freed, smother.taken) = (Mathf.Max(0, smother.freed), Mathf.Max(0, smother.taken));
            woken.RemoveAll(k => !changed.Exists(c => c.key == k));
            bonds.RemoveAll(b => b == null || b.people < 0 || b.people >= PeopleDesigns.Many);
            wishes.RemoveAll(w => w == null || !w.Whole);
            heard.RemoveAll(s => s < 0 || s >= Stars.Many);
            own.RemoveAll(c => c == null || c.sections.Count == 0);
        }
        static List<CreatureDesign> Yours(SaveData d)
        {
            var l = new List<CreatureDesign>();
            foreach (var c in CreatureHall.Others(d.creature)) if (l.Count < Peoples.MostYours) l.Add(c.Clone());
            return l;
        }

        public string NameOf(PlanetPlan p) { var n = names.Find(x => x.key == p.Key); return n != null ? n.name : p.first; }
        /// An empty name takes yours away again.
        public void Call(PlanetPlan p, string name)
        {
            names.RemoveAll(x => x.key == p.Key);
            name = (name ?? "").Trim();
            if (name != "" && name != p.first) names.Add(new Named { key = p.Key, name = name.Length > 24 ? name.Substring(0, 24) : name });
            p.name = NameOf(p);
        }
        public float Reach => Stars.Engines[Mathf.Clamp(engine, 0, Stars.Engines.Length - 1)];
        public bool Begun => version > 0;

        public static Color ColourOf(SaveData d) => TribeColours.All[Mathf.Clamp(d.war != null && d.war.version > 0 ? d.war.colour : 0, 0, TribeColours.All.Length - 1)];

        /// How it begins, out of the game so far: your own great ship, or the plain first one if you have none (that could fly).
        public static SpaceSave Of(SaveData d)
        {
            // (It has been played before.)
            if (d.space != null && d.space.Begun)
            {
                var s = d.space;
                if (s.ship == null || !s.ship.Ship || s.ship.Missing() != null) s.ship = Design.ShipStarter(ColourOf(d));
                s.star = Mathf.Clamp(s.star, 0, Stars.Many - 1);
                // (Older ones: two steps have come between.)
                if (s.version < 2) s.step = s.step switch { 0 => 0, 1 => 1, 2 => 3, 3 => 5, 4 => 6, _ => 7 };
                // (Then came the peoples: whoever has leapt goes to meet one.)
                if (s.version < 3) { s.step = Mathf.Clamp(s.step, 0, 6); s.own = Yours(d); }
                // (Then waking planets came before the pirates. What you have done already is skipped, see SpaceHud.)
                if (s.version < 4) s.step = Mathf.Clamp(s.step, 0, 8);
                // (Then the raids: towns that are big already have bought their guns.)
                if (s.version < 5 && s.changed != null) { s.raidNext = Raids.First; foreach (var c in s.changed) if (c != null) c.guns = Raids.GunsAt(c.houses); }
                // (Then the Smother: three steps have come between.)
                if (s.version < 6) s.step = s.step switch { < 8 => s.step, 8 => 9, 9 => 10, 10 => 11, 11 => 13, 12 => 14, _ => 15 };
                s.version = Version;
                s.Mend(d);
                return s;
            }
            var ships = d.modern != null && d.modern.version > 0 ? d.modern.ships : null;
            var ship = ships != null && ships.Count > 0 && ships[0].Ship && ships[0].Missing() == null ? ships[0].Clone() : Design.ShipStarter(ColourOf(d));
            var fresh = new SpaceSave { version = Version, seed = d.map * 7 + 3, ship = ship, lesson = 1, stars = { 0 }, shells = Mathf.Min(MostShells, d.modern != null ? d.modern.shells : 0f), own = Yours(d) };
            fresh.Mend(d);
            return fresh;
        }
    }
}
