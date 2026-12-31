using System;
using System.Collections.Generic;
using System.IO;
using Spork.Cell;
using Spork.Fish;
using UnityEngine;

namespace Spork.Creature
{
    /// What a tribe is like: it decides which favours it asks for most, and how it sounds.
    public enum TribeMood { Cheerful, Proud, Dreamy, Grumpy }

    /// The ideas a tribe can discover at the thinking stone. Saved by number: only ever add new ones at the end.
    public enum Idea { None, Cooking, Baskets, Fishing, Garden, Spears, Slings, Shields, Wall, Drums, FacePaint, FireDance, Gifts, Paths, Bridge, Rafts }

    /// One of the strange tribes that land on the island in the tribe stage, made in the secret tribe maker.
    [Serializable]
    public class TribeEntry
    {
        public string name;
        public CreatureDesign design = CreatureDesign.Starter();
        /// A TribeMood, and which of TribeLibrary.Huts it lives in.
        public int mood, hut;
        /// The two ideas (as numbers) that win its heart when you discover them.
        public int[] likes = { (int)Idea.Cooking, (int)Idea.Baskets };

        public TribeMood Mood => (TribeMood)mood;
        public TribeEntry Clone() => JsonUtility.FromJson<TribeEntry>(JsonUtility.ToJson(this));
    }

    /// The tribes the designer made, saved as JSON. In the Unity editor: Assets/Spork/Resources/Tribes3D.json (ships with the
    /// game). In a built game: next to the player's data. Every new game picks four of them; until there are four, simple
    /// stand-ins fill the empty places.
    public static class TribeLibrary
    {
        /// How many the designer means to make, and how many land in one game.
        public const int Goal = 12, PerGame = 4;

        public static readonly string[] Huts = { "Dome", "Tent", "Long house", "Stilt house" };
        public static readonly int MoodCount = Enum.GetValues(typeof(TribeMood)).Length;
        /// The last idea's number (they count from 1; 0 is no idea).
        public static readonly int IdeaCount = Enum.GetValues(typeof(Idea)).Length - 1;

        public static string IdeaName(int idea) => (Idea)idea switch
        {
            Idea.FacePaint => "Face paint",
            Idea.FireDance => "Fire dance",
            Idea.Fishing => "Fishing rods",
            _ => ((Idea)idea).ToString(),
        };

        [Serializable]
        class Saved
        {
            public List<TribeEntry> tribes = new List<TribeEntry>();
        }

        static List<TribeEntry> all;

        /// The designer's own tribes (none to begin with; the stand-ins are not in this list).
        public static List<TribeEntry> All
        {
            get
            {
                if (all == null) Load();
                return all;
            }
        }

        public static string ProjectFile => Path.Combine(Application.dataPath, "Spork/Resources/Tribes3D.json");
        static string PlayerFile => Path.Combine(Application.persistentDataPath, "tribes3d.json");

        /// When set, tribes are saved to and loaded from here instead (the checks use it so they never change the real list).
        public static string TestFile;

        public static void Load()
        {
            string json = null;
            var path = TestFile ?? (Application.isEditor ? ProjectFile : PlayerFile);
            if (File.Exists(path)) json = File.ReadAllText(path);
            else if (TestFile == null)
            {
                var shipped = Resources.Load<TextAsset>("Tribes3D");
                if (shipped != null) json = shipped.text;
            }
            var saved = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Saved>(json);
            all = saved != null ? saved.tribes : new List<TribeEntry>();
            foreach (var t in all) Mend(t);
        }

        /// Replaces the list in memory without touching any file (used by checks).
        public static void UseForNow(List<TribeEntry> list) => all = list;

        /// Puts anything missing or out of range in a loaded tribe right.
        static void Mend(TribeEntry t)
        {
            if (string.IsNullOrWhiteSpace(t.name)) t.name = t.design.name;
            t.mood = Mathf.Clamp(t.mood, 0, MoodCount - 1);
            t.hut = Mathf.Clamp(t.hut, 0, Huts.Length - 1);
            bool Good(int idea) => idea >= 1 && idea <= IdeaCount;
            if (t.likes == null || t.likes.Length != 2 || !Good(t.likes[0]) || !Good(t.likes[1]) || t.likes[0] == t.likes[1])
                t.likes = new[] { (int)Idea.Cooking, (int)Idea.Baskets };
        }

        public static void Save()
        {
            var json = JsonUtility.ToJson(new Saved { tribes = All }, true);
            var path = TestFile ?? (Application.isEditor ? ProjectFile : PlayerFile);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json);
        }

        /// Picks the tribes for a new game, never the same one twice: the designer's own first (at random), then stand-ins
        /// (also at random) only to fill up to count. They are copies, so changing one in the maker doesn't touch the game.
        public static List<TribeEntry> Pick(int count, System.Random rnd)
        {
            var picked = new List<TribeEntry>();
            void Draw(List<TribeEntry> from)
            {
                while (picked.Count < count && from.Count > 0)
                {
                    int i = rnd.Next(from.Count);
                    picked.Add(from[i].Clone());
                    from.RemoveAt(i);
                }
            }
            Draw(new List<TribeEntry>(All));
            if (picked.Count < count) Draw(StandIns());
            return picked;
        }

        /// Four simple tribes that fill the empty places until the designer has made four.
        public static List<TribeEntry> StandIns()
        {
            Color C(float r, float g, float b) => new Color(r, g, b, 1f);
            var list = new List<TribeEntry>();
            CreatureDesign Make(string name, TribeMood mood, int hut, Idea likes, Idea alsoLikes, Color body, Color accent, CreaturePattern pattern, params float[] spine)
            {
                var d = new CreatureDesign { name = name, bodyColor = body, accentColor = accent, pattern = pattern }.Form(spine);
                list.Add(new TribeEntry { name = name, design = d, mood = (int)mood, hut = hut, likes = new[] { (int)likes, (int)alsoLikes } });
                return d;
            }
            void Legs(CreatureDesign d, float along, string foot, float length, float thick, float back = 0.12f)
            {
                var l = d.AddLegs(along, 128f, foot);
                d.ShapeLeg(l.uid, new Vector3(0.1f, -length * 0.48f, back), new Vector3(0.12f, -length, 0f));
                l.thickness = d.FindLeg(l.pairUid).thickness = thick;
            }

            // Small and round, plant eaters with little arms.
            var m = Make("Mudlarks", TribeMood.Cheerful, 0, Idea.Garden, Idea.Drums, C(0.66f, 0.47f, 0.34f), C(0.96f, 0.7f, 0.4f), CreaturePattern.Spots,
                0.3f, 0.3f, 0.2f, 0.32f, 0.34f, 0.06f, 0.4f, 0.42f, 0f, 0.2f, 0.2f, 0f);
            m.Add("beak", 1f, 0f);
            m.AddPair("eye_brown", 0.86f, 52f, 1.2f);
            m.AddPair("arms", 0.62f, 105f, 0.9f);
            Legs(m, 0.42f, "foot_plain", 0.4f, 1.2f);

            // Low hunters with claws and a back full of spikes.
            var q = Make("Quillbacks", TribeMood.Proud, 1, Idea.Spears, Idea.FacePaint, C(0.75f, 0.3f, 0.34f), C(0.28f, 0.14f, 0.26f), CreaturePattern.Stripes,
                0.27f, 0.25f, 0.16f, 0.25f, 0.27f, 0.08f, 0.34f, 0.37f, 0.02f, 0.3f, 0.33f, 0f, 0.12f, 0.12f, 0.04f);
            q.Add("maw", 1f, 0f);
            q.AddPair("eye_reptile", 0.88f, 52f);
            q.Add("backspikes", 0.64f, 0f, 1.2f);
            q.Add("backspikes", 0.42f, 0f, 1.4f);
            Legs(q, 0.68f, "foot_claw", 0.5f, 1f);
            Legs(q, 0.3f, "foot_claw", 0.5f, 1.1f, -0.12f);

            // Tall, slow-blinking walkers on long legs, who eat anything and sing.
            var f = Make("Driftfolk", TribeMood.Dreamy, 3, Idea.Rafts, Idea.Fishing, C(0.55f, 0.76f, 0.9f), C(0.86f, 0.72f, 0.95f), CreaturePattern.Bands,
                0.24f, 0.24f, 0.5f, 0.15f, 0.17f, 0.3f, 0.25f, 0.29f, 0.02f, 0.24f, 0.27f, 0f, 0.1f, 0.1f, 0.08f);
            f.Add("snout_croon", 1f, 0f);
            f.AddPair("eye_blue", 0.88f, 56f, 1.15f);
            f.AddPair("frill", 0.8f, 85f, 0.8f);
            f.Add("plume", 0f, 0f);
            Legs(f, 0.42f, "foot_plain", 0.95f, 0.8f);

            // Big and heavy, with hooves and a horn.
            var r = Make("Rumblers", TribeMood.Grumpy, 2, Idea.Cooking, Idea.Wall, C(0.5f, 0.55f, 0.46f), C(0.27f, 0.31f, 0.3f), CreaturePattern.Patches,
                0.34f, 0.34f, 0f, 0.44f, 0.48f, 0.05f, 0.48f, 0.52f, 0.04f, 0.4f, 0.42f, 0f, 0.16f, 0.16f, 0f);
            r.Add("snout_land", 1f, 0f);
            r.AddPair("eye_green", 0.87f, 48f, 0.95f);
            r.Add("horn", 0.93f, 0f, 1.2f);
            r.Add("tailclub", 0f, 0f, 0.8f);
            Legs(r, 0.7f, "foot_hoof", 0.52f, 1.6f);
            Legs(r, 0.3f, "foot_hoof", 0.52f, 1.6f, -0.1f);
            return list;
        }
    }
}
