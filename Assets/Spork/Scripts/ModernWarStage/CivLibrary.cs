using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.Fish;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// One civilization's creature for the modern war stage, made in the secret civilization maker. The people are called what
    /// their creature is called.
    [Serializable]
    public class CivEntry
    {
        public CreatureDesign design = CreatureDesign.Starter();
        /// Made to fill an empty place, not by the designer.
        public bool standIn;

        public string Name { get => design.name; set => design.name = value; }
        public CivEntry Clone() => JsonUtility.FromJson<CivEntry>(JsonUtility.ToJson(this));
    }

    /// The civilizations' creatures, saved as JSON. In the Unity editor: Assets/Spork/Resources/Civilizations.json (ships with
    /// the game). In a built game: next to the player's data. Every new game draws twelve different ones, the designer's own
    /// first; until there are twelve, simple stand-ins fill the empty places.
    public static class CivLibrary
    {
        /// How many live across the sea in one game.
        public const int PerGame = 12;

        [Serializable]
        class Saved
        {
            public List<CivEntry> civilizations = new List<CivEntry>();
        }

        static List<CivEntry> all;

        /// The designer's own (none to begin with; the stand-ins are not in this list).
        public static List<CivEntry> All
        {
            get
            {
                if (all == null) Load();
                return all;
            }
        }

        public static string ProjectFile => Path.Combine(Application.dataPath, "Spork/Resources/Civilizations.json");
        static string PlayerFile => Path.Combine(Application.persistentDataPath, "civilizations.json");

        /// When set, they are saved to and loaded from here instead (the checks use it so they never change the real list).
        public static string TestFile;

        public static void Load()
        {
            string json = null;
            var path = TestFile ?? (Application.isEditor ? ProjectFile : PlayerFile);
            if (File.Exists(path)) json = File.ReadAllText(path);
            else if (TestFile == null)
            {
                var shipped = Resources.Load<TextAsset>("Civilizations");
                if (shipped != null) json = shipped.text;
            }
            var saved = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Saved>(json);
            all = saved != null ? saved.civilizations : new List<CivEntry>();
            Mend();
        }

        /// Replaces the list in memory without touching any file (used by checks).
        public static void UseForNow(List<CivEntry> list) => all = list;

        /// A file changed by hand could have empty names or two alike: those get a free name.
        static void Mend()
        {
            foreach (var e in all.ToList())
            {
                e.standIn = false;
                if (NameTrouble(e.Name, e) != null) e.Name = FreeName();
            }
        }

        public static void Save()
        {
            var json = JsonUtility.ToJson(new Saved { civilizations = All }, true);
            var path = TestFile ?? (Application.isEditor ? ProjectFile : PlayerFile);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json);
        }

        // ---------- Names ----------

        static bool Same(string a, string b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

        /// Why a civilization can't have this name, in words for the designer (null: it can). except: the one being named.
        public static string NameTrouble(string name, CivEntry except = null)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Give them a name first. You can type it above.";
            foreach (var e in All)
                if (e != except && Same(e.Name, name)) return "You already have a civilization called " + e.Name + ". Give this one another name.";
            return null;
        }

        /// A name for a new one until the designer types a better one.
        public static string FreeName()
        {
            int n = All.Count + 1;
            while (All.Any(e => Same(e.Name, "Civilization " + n))) n++;
            return "Civilization " + n;
        }

        // ---------- Who plays ----------

        /// The stand-ins that can still be needed: none with a name the designer has used, and none once there are twelve.
        public static List<CivEntry> Fillers()
        {
            var free = StandIns().Where(s => !All.Any(e => Same(e.Name, s.Name)));
            return free.Take(Mathf.Max(0, PerGame - All.Count)).ToList();
        }

        /// Draws the civilizations for a new game, never the same one twice: the designer's own first (at random), then
        /// stand-ins only to fill up. They are copies, so changing one in the maker doesn't touch the game.
        public static List<CivEntry> Pick(int count, System.Random rnd)
        {
            var picked = new List<CivEntry>();
            void Draw(List<CivEntry> from)
            {
                while (picked.Count < count && from.Count > 0)
                {
                    int i = rnd.Next(from.Count);
                    picked.Add(from[i].Clone());
                    from.RemoveAt(i);
                }
            }
            Draw(new List<CivEntry>(All));
            if (picked.Count < count) Draw(Fillers());
            return picked;
        }

        /// Twelve simple peoples who fill the empty places until the designer has made twelve.
        public static List<CivEntry> StandIns()
        {
            var list = new List<CivEntry>();
            CreatureDesign d = null;
            // Colours by hue, so that all twelve can be told apart. Then the spine, head to tail: width, height, rise.
            void New(string name, float hue, float sat, float val, Color accent, CreaturePattern pattern, BodyTexture skin, string mouth, string eye, float eyeSize, float eyeAround, params float[] spine)
            {
                d = new CreatureDesign { name = name, bodyColor = Color.HSVToRGB(hue, sat, val), accentColor = accent, pattern = pattern, bodyTexture = skin }.Form(spine);
                d.Add(mouth, 1f, 0f);
                d.AddPair(eye, 0.88f, eyeAround, eyeSize);
                list.Add(new CivEntry { design = d, standIn = true });
            }
            void Legs(float along, string foot, float length, float thick, float back = 0.12f, float outward = 0.12f)
            {
                var l = d.AddLegs(along, 126f, foot);
                d.ShapeLeg(l.uid, new Vector3(outward * 0.8f, -length * 0.48f, back), new Vector3(outward, -length, 0f));
                l.thickness = d.FindLeg(l.pairUid).thickness = thick;
            }
            Color C(float r, float g, float b) => new Color(r, g, b, 1f);
            const BodyTexture sleek = BodyTexture.Smooth, soft = BodyTexture.Normal, rock = BodyTexture.Polygon;

            // An upright pear with short arms and big feet.
            New("Plomkins", 0f, 0.62f, 0.84f, C(1f, 0.86f, 0.62f), CreaturePattern.Saddle, soft, "beak_song", "eye_brown", 1.3f, 46f,
                0.27f, 0.28f, 0.74f, 0.25f, 0.27f, 0.44f, 0.38f, 0.42f, 0.16f, 0.36f, 0.38f, 0f);
            Legs(0.34f, "foot_plain", 0.32f, 1.6f); d.AddPair("arms", 0.66f, 100f, 0.9f); d.Add("crest", 0.9f, 0f, 0.7f);

            // A long, low one that walks on eight legs.
            New("Tarrowicks", 0.075f, 0.7f, 0.93f, C(0.42f, 0.2f, 0.12f), CreaturePattern.Bands, sleek, "snout_land", "eye_green", 0.9f, 54f,
                0.23f, 0.21f, 0.12f, 0.25f, 0.24f, 0.04f, 0.27f, 0.26f, 0f, 0.27f, 0.26f, 0f, 0.27f, 0.26f, 0f, 0.25f, 0.24f, 0f, 0.13f, 0.13f, 0.06f);
            Legs(0.78f, "foot_plain", 0.36f, 0.8f); Legs(0.6f, "foot_plain", 0.36f, 0.8f); Legs(0.42f, "foot_plain", 0.36f, 0.8f); Legs(0.24f, "foot_plain", 0.36f, 0.8f);
            d.Add("bulb_land", 0.95f, 0f, 0.9f);

            // Tall and thin, with wide wings held close.
            New("Velloons", 0.145f, 0.6f, 0.95f, C(0.36f, 0.4f, 0.62f), CreaturePattern.Spots, sleek, "beak", "eye_blue", 1.05f, 58f,
                0.2f, 0.21f, 0.82f, 0.12f, 0.14f, 0.54f, 0.2f, 0.24f, 0.2f, 0.25f, 0.28f, 0f, 0.11f, 0.11f, 0.02f);
            Legs(0.4f, "foot_claw", 0.82f, 0.7f, -0.14f); d.AddPair("wings_big", 0.5f, 70f, 0.8f); d.Add("plume", 0f, 0f, 0.8f);

            // As wide as it is long: a walking cushion with a button nose.
            New("Grubbards", 0.24f, 0.55f, 0.76f, C(0.22f, 0.36f, 0.16f), CreaturePattern.Patches, soft, "snout_croon", "eye_brown", 1f, 34f,
                0.36f, 0.3f, 0.02f, 0.5f, 0.42f, 0.04f, 0.52f, 0.44f, 0.02f, 0.36f, 0.32f, 0f);
            Legs(0.68f, "foot_plain", 0.3f, 1.7f, 0.1f, 0.18f); Legs(0.32f, "foot_plain", 0.3f, 1.7f, -0.1f, 0.18f); d.Add("nose_button", 0.98f, 0f, 1.1f);

            // A leaper on two springs, tail held up.
            New("Skeffles", 0.37f, 0.6f, 0.8f, C(0.95f, 0.95f, 0.7f), CreaturePattern.Stripes, sleek, "beak", "eye_reptile", 1.15f, 50f,
                0.25f, 0.24f, 0.36f, 0.22f, 0.25f, 0.18f, 0.28f, 0.32f, 0f, 0.14f, 0.15f, 0.12f, 0.08f, 0.08f, 0.36f, 0.06f, 0.06f, 0.6f);
            Legs(0.56f, "foot_spring", 0.62f, 1.4f, 0.22f); d.AddPair("frill", 0.84f, 85f, 0.9f);

            // Eyes on stalks over a flat body: it sees everything.
            New("Quorbels", 0.47f, 0.62f, 0.8f, C(0.1f, 0.3f, 0.4f), CreaturePattern.Saddle, sleek, "snout_land", "eye_stalk", 1.2f, 32f,
                0.32f, 0.22f, 0.06f, 0.42f, 0.27f, 0.02f, 0.44f, 0.28f, 0f, 0.34f, 0.23f, 0f, 0.14f, 0.12f, 0.02f);
            Legs(0.7f, "foot_claw", 0.44f, 0.8f, 0.14f, 0.32f); Legs(0.48f, "foot_claw", 0.44f, 0.8f, 0f, 0.36f); Legs(0.26f, "foot_claw", 0.44f, 0.8f, -0.14f, 0.32f);

            // A big chest, small hips, and a horn for show.
            New("Harrumphs", 0.555f, 0.5f, 0.86f, C(0.96f, 0.94f, 0.86f), CreaturePattern.Bands, soft, "maw_howl", "eye_green", 0.9f, 46f,
                0.3f, 0.3f, 0.34f, 0.4f, 0.46f, 0.2f, 0.36f, 0.42f, 0.08f, 0.24f, 0.26f, 0f, 0.1f, 0.1f, 0f);
            Legs(0.7f, "foot_hoof", 0.74f, 1.5f); Legs(0.3f, "foot_hoof", 0.52f, 1.1f, -0.1f); d.Add("horn", 0.92f, 0f, 1.3f);

            // No legs at all: it slides along with its chin up.
            New("Zindlers", 0.625f, 0.62f, 0.9f, C(0.98f, 0.76f, 0.3f), CreaturePattern.Stripes, sleek, "maw", "eye_reptile", 1f, 52f,
                0.24f, 0.22f, 0.62f, 0.19f, 0.2f, 0.4f, 0.22f, 0.22f, 0.14f, 0.25f, 0.24f, 0f, 0.24f, 0.23f, 0f, 0.18f, 0.18f, 0f, 0.09f, 0.09f, 0.02f);
            d.AddPair("arms", 0.74f, 100f, 1f); d.AddPair("frill", 0.88f, 88f, 1.1f);

            // All corners, like something cut out of stone.
            New("Drubbins", 0.71f, 0.42f, 0.72f, C(0.3f, 0.22f, 0.46f), CreaturePattern.Patches, rock, "snout_croon", "eye_blue", 1f, 48f,
                0.32f, 0.34f, 0.12f, 0.36f, 0.42f, 0.06f, 0.38f, 0.46f, 0.02f, 0.28f, 0.34f, 0f);
            Legs(0.64f, "foot_hoof", 0.42f, 1.8f); Legs(0.28f, "foot_hoof", 0.42f, 1.8f, -0.1f); d.Add("backspikes", 0.6f, 0f, 1.1f); d.Add("tailclub", 0f, 0f, 0.9f);

            // Small and quick, with a lamp on its back.
            New("Lanterlings", 0.79f, 0.55f, 0.86f, C(0.98f, 0.86f, 0.4f), CreaturePattern.Spots, soft, "beak_song", "eye_green", 1.35f, 50f,
                0.3f, 0.3f, 0.24f, 0.22f, 0.24f, 0.08f, 0.25f, 0.27f, 0f, 0.12f, 0.12f, 0.04f);
            Legs(0.6f, "foot_plain", 0.44f, 0.9f); Legs(0.3f, "foot_plain", 0.42f, 0.9f, -0.12f); d.Add("bulb_land", 0.5f, 0f, 1.5f);

            // A long neck, a long tail, and a very soft nose.
            New("Ombries", 0.9f, 0.45f, 0.94f, C(0.6f, 0.22f, 0.42f), CreaturePattern.Saddle, soft, "snout_land", "eye_brown", 1.05f, 58f,
                0.22f, 0.21f, 0.9f, 0.14f, 0.15f, 0.66f, 0.15f, 0.17f, 0.4f, 0.24f, 0.28f, 0.12f, 0.33f, 0.36f, 0f, 0.2f, 0.21f, 0f, 0.08f, 0.08f, 0.1f);
            Legs(0.46f, "foot_plain", 0.58f, 1.2f); Legs(0.24f, "foot_plain", 0.56f, 1.2f, -0.1f); d.Add("nose_snuffle", 0.985f, 0f, 1f);

            // Nearly white, thick-coated and slow, with little useless wings.
            New("Wispets", 0.1f, 0.1f, 0.94f, C(0.42f, 0.5f, 0.6f), CreaturePattern.Bands, soft, "beak", "eye_blue", 1.1f, 44f,
                0.3f, 0.31f, 0.3f, 0.36f, 0.4f, 0.1f, 0.44f, 0.5f, 0.02f, 0.3f, 0.32f, 0f, 0.12f, 0.12f, 0f);
            Legs(0.46f, "foot_plain", 0.46f, 1.5f); d.AddPair("wings_small", 0.58f, 74f, 0.9f); d.Add("crest", 0.92f, 0f, 0.9f);
            return list;
        }
    }
}
