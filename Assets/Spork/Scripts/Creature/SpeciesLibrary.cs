using System;
using System.Collections.Generic;
using System.IO;
using Spork.Cell;
using Spork.Fish;
using UnityEngine;

namespace Spork.Creature
{
    /// How a wild species acts: shy ones run from you, calm ones mind their own business, fierce ones attack near their
    /// nest, and giants are huge, roam, and can't be befriended.
    public enum CreatureKind { Shy, Calm, Fierce, Giant }

    /// One wild species of the island, made in the secret species maker.
    [Serializable]
    public class SpeciesEntry
    {
        public CreatureDesign design = CreatureDesign.Starter();
        public CreatureKind kind = CreatureKind.Calm;

        public SpeciesEntry Clone() => JsonUtility.FromJson<SpeciesEntry>(JsonUtility.ToJson(this));
    }

    /// The island's wild species, saved as JSON. In the Unity editor: Assets/Spork/Resources/Creatures3D.json (ships with the
    /// game). In a built game: next to the player's data. With nothing saved yet, it starts with 20 placeholder species and
    /// 2 giants.
    public static class SpeciesLibrary
    {
        [Serializable]
        class Saved
        {
            public List<SpeciesEntry> species = new List<SpeciesEntry>();
        }

        static List<SpeciesEntry> all;

        public static List<SpeciesEntry> All
        {
            get
            {
                if (all == null) Load();
                return all;
            }
        }

        /// Size compared to the player's creature at the start of the stage.
        public static float Scale(CreatureKind k) => k switch
        {
            CreatureKind.Shy => 0.75f,
            CreatureKind.Fierce => 1.25f,
            CreatureKind.Giant => 4f,
            _ => 1f,
        };

        static string ProjectFile => Path.Combine(Application.dataPath, "Spork/Resources/Creatures3D.json");
        static string PlayerFile => Path.Combine(Application.persistentDataPath, "creatures3d.json");

        public static void Load()
        {
            string json = null;
            if (Application.isEditor && File.Exists(ProjectFile)) json = File.ReadAllText(ProjectFile);
            else if (!Application.isEditor && File.Exists(PlayerFile)) json = File.ReadAllText(PlayerFile);
            else
            {
                var shipped = Resources.Load<TextAsset>("Creatures3D");
                if (shipped != null) json = shipped.text;
            }
            var saved = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Saved>(json);
            all = saved != null && saved.species.Count > 0 ? saved.species : Defaults();
        }

        /// Replaces the list in memory without touching any file (used by checks).
        public static void UseForNow(List<SpeciesEntry> list) => all = list;

        /// When set, Save writes here instead (the checks use it so they never change the real list).
        public static string TestFile;

        public static void Save()
        {
            var json = JsonUtility.ToJson(new Saved { species = All }, true);
            var path = TestFile ?? (Application.isEditor ? ProjectFile : PlayerFile);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json);
        }

        /// The species the island starts with: 20 of them (a mix of shy, calm and fierce) and 2 giants.
        public static List<SpeciesEntry> Defaults()
        {
            var list = new List<SpeciesEntry>();
            CreatureDesign d = null;

            // Starts a species: its colours, its spine from the head to the tail (width, height, rise), its mouth and its eyes.
            void New(string name, CreatureKind kind, Color body, Color accent, CreaturePattern pattern, BodyTexture skin, string mouth, string eye, float eyeSize, float eyeAround, params float[] spine)
            {
                d = new CreatureDesign { name = name, bodyColor = body, accentColor = accent, pattern = pattern, bodyTexture = skin };
                d.Form(spine);
                d.Add(mouth, 1f, 0f);
                d.AddPair(eye, 1f - Cap(0) * 0.72f / Long(), eyeAround, eyeSize);
                list.Add(new SpeciesEntry { design = d, kind = kind });
            }
            float Cap(int i) => Mathf.Max(d.sections[i].width, d.sections[i].height) * (i == 0 ? 0.95f : 1.1f);
            float Long() => Cap(0) + (d.sections.Count - 1) * FishDesign.Gap + Mathf.Max(0.2f, Cap(d.sections.Count - 1));
            // Where a spine section is, as "along" (0 the tail's tip, 1 the nose).
            float At(float section) => 1f - (Cap(0) + section * FishDesign.Gap) / Long();
            void Legs(float section, float around, string foot, float length, float thick = 1f, float back = 0.12f, float outward = 0.12f)
            {
                var l = d.AddLegs(At(section), around, foot);
                d.ShapeLeg(l.uid, new Vector3(outward * 0.8f, -length * 0.48f, back), new Vector3(outward, -length, 0f));
                l.thickness = thick;
                d.FindLeg(l.pairUid).thickness = thick;
                d.lift = 0f;
            }
            void Top(string id, float section, float size = 1f) => d.Add(id, At(section), 0f, size);
            void Pair(string id, float section, float around, float size = 1f) => d.AddPair(id, At(section), around, size);
            void Tail(string id, float size = 1f) => d.Add(id, 0f, 0f, size);
            Color C(float r, float g, float b) => new Color(r, g, b, 1f);
            const CreatureKind shy = CreatureKind.Shy, calm = CreatureKind.Calm, fierce = CreatureKind.Fierce;
            const BodyTexture sleek = BodyTexture.Smooth, soft = BodyTexture.Normal, rock = BodyTexture.Polygon;

            New("Pebblesnout", shy, C(0.8f, 0.64f, 0.44f), C(0.5f, 0.32f, 0.22f), CreaturePattern.Patches, soft, "beak_song", "eye_brown", 1f, 56f,
                0.24f, 0.24f, 0.02f, 0.3f, 0.28f, -0.02f, 0.44f, 0.4f, 0f, 0.36f, 0.32f, 0f, 0.13f, 0.13f, 0f);
            Legs(1.2f, 125f, "foot_plain", 0.42f, 1.2f); Legs(3f, 125f, "foot_plain", 0.42f, 1.2f); Top("bulb_land", 0.4f);

            New("Moss Trotter", calm, C(0.45f, 0.72f, 0.45f), C(0.9f, 0.9f, 0.55f), CreaturePattern.Spots, soft, "snout_land", "eye_green", 0.95f, 60f,
                0.2f, 0.2f, 0.6f, 0.15f, 0.18f, 0.36f, 0.27f, 0.33f, 0f, 0.28f, 0.32f, 0f, 0.25f, 0.28f, 0.03f, 0.1f, 0.11f, 0.1f);
            Legs(2f, 130f, "foot_hoof", 0.85f, 0.85f); Legs(4f, 130f, "foot_hoof", 0.85f, 0.9f, -0.12f); Pair("frill", 0.9f, 80f, 0.8f);

            New("Dunehopper", fierce, C(0.95f, 0.79f, 0.5f), C(0.72f, 0.36f, 0.2f), CreaturePattern.Bands, sleek, "maw", "eye_green", 1f, 50f,
                0.26f, 0.25f, 0.5f, 0.21f, 0.24f, 0.26f, 0.29f, 0.35f, 0.02f, 0.27f, 0.3f, -0.05f, 0.14f, 0.15f, -0.06f, 0.08f, 0.08f, 0.04f);
            Legs(2.7f, 115f, "foot_spring", 0.72f, 1.5f, 0.2f, 0.16f); Pair("arms", 1.6f, 110f, 0.85f); Top("horn", 0.1f, 0.9f);

            New("Brambleback", shy, C(0.62f, 0.44f, 0.66f), C(0.34f, 0.2f, 0.42f), CreaturePattern.Saddle, soft, "beak", "eye_blue", 1.1f, 58f,
                0.25f, 0.25f, -0.06f, 0.36f, 0.4f, 0f, 0.42f, 0.46f, 0.02f, 0.26f, 0.28f, -0.03f);
            Legs(0.9f, 135f, "foot_plain", 0.4f, 1.1f); Legs(2.4f, 135f, "foot_plain", 0.4f, 1.1f); Top("backspikes", 1.1f, 1.2f); Top("backspikes", 2.1f, 1.1f);

            New("Glimmerjaw", calm, C(0.4f, 0.76f, 0.86f), C(0.12f, 0.36f, 0.58f), CreaturePattern.Stripes, sleek, "snout_land", "eye_brown", 1f, 56f,
                0.25f, 0.23f, 0.12f, 0.23f, 0.24f, 0.05f, 0.26f, 0.28f, 0f, 0.26f, 0.27f, 0f, 0.23f, 0.24f, 0f, 0.16f, 0.17f, 0.04f, 0.08f, 0.08f, 0.12f);
            Legs(1.2f, 120f, "foot_plain", 0.5f, 0.85f); Legs(2.8f, 120f, "foot_plain", 0.5f, 0.85f); Legs(4.4f, 120f, "foot_plain", 0.5f, 0.85f); Tail("plume"); Pair("frill", 0.8f, 85f, 0.8f);

            New("Tusk Wobbler", fierce, C(0.84f, 0.5f, 0.4f), C(0.45f, 0.2f, 0.2f), CreaturePattern.Saddle, soft, "maw_howl", "eye_reptile", 0.9f, 48f,
                0.33f, 0.33f, -0.04f, 0.42f, 0.48f, 0.05f, 0.4f, 0.46f, 0.03f, 0.31f, 0.34f, -0.02f, 0.14f, 0.15f, 0f);
            Legs(1f, 130f, "foot_hoof", 0.55f, 1.5f); Legs(2.9f, 130f, "foot_hoof", 0.5f, 1.3f, -0.1f); Top("crest", 1f, 0.9f); Tail("tailclub", 0.8f);

            New("Plumtail", shy, C(0.76f, 0.52f, 0.9f), C(0.98f, 0.8f, 0.55f), CreaturePattern.Spots, sleek, "beak", "eye_blue", 1.05f, 58f,
                0.2f, 0.2f, 0.5f, 0.13f, 0.15f, 0.24f, 0.27f, 0.31f, 0f, 0.23f, 0.26f, 0.03f, 0.1f, 0.1f, 0.12f);
            Legs(2.4f, 125f, "foot_claw", 0.72f, 0.75f, -0.14f); Tail("plume", 1.3f); Pair("wings_small", 1.9f, 75f);

            New("Fernstrider", calm, C(0.38f, 0.6f, 0.44f), C(0.16f, 0.34f, 0.28f), CreaturePattern.Stripes, sleek, "snout_croon", "eye_reptile", 0.95f, 60f,
                0.19f, 0.19f, 0.6f, 0.13f, 0.15f, 0.42f, 0.17f, 0.21f, 0.14f, 0.31f, 0.35f, 0f, 0.27f, 0.3f, 0f, 0.12f, 0.13f, 0.06f);
            Legs(3.3f, 120f, "foot_claw", 0.95f, 1.05f, -0.16f); Top("crest", 0.5f, 0.75f); Tail("plume", 0.8f);

            New("Cragnipper", fierce, C(0.66f, 0.61f, 0.56f), C(0.36f, 0.32f, 0.36f), CreaturePattern.Patches, rock, "maw_howl", "eye_green", 0.9f, 46f,
                0.3f, 0.26f, 0f, 0.42f, 0.32f, 0f, 0.46f, 0.36f, 0.02f, 0.38f, 0.3f, 0f, 0.16f, 0.15f, 0f);
            Legs(0.8f, 100f, "foot_claw", 0.5f, 1.1f, 0.16f, 0.3f); Legs(1.9f, 100f, "foot_claw", 0.5f, 1.1f, 0f, 0.34f); Legs(3f, 100f, "foot_claw", 0.5f, 1.1f, -0.16f, 0.3f); Top("horn", 0.2f, 1.1f); Top("backspikes", 1.9f);

            New("Duskwhistle", shy, C(0.4f, 0.45f, 0.75f), C(0.72f, 0.85f, 1f), CreaturePattern.Spots, soft, "beak_song", "eye_blue", 1.25f, 52f,
                0.28f, 0.28f, 0.38f, 0.19f, 0.21f, 0.14f, 0.26f, 0.29f, 0f, 0.14f, 0.15f, -0.02f);
            Legs(2f, 125f, "foot_plain", 0.52f, 1f); Pair("arms", 1.2f, 105f, 0.8f);

            New("Puddlehorn", calm, C(0.56f, 0.75f, 0.93f), C(0.3f, 0.45f, 0.72f), CreaturePattern.Saddle, soft, "snout_land", "eye_green", 0.85f, 46f,
                0.31f, 0.3f, -0.06f, 0.36f, 0.39f, 0f, 0.43f, 0.45f, 0f, 0.4f, 0.42f, 0f, 0.15f, 0.16f, 0.02f);
            Legs(1f, 130f, "foot_hoof", 0.5f, 1.6f); Legs(3f, 130f, "foot_hoof", 0.5f, 1.6f); Top("horn", -0.35f, 1.1f); Top("horn", 0.2f, 0.7f);

            New("Shellhopper", fierce, C(0.93f, 0.86f, 0.68f), C(0.45f, 0.6f, 0.36f), CreaturePattern.Patches, sleek, "maw", "eye_brown", 1.2f, 30f,
                0.38f, 0.27f, 0.12f, 0.43f, 0.35f, 0.05f, 0.34f, 0.31f, -0.04f, 0.17f, 0.16f, -0.1f);
            Legs(0.8f, 120f, "foot_spring", 0.45f, 0.9f, 0.1f, 0.14f); Legs(2.1f, 105f, "foot_spring", 0.48f, 1.5f, 0.26f, 0.26f); Top("backspikes", 1.3f, 0.9f);

            New("Thornwalker", shy, C(0.62f, 0.52f, 0.38f), C(0.3f, 0.24f, 0.18f), CreaturePattern.Bands, soft, "beak", "eye_brown", 0.95f, 58f,
                0.19f, 0.19f, 0.24f, 0.15f, 0.16f, 0.12f, 0.19f, 0.21f, 0.02f, 0.2f, 0.22f, 0f, 0.16f, 0.17f, 0.02f, 0.1f, 0.1f, 0.1f, 0.06f, 0.06f, 0.24f);
            Legs(1.8f, 115f, "foot_claw", 0.85f, 0.65f, 0.12f, 0.2f); Legs(3.8f, 115f, "foot_claw", 0.85f, 0.65f, -0.12f, 0.2f); Top("backspikes", 2.8f, 0.8f);

            New("Bluebell Grazer", calm, C(0.55f, 0.63f, 0.96f), C(0.95f, 0.75f, 0.95f), CreaturePattern.Spots, sleek, "snout_croon", "eye_blue", 1f, 58f,
                0.21f, 0.21f, 0.58f, 0.14f, 0.16f, 0.44f, 0.17f, 0.2f, 0.16f, 0.33f, 0.37f, 0f, 0.33f, 0.36f, 0f, 0.17f, 0.18f, 0f, 0.08f, 0.08f, 0.1f);
            Legs(2.9f, 130f, "foot_plain", 0.62f, 1.25f); Legs(4.3f, 130f, "foot_plain", 0.6f, 1.25f); Pair("wings_small", 3.1f, 65f);

            New("Sunskipper", fierce, C(1f, 0.73f, 0.28f), C(0.75f, 0.22f, 0.16f), CreaturePattern.Stripes, sleek, "maw", "eye_reptile", 0.95f, 52f,
                0.26f, 0.24f, 0.34f, 0.18f, 0.2f, 0.18f, 0.25f, 0.31f, 0f, 0.23f, 0.27f, 0f, 0.13f, 0.14f, 0.04f, 0.08f, 0.09f, 0.12f, 0.05f, 0.05f, 0.2f);
            Legs(2.9f, 118f, "foot_claw", 0.78f, 1.25f, 0.18f); Pair("arms", 1.8f, 115f, 0.7f); Top("crest", 0.5f, 0.75f);

            New("Mudlark", shy, C(0.62f, 0.5f, 0.4f), C(0.92f, 0.62f, 0.4f), CreaturePattern.Saddle, soft, "beak", "eye_blue", 1.15f, 58f,
                0.23f, 0.23f, 0.22f, 0.27f, 0.29f, 0.04f, 0.25f, 0.27f, 0f, 0.1f, 0.1f, 0.06f);
            Legs(1.4f, 130f, "foot_claw", 0.46f, 0.7f, -0.1f); Pair("wings_small", 1f, 80f, 0.9f); Tail("plume", 0.8f);

            New("Ridgerunner", calm, C(0.83f, 0.48f, 0.28f), C(0.98f, 0.84f, 0.6f), CreaturePattern.Bands, soft, "snout_land", "eye_brown", 0.95f, 58f,
                0.21f, 0.2f, 0.3f, 0.16f, 0.18f, 0.18f, 0.24f, 0.32f, 0f, 0.22f, 0.26f, 0.02f, 0.21f, 0.24f, 0.04f, 0.1f, 0.1f, 0.02f, 0.06f, 0.06f, 0.1f);
            Legs(2f, 130f, "foot_claw", 0.78f, 0.85f); Legs(4f, 130f, "foot_claw", 0.8f, 1f, -0.14f); Top("crest", 1f, 0.7f);

            New("Fizzlefin", fierce, C(0.4f, 0.84f, 0.74f), C(0.1f, 0.4f, 0.48f), CreaturePattern.Bands, sleek, "maw_howl", "eye_blue", 0.95f, 50f,
                0.3f, 0.26f, 0.06f, 0.29f, 0.3f, 0.02f, 0.32f, 0.36f, 0f, 0.26f, 0.28f, 0f, 0.15f, 0.17f, 0f, 0.08f, 0.09f, 0.08f);
            Legs(1.2f, 115f, "foot_claw", 0.48f, 1.1f, 0.1f, 0.2f); Legs(3f, 115f, "foot_claw", 0.48f, 1.1f, -0.1f, 0.2f); Top("crest", 1.9f, 1.4f); Pair("frill", 0.6f, 75f);

            New("Gourdgobbler", shy, C(0.96f, 0.62f, 0.24f), C(0.62f, 0.28f, 0.1f), CreaturePattern.Stripes, soft, "beak_song", "eye_reptile", 1f, 54f,
                0.29f, 0.3f, 0.02f, 0.52f, 0.52f, 0f, 0.48f, 0.48f, 0f, 0.17f, 0.18f, 0.04f);
            Legs(0.9f, 138f, "foot_plain", 0.32f, 1.2f); Legs(2f, 138f, "foot_plain", 0.32f, 1.2f); Top("bulb_land", 0f, 0.9f);

            New("Nettlenose", calm, C(0.65f, 0.8f, 0.42f), C(0.36f, 0.45f, 0.2f), CreaturePattern.Saddle, soft, "snout_croon", "eye_brown", 0.95f, 56f,
                0.19f, 0.19f, -0.02f, 0.25f, 0.28f, 0.02f, 0.34f, 0.38f, 0.02f, 0.31f, 0.33f, 0f, 0.16f, 0.17f, 0.02f, 0.09f, 0.09f, 0.12f);
            Legs(1.6f, 130f, "foot_claw", 0.48f, 1.2f); Legs(3f, 130f, "foot_plain", 0.48f, 1.2f); Pair("frill", 0.9f, 80f, 0.85f); Pair("stink", 3.6f, 95f, 0.7f);

            New("Mountain Stomper", CreatureKind.Giant, C(0.56f, 0.52f, 0.52f), C(0.34f, 0.4f, 0.32f), CreaturePattern.Patches, rock, "maw_howl", "eye_reptile", 0.75f, 50f,
                0.32f, 0.3f, -0.02f, 0.44f, 0.46f, 0.02f, 0.58f, 0.6f, 0.05f, 0.58f, 0.58f, 0.03f, 0.42f, 0.42f, 0f, 0.2f, 0.2f, 0f);
            Legs(1.3f, 135f, "foot_hoof", 0.62f, 1.8f); Legs(3.6f, 135f, "foot_hoof", 0.62f, 1.8f); Top("backspikes", 1.4f, 1.3f); Top("backspikes", 2.4f, 1.5f); Top("backspikes", 3.4f, 1.3f); Tail("tailclub", 1.3f);

            New("Treetop Wader", CreatureKind.Giant, C(0.56f, 0.64f, 0.87f), C(0.3f, 0.35f, 0.62f), CreaturePattern.Patches, sleek, "snout_croon", "eye_green", 0.95f, 60f,
                0.2f, 0.2f, 0.6f, 0.13f, 0.14f, 0.6f, 0.14f, 0.16f, 0.42f, 0.2f, 0.24f, 0.12f, 0.38f, 0.42f, 0f, 0.38f, 0.42f, 0f, 0.24f, 0.26f, 0f, 0.12f, 0.12f, 0.02f, 0.06f, 0.06f, 0.1f);
            Legs(3.9f, 130f, "foot_plain", 1.05f, 1.35f); Legs(5.5f, 130f, "foot_plain", 1.05f, 1.35f, -0.12f); Top("crest", 0.4f, 0.7f);
            return list;
        }
    }
}
