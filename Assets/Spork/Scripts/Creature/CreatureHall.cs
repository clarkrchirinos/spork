using System;
using System.Collections.Generic;
using System.IO;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.Creature
{
    /// The hall of creatures: every creature that has finished the creature stage on this computer, in whichever game. In later games they
    /// live out in space, under the names they were given. The list is in a file of its own, next to the saved game.
    public static class CreatureHall
    {
        public const string FileName = "creature-hall.json";

        [Serializable]
        class Saved
        {
            /// The old saved games were looked through (that happens once).
            public bool brought;
            public List<CreatureDesign> creatures = new List<CreatureDesign>();
        }

        /// When set, this file is the hall (the checks use it, so they never touch the player's own).
        public static string TestFile { get => testFile; set { testFile = value; hall = null; } }
        static string testFile;
        static Saved hall;

        /// (Without a test file, checks have no hall at all.)
        static string FilePath => testFile ?? (Application.isBatchMode || SaveGame.pathOverride != null ? null : Path.Combine(Application.persistentDataPath, FileName));

        static Saved Hall => hall ??= Load();
        public static IReadOnlyList<CreatureDesign> All => Hall.creatures;

        /// Everybody but the one that is played now.
        public static List<CreatureDesign> Others(CreatureDesign playing) =>
            Hall.creatures.FindAll(c => playing == null || !SameName(c, playing) && !SameLooks(c, playing));

        /// A creature has finished the creature stage: from now on it is in the hall, once.
        public static void Keep(CreatureDesign d)
        {
            if (Add(d)) Write();
        }

        static bool Add(CreatureDesign d)
        {
            if (!Whole(d) || Hall.creatures.Exists(c => SameName(c, d) && SameLooks(c, d))) return false;
            var copy = d.Clone();
            copy.name = NameOf(d);
            Hall.creatures.Add(copy);
            return true;
        }

        /// The creatures of the saved games that are already there, from before there was a hall. Those files are only read.
        public static void BringFromOldSaves() => BringFrom(SaveGame.OldSaves());

        public static void BringFrom(IEnumerable<string> files)
        {
            if (Hall.brought) return;
            foreach (var file in files)
            {
                var d = SaveGame.Peek(file);
                // (Before the tribe stage it isn't finished yet.)
                if (d != null && (d.stage == StageHandoff.TribeScene || d.stage == StageHandoff.WarScene || d.stage == StageHandoff.ModernScene)) Add(d.creature);
            }
            Hall.brought = true;
            Write();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AtTheStart()
        {
            if (FilePath != null) BringFromOldSaves();
        }

        // ---------- The same, or another? ----------

        static string NameOf(CreatureDesign d) => string.IsNullOrWhiteSpace(d.name) ? "Walker" : d.name.Trim();
        public static bool SameName(CreatureDesign a, CreatureDesign b) => string.Equals(NameOf(a), NameOf(b), StringComparison.OrdinalIgnoreCase);

        /// (Numbers may differ by a hair, for they have been written and read again.)
        public static bool SameLooks(CreatureDesign a, CreatureDesign b)
        {
            static bool N(float x, float y) => Mathf.Abs(x - y) < 0.002f;
            static bool P(Vector3 x, Vector3 y) => (x - y).sqrMagnitude < 0.00001f;
            static bool C(Color x, Color y) => N(x.r, y.r) && N(x.g, y.g) && N(x.b, y.b);
            if (!C(a.bodyColor, b.bodyColor) || !C(a.Accent, b.Accent) || a.Pattern != b.Pattern || a.bodyTexture != b.bodyTexture) return false;
            if (a.sections.Count != b.sections.Count || a.parts.Count != b.parts.Count || a.legs.Count != b.legs.Count) return false;
            for (int i = 0; i < a.sections.Count; i++)
            {
                var (s, t) = (a.sections[i], b.sections[i]);
                if (!N(s.width, t.width) || !N(s.height, t.height) || !N(s.rise, t.rise) || !N(s.shift, t.shift)) return false;
            }
            for (int i = 0; i < a.parts.Count; i++)
            {
                var (p, q) = (a.parts[i], b.parts[i]);
                if (p.id != q.id || !N(p.along, q.along) || Mathf.Abs(Mathf.DeltaAngle(p.around, q.around)) > 0.1f || !N(p.scale, q.scale) || !P(p.Elbow, q.Elbow) || !P(p.Hand, q.Hand) || !N(p.Thickness, q.Thickness)) return false;
            }
            for (int i = 0; i < a.legs.Count; i++)
            {
                var (l, m) = (a.legs[i], b.legs[i]);
                if (l.footId != m.footId || !N(l.along, m.along) || Mathf.Abs(Mathf.DeltaAngle(l.around, m.around)) > 0.1f || !P(l.knee, m.knee) || !P(l.foot, m.foot) || !N(l.thickness, m.thickness)) return false;
            }
            return true;
        }

        /// Can a body be made of it?
        static bool Whole(CreatureDesign d)
        {
            if (d?.sections == null || d.sections.Count < 2 || d.parts == null || d.legs == null) return false;
            foreach (var s in d.sections) if (s == null || !(s.width > 0f && s.width < 10f && s.height > 0f && s.height < 10f)) return false;
            return d.parts.TrueForAll(p => p != null && CreaturePartCatalog.Get(p.id) != null) && d.legs.TrueForAll(l => l != null);
        }

        // ---------- The file ----------

        static Saved Load()
        {
            var path = FilePath;
            if (path == null) return new Saved();
            if (Read(path) is Saved s) return s;
            // Damaged: it is put aside, not thrown away.
            if (File.Exists(path))
                try { File.Copy(path, path + ".damaged", true); }
                catch (Exception e) { Debug.LogWarning("[Spork] couldn't put the damaged hall aside: " + e.Message); }
            return Read(path + ".bak") ?? new Saved();
        }

        static Saved Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var s = JsonUtility.FromJson<Saved>(File.ReadAllText(path));
                if (s?.creatures == null) return null;
                s.creatures.RemoveAll(c => !Whole(c));
                return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Spork] couldn't read the hall of creatures: " + e.Message);
                return null;
            }
        }

        static void Write()
        {
            var path = FilePath;
            if (path == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // (As the saved game does it: first a spare file, and the one before stays as a backup, unless it was damaged.)
                File.WriteAllText(path + ".tmp", JsonUtility.ToJson(Hall, true));
                if (!File.Exists(path)) File.Move(path + ".tmp", path);
                else File.Replace(path + ".tmp", path, Read(path) != null ? path + ".bak" : null);
            }
            catch (Exception e) { Debug.LogWarning("[Spork] couldn't write the hall of creatures: " + e.Message); }
        }
    }
}
