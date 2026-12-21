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

        static readonly string[] Names =
        {
            "Pebblesnout", "Moss Trotter", "Dunehopper", "Brambleback", "Glimmerjaw", "Tusk Wobbler", "Plumtail", "Fernstrider",
            "Cragnipper", "Duskwhistle", "Puddlehorn", "Shellhopper", "Thornwalker", "Bluebell Grazer", "Sunskipper",
            "Mudlark", "Ridgerunner", "Fizzlefin", "Gourdgobbler", "Nettlenose",
        };

        static readonly Color[] Colours =
        {
            new Color(0.78f, 0.62f, 0.42f), new Color(0.45f, 0.7f, 0.45f), new Color(0.95f, 0.8f, 0.5f), new Color(0.5f, 0.35f, 0.5f),
            new Color(0.4f, 0.75f, 0.85f), new Color(0.85f, 0.5f, 0.4f), new Color(0.75f, 0.5f, 0.9f), new Color(0.35f, 0.55f, 0.4f),
            new Color(0.6f, 0.55f, 0.5f), new Color(0.3f, 0.35f, 0.6f), new Color(0.55f, 0.75f, 0.95f), new Color(0.9f, 0.85f, 0.7f),
            new Color(0.45f, 0.4f, 0.3f), new Color(0.5f, 0.6f, 0.95f), new Color(1f, 0.75f, 0.3f), new Color(0.5f, 0.4f, 0.32f),
            new Color(0.8f, 0.45f, 0.25f), new Color(0.4f, 0.85f, 0.75f), new Color(0.95f, 0.6f, 0.2f), new Color(0.6f, 0.75f, 0.4f),
        };

        /// The placeholder species: 20 simple ones (a mix of shy, calm and fierce) and 2 giants, made from the parts list
        /// with a fixed seed so they come out the same every time.
        public static List<SpeciesEntry> Defaults()
        {
            var list = new List<SpeciesEntry>();
            var rnd = new System.Random(3303);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            string Pick(params string[] ids) => ids[rnd.Next(ids.Length)];
            var shapes = new[] { FishShape.Normal, FishShape.Eel, FishShape.Round, FishShape.Flat };
            var textures = new[] { BodyTexture.Smooth, BodyTexture.Normal, BodyTexture.Polygon };
            for (int i = 0; i < Names.Length; i++)
            {
                var kind = (CreatureKind)(i % 3);
                var d = new CreatureDesign { name = Names[i], bodyColor = Colours[i], bodyTexture = textures[rnd.Next(textures.Length)] };
                d.SetShape(shapes[rnd.Next(shapes.Length)], 3 + rnd.Next(4));
                d.Add(kind == CreatureKind.Fierce ? Pick("maw", "maw_howl") : kind == CreatureKind.Shy ? Pick("beak", "beak_song") : Pick("snout_land", "beak", "snout_croon"), 1f, 0f);
                d.AddPair(Pick("eye_blue", "eye_brown", "eye_green", "eye_reptile"), R(0.78f, 0.88f), R(45f, 70f));
                int pairs = 1 + rnd.Next(3);
                for (int p = 0; p < pairs; p++)
                {
                    float along = pairs == 1 ? 0.5f : Mathf.Lerp(0.72f, 0.28f, p / (float)(pairs - 1));
                    var leg = d.AddLegs(along, R(110f, 150f), Pick("foot_plain", "foot_plain", "foot_hoof", "foot_claw", "foot_spring"));
                    d.ShapeLeg(leg.uid, new Vector3(R(0.05f, 0.15f), R(-0.4f, -0.2f), R(-0.1f, 0.15f)), new Vector3(R(0.08f, 0.2f), R(-0.9f, -0.45f), 0f));
                }
                d.lift = 0f;
                if (kind == CreatureKind.Fierce) d.Add(Pick("horn", "backspikes", "tailclub"), kind == CreatureKind.Fierce ? R(0.5f, 0.8f) : 0f, 0f);
                if (rnd.NextDouble() < 0.5) d.Add(Pick("crest", "plume", "bulb_land"), R(0.4f, 0.7f), 0f);
                if (rnd.NextDouble() < 0.3) d.AddPair(Pick("wings_small", "frill", "arms"), R(0.45f, 0.7f), R(70f, 100f));
                list.Add(new SpeciesEntry { design = d, kind = kind });
            }

            var stomper = new CreatureDesign { name = "Mountain Stomper", bodyColor = new Color(0.42f, 0.38f, 0.36f), bodyTexture = BodyTexture.Polygon };
            stomper.SetShape(FishShape.Round, 6);
            stomper.Add("maw_howl", 1f, 0f, 1.4f);
            stomper.AddPair("eye_reptile", 0.86f, 55f, 0.8f);
            foreach (float along in new[] { 0.7f, 0.3f })
            {
                var leg = stomper.AddLegs(along, 140f, "foot_hoof");
                stomper.ShapeLeg(leg.uid, new Vector3(0.1f, -0.35f, 0.05f), new Vector3(0.15f, -0.75f, 0f));
                leg.thickness = 1.7f;
                stomper.FindLeg(leg.pairUid).thickness = 1.7f;
            }
            stomper.Add("backspikes", 0.5f, 0f, 1.4f);
            stomper.Add("tailclub", 0f, 0f, 1.5f);

            var longneck = new CreatureDesign { name = "Treetop Wader", bodyColor = new Color(0.55f, 0.62f, 0.85f), bodyTexture = BodyTexture.Smooth };
            longneck.SetShape(FishShape.Eel, 8);
            longneck.Add("snout_croon", 1f, 0f);
            longneck.AddPair("eye_green", 0.92f, 60f);
            foreach (float along in new[] { 0.6f, 0.35f })
            {
                var leg = longneck.AddLegs(along, 135f, "foot_plain");
                longneck.ShapeLeg(leg.uid, new Vector3(0.08f, -0.45f, 0.1f), new Vector3(0.12f, -0.9f, 0f));
            }
            longneck.Add("plume", 0f, 0f, 1.3f);

            list.Add(new SpeciesEntry { design = stomper, kind = CreatureKind.Giant });
            list.Add(new SpeciesEntry { design = longneck, kind = CreatureKind.Giant });
            return list;
        }
    }
}
