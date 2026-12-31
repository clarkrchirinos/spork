using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.ModernWarStage
{
    public enum Character { Careful, Trading, Flying, Fierce }

    /// What somebody across the sea remembers of you. (Saved by number: only ever add new ones at the end.)
    public enum Deed { Nature, Peaceful, Warlike, War, Towers, Vehicles, City, Friends, Rivals, WithRivals, Trade, Gifts, Songs, Feast, Help, LostBoat }

    /// One civilization across the sea: its creature, its character, whom it likes, and what it thinks of you and why.
    public class Civ
    {
        [Serializable] public class Memory { public int deed; public float much; }

        [Serializable]
        public class Save
        {
            public CivEntry creature;
            public int character;
            /// Toward every other one, by number (0 is you, and not used: see mind).
            public float[] feeling;
            public float shells, force, truce;
            public bool war, feasted, asked;
            public float gifts, songs;
            public List<Memory> mind = new List<Memory>();
        }

        /// 1 to 12 (0 is you).
        public int id;
        public CivEntry creature;
        public Character character;
        public Color colour;
        public float[] feeling = new float[CivLibrary.PerGame + 1];
        public float shells, force;
        /// At war with you, and how long after a peace they surely leave you alone.
        public bool war;
        public float truce;
        public List<Memory> mind = new List<Memory>();
        /// How much of presents and music they have had today, and whether there was a feast. asked: they have said that they want to join you.
        public float gifts, songs;
        public bool feasted, asked;
        /// What only the sums need (see CivMind.cs).
        public float think, quarrel, rest;

        public string Name => creature.Name;

        public Save ToSave() => new Save { creature = creature, character = (int)character, feeling = feeling, shells = shells, force = force, truce = truce, war = war, mind = mind, gifts = gifts, songs = songs, feasted = feasted, asked = asked };
        public static Civ Of(Save s, int id) => new Civ { id = id, creature = s.creature, character = (Character)s.character, feeling = s.feeling, shells = s.shells, force = s.force, truce = s.truce, war = s.war, mind = s.mind, gifts = s.gifts, songs = s.songs, feasted = s.feasted, asked = s.asked };

        // ---------- What they think of you ----------

        public class DeedInfo { public string says; public float each, most, half; }
        /// What each deed says, how much one of them counts, how much all of them together at most, and after how many minutes half of it is forgotten (0: never).
        static readonly DeedInfo[] deeds =
        {
            new DeedInfo { most = 1f },
            new DeedInfo { says = "You made peace in the first war.", each = 0.05f, most = 0.2f },
            new DeedInfo { says = "They remember how you won the first war.", each = -0.04f, most = 0.16f },
            new DeedInfo { says = "You are at war with them.", each = -0.35f, most = 0.35f, half = 9f },
            new DeedInfo { says = "You broke their towers.", each = -0.06f, most = 0.3f, half = 16f },
            new DeedInfo { says = "You broke their vehicles.", each = -0.02f, most = 0.18f, half = 12f },
            new DeedInfo { says = "You took a city of theirs.", each = -0.25f, most = 0.5f, half = 40f },
            new DeedInfo { says = "You fight against their friends.", each = -0.1f, most = 0.35f, half = 20f },
            new DeedInfo { says = "You beat their rivals.", each = 0.1f, most = 0.3f, half = 35f },
            new DeedInfo { says = "You help their rivals.", each = -0.02f, most = 0.15f, half = 12f },
            new DeedInfo { says = "You trade with them.", each = 0.05f, most = 0.3f, half = 30f },
            new DeedInfo { says = "They like your presents.", each = 0.02f, most = 0.45f, half = 45f },
            new DeedInfo { says = "They like your music.", each = 0.02f, most = 0.32f, half = 45f },
            new DeedInfo { says = "They still talk about your feast.", each = 0.16f, most = 0.35f, half = 50f },
            new DeedInfo { says = "You helped them when they were attacked.", each = 0.26f, most = 0.5f, half = 70f },
            new DeedInfo { says = "You brought back their lost boat.", each = 0.2f, most = 0.4f, half = 70f },
        };
        public static DeedInfo InfoOf(Deed d) => deeds[(int)d];

        /// What they think of everybody they don't know.
        public static float NatureOf(Character c) => c == Character.Careful ? 0.02f : c == Character.Trading ? 0.1f : c == Character.Flying ? -0.1f : -0.3f;
        string Nature => character == Character.Careful ? "They are careful with everybody." : character == Character.Trading ? "They like everybody who comes to trade." : character == Character.Flying ? "They look down on everybody." : "They love a fight.";
        public string Kind => character == Character.Careful ? "careful, behind high walls" : character == Character.Trading ? "traders, with fast boats" : character == Character.Flying ? "flyers, with thin walls" : "fierce, with heavy vehicles";

        public float Of(Deed d) => mind.Find(m => m.deed == (int)d)?.much ?? 0f;

        /// Something happened that they will remember. times: how often, or how much of one.
        public void Remember(Deed d, float times = 1f)
        {
            var info = InfoOf(d);
            var m = mind.Find(x => x.deed == (int)d);
            if (m == null) mind.Add(m = new Memory { deed = (int)d });
            m.much = Mathf.Clamp(m.much + info.each * times, -info.most, info.most);
        }
        public bool Mind(Deed d) => mind.Exists(m => m.deed == (int)d);
        public void Forget(Deed d) => mind.RemoveAll(m => m.deed == (int)d);

        /// From -1 (furious) to 1 (delighted): the sum of all they remember.
        public float Mood { get { float sum = 0f; foreach (var m in mind) sum += m.much; return Mathf.Clamp(sum, -1f, 1f); } }

        public const float Furious = -0.55f, Angry = -0.25f, Friendly = 0.2f, Fond = 0.5f, Delighted = 0.8f;
        public static readonly string[] Moods = { "Furious", "Angry", "Cool", "Friendly", "Fond of you", "Delighted" };
        public static int MoodOf(float f) => f <= Furious ? 0 : f <= Angry ? 1 : f < Friendly ? 2 : f < Fond ? 3 : f < Delighted ? 4 : 5;
        public int Face => MoodOf(Mood);

        /// Why, in at most three lines: what weighs most, first of all something that goes the way the feeling does.
        public List<string> Why()
        {
            float mood = Mood;
            var all = mind.Where(m => Mathf.Abs(m.much) > 0.025f).OrderByDescending(m => Mathf.Abs(m.much) + (m.much * mood > 0f ? 0.2f : 0f)).Take(3);
            var says = all.Select(m => m.deed == 0 ? Nature : InfoOf((Deed)m.deed).says).ToList();
            if (says.Count == 0) says.Add(Nature);
            return says;
        }

        /// They forget, slowly. (Not the war while it lasts.)
        public void Fade(float dt)
        {
            for (int i = mind.Count - 1; i >= 0; i--)
            {
                var m = mind[i];
                float half = deeds[m.deed].half;
                if (half <= 0f || m.deed == (int)Deed.War && war) continue;
                m.much *= Mathf.Pow(0.5f, dt / (half * 60f));
                if (Mathf.Abs(m.much) < 0.004f) mind.RemoveAt(i);
            }
        }

        // ---------- What they think of each other ----------

        public const float AllyFrom = 0.45f, RivalFrom = -0.4f;
        public bool Likes(int other) => other != id && other > 0 && feeling[other] >= AllyFrom;
        public bool Hates(int other) => other != id && other > 0 && feeling[other] <= RivalFrom;
    }
}
