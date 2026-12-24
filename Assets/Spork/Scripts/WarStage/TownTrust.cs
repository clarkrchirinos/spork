using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.WarStage
{
    /// The trust of the two towns that can become your friends. Shells are what everything is paid with on these islands: whoever brings
    /// enough of them is believed. What you do for a town counts too: each of the three things takes a third off the price.
    public partial class Town
    {
        /// What the one at home and the one behind the thick walls ask for.
        public static readonly int[] Prices = { 40, 60 };
        /// So much more while they wait for you to make up for shooting at them.
        public const float SorryShare = 0.5f;

        /// How many shells it is to them in all, and how many of the three things you have done.
        int Asked => kind >= Prices.Length ? 0 : Mathf.CeilToInt(Prices[kind] * (save.sorry ? 1f + SorryShare : 1f));
        static int Done(int step) => Mathf.Clamp(step - 1, 0, 3);
        /// How many more shells until they trust you.
        public int Left => LeftAt(save.step);
        int LeftAt(int step) => save.state != 0 || kind >= Prices.Length ? 0 : Mathf.Max(0, Mathf.CeilToInt(Asked * (3 - Done(step)) / 3f) - save.given);
        /// How far they trust you (0 to 1).
        public float Trust => Peace ? 1f : Asked == 0 ? 0f : Mathf.Clamp01(1f - (float)Left / Asked);
        /// You could give the chief shells now.
        public bool TakesShells => CanTalk && !Peace && game.player.gunAway && Left > 0;
        /// You have enough with you for what is missing.
        public bool Affordable => !Foes && save.state == 0 && !hostile && save.wrongs < 2 && Left > 0 && game.data.war.shells >= Left;

        /// (With what they ask for once this talk is over.)
        string ShellWords(int step) => kind == 0 ? $"Or bring us shells. Whoever gives us {LeftAt(step)} of them means it well." : $"Or pay with shells, like in the old days. For {LeftAt(step)} of them we trust anybody.";

        /// As many as you have, and no more than they ask for. What the chief says to it, and what comes of it.
        public (List<string> lines, Action then) GiveShells()
        {
            var war = game.data.war;
            int many = Mathf.Min(war.shells, Left);
            if (many <= 0) return (new List<string> { $"You have no shells with you. They lie on the beaches, and the {Raiders} have baskets full of them." }, null);
            war.shells -= many;
            save.given += many;
            // (You have met them now.)
            save.step = Mathf.Max(save.step, 1);
            game.noises.Play(Noise.Part);
            Rain(many);
            camps.News($"You gave the {Name} {many} shell{(many == 1 ? "" : "s")}.");
            int left = Left;
            game.Save();
            if (left > 0)
                return (new List<string> { (kind == 0 ? "For us? That is kind of you. " : "Good shells. We know what those are worth. ") + $"Bring us {left} more, and we will trust you." }, null);
            var say = new List<string>();
            if (save.sorry) say.Add("You shot at us. But nobody gives so much away without meaning it. We will forget it.");
            else say.Add(kind == 0 ? "So many shells! Whoever gives us all that doesn't come to take something from us." : "So many shells! Whoever pays like that doesn't need to break our wall.");
            say.Add(kind == 0 ? "We trust you. Let there be peace between us! Our people with spears will leave you alone. Two of ours want to go with you, and we have something for your guns."
                : "We trust you, and the gate stays open. Let there be peace between us! Take something for your guns, and two of ours, if you have room for them.");
            return (say, () => { save.sorry = false; MakePeace(); });
        }

        /// They run through the chief's hands.
        void Rain(int many)
        {
            var puffs = game.look.puffs;
            var from = game.player.Middle + game.player.Look * new Vector3(0f, 0f, 0.6f);
            var way = chief.Middle - from;
            for (int i = 0; i < Mathf.Min(many, 24); i++)
            {
                float t = puffs.R(0.45f, 0.75f);
                puffs.Add(from, way / t + Vector3.up * 2.4f + new Vector3(puffs.R(-0.5f, 0.5f), puffs.R(-0.3f, 0.6f), puffs.R(-0.5f, 0.5f)), t, 0.045f, 0.04f, ShellHunt.Colours[i % 3].all, 2.4f / t * 2f);
            }
        }
    }
}
