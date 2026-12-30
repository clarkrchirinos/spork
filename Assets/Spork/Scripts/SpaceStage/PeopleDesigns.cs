using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// How somebody says hello, when they have no words yet.
    public enum Greet { Bow, Hop, Spin, Sway, Nod, Stretch, Shiver, Dance }

    /// One of the 24 peoples as it was thought up: its body, how it says hello, how it builds, and what its great ships are made of. Its colors
    /// come later, for they are others in every game.
    public class PeopleDesign
    {
        public string name;
        /// What one says of them, and their first words to you.
        public string about, hello;
        public CreatureDesign body;
        public Greet greet;
        public CivStyles.Style style;
        public int hull;
        public string[] parts;
        /// How tall they stand (meters).
        public float tall = 1.8f;
    }

    /// The 24 peoples of the stars.
    public static class PeopleDesigns
    {
        public const int Many = 24;
        static List<PeopleDesign> all;
        public static List<PeopleDesign> All => all ??= Make();

        static List<PeopleDesign> Make()
        {
            var list = new List<PeopleDesign>();
            CreatureDesign d = null;
            // The spine goes from head to tail: width, height, rise. (The colors here are only stand-ins.)
            void New(string name, float tall, CreaturePattern pattern, BodyTexture skin, string mouth, string eye, float eyeSize, float eyeAround, params float[] spine)
            {
                // (Who holds their neck up still looks straight ahead: the head lies flat on it.)
                spine[5] = Mathf.Max(spine[5], spine[2] - 0.1f);
                d = new CreatureDesign { name = name, bodyColor = Color.white, accentColor = Color.gray, pattern = pattern, bodyTexture = skin }.Form(spine);
                d.Add(mouth, 1f, 0f);
                if (eye != "") d.AddPair(eye, 0.88f, eyeAround, eyeSize);
                list.Add(new PeopleDesign { name = name, body = d, tall = tall });
            }
            void Legs(float along, string foot, float length, float thick, float back = 0.12f, float outward = 0.12f)
            {
                var l = d.AddLegs(along, 126f, foot);
                d.ShapeLeg(l.uid, new Vector3(outward * 0.8f, -length * 0.48f, back), new Vector3(outward, -length, 0f));
                l.thickness = d.FindLeg(l.pairUid).thickness = thick;
            }
            void Life(Greet greet, CivStyles.Style style, int hull, string sails, string engine, string deck, string about, string hello, params string[] more)
            {
                var p = list[list.Count - 1];
                (p.greet, p.style, p.hull, p.about, p.hello) = (greet, style, hull, about, hello);
                var parts = new List<string> { "ship-" + sails, "ship-" + engine, "ship-" + deck };
                foreach (var m in more) parts.Add("ship-" + m);
                p.parts = parts.ToArray();
            }
            const BodyTexture sleek = BodyTexture.Smooth, soft = BodyTexture.Normal, rock = BodyTexture.Polygon;
            const CreaturePattern spots = CreaturePattern.Spots, stripes = CreaturePattern.Stripes, patches = CreaturePattern.Patches, saddle = CreaturePattern.Saddle, bands = CreaturePattern.Bands, plain = CreaturePattern.Plain;

            // Heavy and slow, with a small head, and eyes that look over everybody.
            New("Ollumbers", 2.5f, saddle, soft, "snout_croon", "eye_stalk", 1.35f, 26f, 0.26f, 0.24f, 0.82f, 0.36f, 0.4f, 0.56f, 0.5f, 0.56f, 0.24f, 0.42f, 0.46f, 0f);
            Legs(0.34f, "foot_plain", 0.36f, 2f); d.AddPair("arms", 0.62f, 100f, 1.3f);
            Life(Greet.Bow, CivStyles.Style.Mounds, 0, "moons", "kettles", "tree", "They never hurry, and forget nothing.", "Sit down first. Then talk.", "lantern");

            // Thin as a reed, on two long legs, with a fan at its neck.
            New("Fennicks", 2.3f, stripes, sleek, "beak", "eye_green", 1.2f, 54f, 0.2f, 0.2f, 1f, 0.11f, 0.12f, 0.72f, 0.12f, 0.13f, 0.42f, 0.21f, 0.24f, 0.12f, 0.13f, 0.14f, 0f);
            Legs(0.32f, "foot_claw", 0.95f, 0.6f, -0.16f); d.AddPair("frill", 0.86f, 80f, 1.5f); d.AddPair("arms", 0.48f, 96f, 0.8f);
            Life(Greet.Stretch, CivStyles.Style.Stilts, 1, "fins", "pipes", "needle", "They see a long way, and tell all of it.", "We saw you coming. For three days!");

            // Small, round and always in a crowd.
            New("Dromblets", 1.1f, spots, soft, "beak_song", "eye_brown", 1.7f, 44f, 0.4f, 0.4f, 0.14f, 0.44f, 0.44f, 0.04f, 0.3f, 0.3f, 0f);
            Legs(0.46f, "foot_spring", 0.3f, 1.3f); d.Add("bulb_land", 0.72f, 0f, 1.3f); d.AddPair("wings_small", 0.5f, 78f, 0.9f);
            Life(Greet.Hop, CivStyles.Style.Caps, 4, "fans", "turbines", "dome", "Where one is, there are twenty.", "Hello! Hello! Hello! Hello!", "pennant");

            // A long body held up like a question mark.
            New("Siskaloos", 2.1f, bands, sleek, "snout_land", "eye_reptile", 1.15f, 50f, 0.24f, 0.21f, 0.92f, 0.16f, 0.17f, 0.8f, 0.17f, 0.19f, 0.44f, 0.24f, 0.24f, 0.08f, 0.26f, 0.25f, 0f, 0.2f, 0.19f, 0f, 0.1f, 0.1f, 0.08f);
            d.AddPair("arms", 0.74f, 98f, 1f); d.AddPair("arms", 0.62f, 98f, 0.8f); d.Add("plume", 0.93f, 0f, 0.9f);
            Life(Greet.Sway, CivStyles.Style.Pots, 2, "ring", "glow", "light", "They think with their whole body.", "Something new. How very pleasant.", "shell");

            // All belly, hardly any head, and a very good mood.
            New("Wobberlins", 1.7f, patches, soft, "snout_croon", "eye_blue", 1.25f, 30f, 0.3f, 0.26f, 0.5f, 0.58f, 0.52f, 0.28f, 0.64f, 0.58f, 0.04f, 0.4f, 0.36f, 0f);
            Legs(0.44f, "foot_plain", 0.24f, 2f, 0.1f, 0.2f); d.AddPair("arms", 0.6f, 94f, 0.9f); d.Add("nose_button", 0.99f, 0f, 1.2f);
            Life(Greet.Shiver, CivStyles.Style.Buds, 4, "moons", "kettles", "bridge", "They laugh before the joke.", "Have you eaten? You have not eaten.", "lantern", "lantern");

            // A shoulder like a hill, tusks and hooves.
            New("Tuskerels", 2.4f, bands, soft, "maw_howl", "eye_brown", 0.85f, 48f, 0.3f, 0.3f, 0.3f, 0.46f, 0.54f, 0.3f, 0.44f, 0.5f, 0.12f, 0.3f, 0.32f, 0.02f, 0.12f, 0.12f, 0f);
            Legs(0.68f, "foot_hoof", 0.72f, 1.8f); Legs(0.3f, "foot_hoof", 0.5f, 1.3f, -0.1f); d.AddPair("horn", 0.95f, 62f, 1.3f); d.Add("backspikes", 0.66f, 0f, 1.2f);
            Life(Greet.Nod, CivStyles.Style.Blocks, 6, "fins", "rockets", "bridge", "They respect whoever doesn't step back.", "Stand straight when you talk to us.", "horns");

            // Wings for a cloak, and a crest like a crown.
            New("Maravants", 2.2f, saddle, sleek, "beak", "eye_blue", 1f, 56f, 0.22f, 0.24f, 0.9f, 0.16f, 0.19f, 0.6f, 0.26f, 0.3f, 0.26f, 0.24f, 0.26f, 0f, 0.1f, 0.1f, 0f);
            Legs(0.36f, "foot_claw", 0.6f, 0.9f, -0.12f); d.AddPair("wings_big", 0.56f, 66f, 1.05f); d.Add("crest", 0.93f, 0f, 1.5f);
            Life(Greet.Bow, CivStyles.Style.Spires, 6, "leaves", "ringjet", "needle", "Every one of them is a prince of something.", "You may speak.", "pennant");

            // Hardly bigger than its own eyes.
            New("Pibbins", 1f, plain, soft, "beak_song", "eye_green", 2.1f, 36f, 0.34f, 0.32f, 0.3f, 0.24f, 0.26f, 0.08f, 0.2f, 0.2f, 0f);
            Legs(0.4f, "foot_plain", 0.3f, 0.8f); d.AddPair("arms", 0.5f, 100f, 0.6f); d.AddPair("frill", 0.8f, 100f, 0.8f);
            Life(Greet.Shiver, CivStyles.Style.Lanterns, 1, "ring", "swivels", "dome", "They are afraid of nearly everything, and go there anyway.", "You are... very big.");

            // Three pairs of thin legs under a flat shell, and eyes on tall stalks.
            New("Cranloes", 1.6f, spots, rock, "snout_land", "eye_stalk", 1.7f, 28f, 0.34f, 0.2f, 0.1f, 0.54f, 0.3f, 0.06f, 0.58f, 0.32f, 0.02f, 0.4f, 0.24f, 0f);
            Legs(0.72f, "foot_claw", 0.6f, 0.7f, 0.16f, 0.46f); Legs(0.48f, "foot_claw", 0.6f, 0.7f, 0f, 0.52f); Legs(0.24f, "foot_claw", 0.6f, 0.7f, -0.16f, 0.46f); d.AddPair("arms", 0.86f, 88f, 1.1f);
            Life(Greet.Dance, CivStyles.Style.Shells, 7, "panels", "swivels", "light", "They walk sideways, also when they talk.", "Not that way. This way. No, that way.", "shell", "shell");

            // A long-tailed runner with a feather mane.
            New("Vashtails", 1.8f, stripes, sleek, "snout_land", "eye_reptile", 1f, 52f, 0.22f, 0.21f, 0.4f, 0.2f, 0.23f, 0.26f, 0.27f, 0.3f, 0.08f, 0.17f, 0.18f, 0.06f, 0.1f, 0.1f, 0.2f, 0.07f, 0.07f, 0.42f, 0.05f, 0.05f, 0.7f);
            Legs(0.62f, "foot_claw", 0.74f, 1.1f, -0.2f); d.AddPair("arms", 0.76f, 104f, 0.8f); d.Add("plume", 0.84f, 0f, 1.2f); d.Add("plume", 0f, 0f, 1f);
            Life(Greet.Spin, CivStyles.Style.Tents, 6, "fins", "thrusters", "bridge", "They race for breakfast.", "Quick! What is it?", "pennant");

            // A soft heap of curls with a snuffling nose.
            New("Nurribees", 1.4f, patches, soft, "snout_land", "eye_brown", 1.3f, 32f, 0.36f, 0.34f, 0.26f, 0.46f, 0.44f, 0.14f, 0.46f, 0.44f, 0.02f, 0.3f, 0.28f, 0f);
            Legs(0.66f, "foot_plain", 0.34f, 1.5f); Legs(0.3f, "foot_plain", 0.34f, 1.5f, -0.1f); d.Add("nose_snuffle", 0.99f, 0f, 1.4f); d.AddPair("bulb_land", 0.7f, 26f, 0.8f);
            Life(Greet.Nod, CivStyles.Style.Hives, 3, "panels", "pipes", "tree", "They smell what kind of day it will be.", "You smell of far away.", "lantern");

            // Dark and slender, with lamps along its back.
            New("Gloamers", 2f, plain, sleek, "maw", "eye_stalk", 1f, 40f, 0.22f, 0.2f, 0.6f, 0.15f, 0.17f, 0.42f, 0.2f, 0.22f, 0.2f, 0.2f, 0.21f, 0f, 0.09f, 0.09f, 0.06f);
            Legs(0.36f, "foot_plain", 0.7f, 0.7f); d.AddPair("arms", 0.62f, 98f, 1.2f); foreach (float a in new[] { 0.78f, 0.56f, 0.34f }) d.Add("bulb_land", a, 0f, 0.9f);
            Life(Greet.Sway, CivStyles.Style.Lanterns, 5, "ring", "glow", "light", "They sleep by day and whisper by night.", "Softly. Somebody is dreaming.", "lantern", "lantern");

            // Prickly all over, and prickly to talk to.
            New("Bristlewicks", 1.5f, bands, rock, "maw", "eye_green", 1.05f, 46f, 0.32f, 0.32f, 0.44f, 0.4f, 0.42f, 0.26f, 0.42f, 0.44f, 0.06f, 0.24f, 0.24f, 0f);
            Legs(0.4f, "foot_claw", 0.4f, 1.5f); d.AddPair("arms", 0.62f, 98f, 0.9f); foreach (float a in new[] { 0.86f, 0.66f, 0.46f, 0.26f }) d.Add("backspikes", a, 0f, 1.1f); d.AddPair("backspikes", 0.56f, 48f, 0.8f);
            Life(Greet.Shiver, CivStyles.Style.Spires, 5, "fins", "ringjet", "needle", "Nobody has ever hugged one. They would like it.", "Not so near. ...Nearer than that.", "horns");

            // A long nose, a longer neck and small round ears of skin.
            New("Hoomalongs", 2.6f, saddle, soft, "snout_croon", "eye_brown", 1f, 58f, 0.23f, 0.22f, 1.3f, 0.13f, 0.14f, 1f, 0.13f, 0.15f, 0.64f, 0.24f, 0.26f, 0.24f, 0.34f, 0.36f, 0.02f, 0.26f, 0.26f, 0f);
            Legs(0.42f, "foot_hoof", 0.6f, 1.2f); Legs(0.14f, "foot_hoof", 0.6f, 1.2f, -0.1f); d.AddPair("frill", 0.93f, 70f, 0.8f);
            Life(Greet.Bow, CivStyles.Style.Stilts, 0, "leaves", "pipes", "tree", "They sing, and one hears it two valleys away.", "Hoooom. Welcome.", "pennant");

            // As light as a leaf: it hardly touches the ground.
            New("Zephandrils", 1.7f, spots, sleek, "beak_song", "eye_blue", 1.35f, 50f, 0.2f, 0.2f, 0.62f, 0.12f, 0.14f, 0.44f, 0.15f, 0.17f, 0.26f, 0.12f, 0.13f, 0.1f, 0.06f, 0.06f, 0f);
            Legs(0.5f, "foot_spring", 0.5f, 0.5f); d.AddPair("wings_big", 0.64f, 74f, 1.1f); d.AddPair("wings_big", 0.46f, 64f, 0.75f); d.Add("plume", 0.95f, 0f, 0.7f);
            Life(Greet.Spin, CivStyles.Style.Buds, 1, "leaves", "glow", "dome", "On windy days nobody goes to school.", "Oh! You are so heavy. How do you do it?");

            // A walking boulder. It may have been asleep for years.
            New("Crundles", 1.8f, patches, rock, "maw_howl", "eye_blue", 0.9f, 40f, 0.38f, 0.36f, 0.1f, 0.56f, 0.6f, 0.14f, 0.6f, 0.64f, 0.06f, 0.44f, 0.46f, 0f);
            Legs(0.7f, "foot_hoof", 0.36f, 2f, 0.1f, 0.2f); Legs(0.3f, "foot_hoof", 0.36f, 2f, -0.1f, 0.2f); d.Add("backspikes", 0.5f, 0f, 1.5f); d.Add("tailclub", 0f, 0f, 1.2f);
            Life(Greet.Nod, CivStyles.Style.Blocks, 2, "panels", "kettles", "bridge", "Their shortest story takes a week.", "Hm. ...Hm. ...Good day.");

            // Long lashes, long legs and a tail like a bell.
            New("Lissabells", 1.9f, stripes, sleek, "snout_land", "eye_blue", 1.45f, 46f, 0.25f, 0.24f, 0.7f, 0.13f, 0.15f, 0.5f, 0.2f, 0.22f, 0.26f, 0.3f, 0.32f, 0.06f, 0.42f, 0.44f, 0f);
            Legs(0.22f, "foot_hoof", 0.62f, 0.7f); d.AddPair("arms", 0.62f, 100f, 0.8f); d.Add("crest", 0.92f, 0f, 0.9f); d.AddPair("frill", 0.1f, 80f, 1.1f);
            Life(Greet.Dance, CivStyles.Style.Pots, 2, "moons", "ringjet", "dome", "Nothing here is done without music.", "Can you dance? You can learn it.", "shell");

            // One big eye would be enough; it has five small ones.
            New("Obbotts", 1.5f, plain, soft, "snout_croon", "", 1f, 0f, 0.46f, 0.5f, 0.4f, 0.42f, 0.48f, 0.22f, 0.36f, 0.4f, 0f);
            foreach (var (a, r, s) in new[] { (0.86f, 0f, 1.5f), (0.8f, 34f, 1.2f), (0.7f, 64f, 0.9f) }) if (r == 0f) d.Add("eye_stalk", a, 0f, s); else d.AddPair("eye_stalk", a, r, s);
            Legs(0.4f, "foot_plain", 0.3f, 1.6f); d.AddPair("arms", 0.5f, 104f, 1f);
            Life(Greet.Hop, CivStyles.Style.Mounds, 4, "ring", "wheels", "light", "They have five eyes and five opinions.", "We see you. All of us see you.", "lantern");

            // Feathered shoulders, a sharp beak and sharper words.
            New("Quillorans", 2.1f, bands, sleek, "beak", "eye_reptile", 0.95f, 52f, 0.24f, 0.25f, 0.76f, 0.24f, 0.28f, 0.56f, 0.36f, 0.4f, 0.3f, 0.24f, 0.26f, 0.02f, 0.1f, 0.1f, 0f);
            Legs(0.38f, "foot_claw", 0.52f, 1.3f, -0.1f); d.AddPair("wings_small", 0.62f, 60f, 1.4f); d.Add("plume", 0.88f, 0f, 1.4f); d.AddPair("plume", 0.72f, 40f, 0.9f); d.AddPair("arms", 0.56f, 104f, 0.9f);
            Life(Greet.Stretch, CivStyles.Style.Keels, 6, "fans", "rockets", "bridge", "They write everything down, and correct it later.", "Name? Reason? ...We shall see.", "pennant");

            // Low and wide, with a mouth for shoveling.
            New("Sandrapeens", 1.2f, spots, soft, "maw", "eye_stalk", 1.1f, 36f, 0.42f, 0.24f, 0.04f, 0.52f, 0.32f, 0.04f, 0.46f, 0.3f, 0.02f, 0.28f, 0.2f, 0f, 0.14f, 0.1f, 0f);
            Legs(0.76f, "foot_claw", 0.28f, 1.4f, 0.1f, 0.34f); Legs(0.34f, "foot_claw", 0.28f, 1.4f, -0.1f, 0.34f); d.Add("tailclub", 0f, 0f, 1f); d.AddPair("frill", 0.78f, 84f, 1.2f);
            Life(Greet.Shiver, CivStyles.Style.Tents, 7, "fins", "wheels", "bridge", "What they find is theirs. What you find, too.", "Nice ship. Is it heavy? Is it yours?", "horns");

            // Eight legs, one after the other, and all of them polite.
            New("Totterbys", 1.3f, saddle, soft, "snout_land", "eye_brown", 1.2f, 46f, 0.28f, 0.27f, 0.34f, 0.25f, 0.25f, 0.18f, 0.28f, 0.28f, 0.04f, 0.28f, 0.28f, 0f, 0.28f, 0.28f, 0f, 0.26f, 0.26f, 0f, 0.14f, 0.14f, 0.06f);
            foreach (float a in new[] { 0.7f, 0.54f, 0.38f, 0.22f }) Legs(a, "foot_plain", 0.32f, 1f); d.Add("crest", 0.93f, 0f, 0.8f); d.AddPair("arms", 0.86f, 100f, 0.6f);
            Life(Greet.Bow, CivStyles.Style.Hives, 5, "panels", "turbines", "tree", "They stand in line, also when they are alone.", "After you. No, please, after you.", "lantern");

            // Folded like an umbrella; when it is glad it opens.
            New("Umbriloos", 2.2f, stripes, sleek, "snout_croon", "eye_green", 1.15f, 50f, 0.2f, 0.18f, 1.05f, 0.34f, 0.2f, 0.86f, 0.15f, 0.16f, 0.52f, 0.14f, 0.15f, 0.2f, 0.18f, 0.18f, 0f);
            Legs(0.2f, "foot_plain", 0.5f, 0.6f); d.AddPair("wings_small", 0.76f, 84f, 1.7f); d.AddPair("wings_small", 0.76f, 40f, 1.3f); d.AddPair("arms", 0.5f, 98f, 0.8f);
            Life(Greet.Stretch, CivStyles.Style.Caps, 7, "moons", "pipes", "dome", "They open when it rains.", "It is a dry day. How sad for you.", "shell");

            // A deer of glass and twigs, that starts at every sound.
            New("Yarrowmins", 2f, spots, sleek, "snout_land", "eye_brown", 1.3f, 58f, 0.2f, 0.2f, 0.78f, 0.13f, 0.15f, 0.54f, 0.2f, 0.24f, 0.26f, 0.24f, 0.27f, 0.12f, 0.2f, 0.22f, 0.12f, 0.08f, 0.08f, 0.18f);
            Legs(0.56f, "foot_hoof", 0.78f, 0.6f); Legs(0.24f, "foot_hoof", 0.76f, 0.6f, -0.12f); d.AddPair("horn", 0.86f, 24f, 1.1f); d.AddPair("horn", 0.8f, 40f, 0.7f);
            Life(Greet.Nod, CivStyles.Style.Spires, 3, "leaves", "swivels", "needle", "They were gone before you came. Now they are back.", "Don't move so fast. Please.");

            // Tin colors, a crooked grin, and pockets full of other people's things.
            New("Kettlejacks", 1.7f, patches, rock, "maw", "eye_reptile", 1.35f, 38f, 0.34f, 0.3f, 0.6f, 0.26f, 0.28f, 0.42f, 0.38f, 0.42f, 0.16f, 0.3f, 0.32f, 0f);
            Legs(0.36f, "foot_plain", 0.42f, 1.4f); d.AddPair("arms", 0.62f, 100f, 1.3f); d.Add("horn", 0.86f, 0f, 0.9f); d.Add("tailclub", 0f, 0f, 0.7f);
            Life(Greet.Dance, CivStyles.Style.Keels, 5, "fans", "wheels", "bridge", "They mend what they broke, for a price.", "Lost something? We may have found it.", "horns", "pennant");
            return list;
        }
    }
}
