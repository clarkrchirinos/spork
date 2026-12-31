using System;
using System.Collections.Generic;
using System.IO;
using Spork.Cell;
using UnityEngine;

namespace Spork.Fish
{
    /// What part a designed fish plays in the bay: small prey, normal-sized fish, big predators, or peers that are always
    /// the player's own size (they grow when the player does). Normal is last so fish saved before it keep their kind.
    public enum FishKind { Prey, Peer, Predator, Normal }

    /// One fish the designer made in the secret fish maker.
    [Serializable]
    public class FishEntry
    {
        public FishDesign design = FishDesign.Starter();
        public FishKind kind = FishKind.Peer;

        public FishEntry Clone() => JsonUtility.FromJson<FishEntry>(JsonUtility.ToJson(this));
    }

    /// The other fish of the fish stage, saved as JSON (like the cell stage's CreatureLibrary).
    /// In the Unity editor: Assets/Spork/Resources/Fish.json (ships with the game). In a built game: next to the player's data.
    /// With nothing saved yet, it starts with one placeholder fish of each kind.
    public static class FishLibrary
    {
        [Serializable]
        class Saved
        {
            public List<FishEntry> fish = new List<FishEntry>();
        }

        static List<FishEntry> all;

        public static List<FishEntry> All
        {
            get
            {
                if (all == null) Load();
                return all;
            }
        }

        /// Size compared to the player's fish at the start of the stage (which is normal size, 1). Peers match the player's size now.
        public static float Scale(FishKind k, float playerSize = 1f) => k switch
        {
            FishKind.Prey => 0.45f,
            FishKind.Predator => 2.6f,
            FishKind.Peer => playerSize,
            _ => 1f,
        };

        /// How many of each design swim around at once.
        public static int SpawnCount(FishKind k) => k switch
        {
            FishKind.Prey => 12,
            FishKind.Predator => 3,
            _ => 6,
        };

        /// How much health each kind has (the player has 1).
        public static float Health(FishKind k) => k switch
        {
            FishKind.Prey => 0.2f,
            FishKind.Predator => 3f,
            _ => 1f,
        };

        static string ProjectFile => Path.Combine(Application.dataPath, "Spork/Resources/Fish.json");
        static string PlayerFile => Path.Combine(Application.persistentDataPath, "fish.json");

        public static void Load()
        {
            string json = null;
            if (Application.isEditor && File.Exists(ProjectFile)) json = File.ReadAllText(ProjectFile);
            else if (!Application.isEditor && File.Exists(PlayerFile)) json = File.ReadAllText(PlayerFile);
            else
            {
                var shipped = Resources.Load<TextAsset>("Fish");
                if (shipped != null) json = shipped.text;
            }
            var saved = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Saved>(json);
            all = saved != null && saved.fish.Count > 0 ? saved.fish : Defaults();
        }

        /// Replaces the list in memory without touching any file (used by checks).
        public static void UseForNow(List<FishEntry> list) => all = list;

        public static void Save()
        {
            var json = JsonUtility.ToJson(new Saved { fish = All }, true);
            var path = Application.isEditor ? ProjectFile : PlayerFile;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json);
        }

        /// The placeholder fish: one of each kind, so the bay has life before the designer makes their own.
        public static List<FishEntry> Defaults()
        {
            var minnow = FishDesign.Bare();
            minnow.name = "Minnow";
            minnow.bodyColor = new Color(0.72f, 0.82f, 0.88f);
            minnow.SetShape(FishShape.Normal, 4);
            minnow.Add("lips", 1f, 0f);
            minnow.Add("tailfin", 0f, 0f);
            minnow.AddPair("fisheye", 0.85f, 64f);

            var stripe = FishDesign.Bare();
            stripe.name = "Stripefin";
            stripe.bodyColor = new Color(0.95f, 0.6f, 0.28f);
            stripe.Add("snout", 1f, 0f);
            stripe.Add("tailfin", 0f, 0f);
            stripe.AddPair("sidefins", 0.6f, 105f);
            stripe.Add("backfin", 0.5f, 0f);
            stripe.AddPair("fisheye_brown", 0.86f, 60f);

            var drift = FishDesign.Bare();
            drift.name = "Driftback";
            drift.bodyColor = new Color(0.5f, 0.66f, 0.9f);
            drift.bodyTexture = BodyTexture.Smooth;
            drift.SetShape(FishShape.Flat, 5);
            drift.Add("lips", 1f, 0f);
            drift.Add("tailfin", 0f, 0f);
            drift.Add("backfin", 0.45f, 0f, 1.2f);
            drift.AddPair("fisheye", 0.85f, 66f);

            var gulper = FishDesign.Bare();
            gulper.name = "Gulper";
            gulper.bodyColor = new Color(0.32f, 0.4f, 0.36f);
            gulper.bodyTexture = BodyTexture.Polygon;
            gulper.SetShape(FishShape.Normal, 6);
            gulper.Add("fangs", 1f, 0f, 1.4f);
            gulper.Add("tailfin", 0f, 0f, 1.2f);
            gulper.AddPair("sidefins", 0.65f, 110f);
            gulper.Add("spines", 0.55f, 0f, 1.3f);
            gulper.AddPair("fisheye", 0.88f, 58f, 0.8f);

            return new List<FishEntry>
            {
                new FishEntry { design = minnow, kind = FishKind.Prey },
                new FishEntry { design = stripe, kind = FishKind.Peer },
                new FishEntry { design = gulper, kind = FishKind.Predator },
                new FishEntry { design = drift, kind = FishKind.Normal },
            };
        }
    }
}
