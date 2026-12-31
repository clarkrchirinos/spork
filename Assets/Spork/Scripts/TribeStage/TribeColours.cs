using System.Collections.Generic;
using Spork.Creature;
using UnityEngine;

namespace Spork.TribeStage
{
    /// Every tribe on the island has a colour of its own, never the same as another's: on its houses, its raft, its chief's
    /// headdress and its sign. You get the one nearest to your creature; the strangers the nearest that is still free.
    public static class TribeColours
    {
        /// Round the colour wheel. (Saved by number: only ever add new ones at the end.)
        public static readonly Color[] All =
        {
            new Color(0.88f, 0.12f, 0.14f), new Color(1f, 0.5f, 0.06f), new Color(1f, 0.83f, 0.12f), new Color(0.2f, 0.68f, 0.24f),
            new Color(0.08f, 0.74f, 0.72f), new Color(0.18f, 0.36f, 0.95f), new Color(0.55f, 0.25f, 0.88f), new Color(1f, 0.42f, 0.74f),
        };

        /// The tribe that will live on the island with the mountain of fire wears its colour: orange, or yellow if you are orange.
        public const string Fiery = "Rumblers";
        public static int Fire(int yours) => yours == 1 ? 2 : 1;

        static float Hue(Color c) { Color.RGBToHSV(c, out float h, out _, out _); return h; }
        static float Gap(float a, float b) { float d = Mathf.Abs(a - b); return Mathf.Min(d, 1f - d); }

        /// The colour that suits a creature best and isn't taken. (Next to one that is taken only if it suits much better.)
        public static int For(CreatureDesign d, ICollection<int> taken = null)
        {
            Color.RGBToHSV(d.bodyColor, out float h, out float s, out _);
            // A grey, white or black one goes by its second colour.
            if (s < 0.12f) h = Hue(d.accentColor);
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < All.Length; i++)
            {
                if (taken != null && taken.Contains(i)) continue;
                float far = Gap(h, Hue(All[i]));
                if (taken != null) foreach (int side in new[] { 1, All.Length - 1 }) if (taken.Contains((i + side) % All.Length)) far += 0.05f;
                if (far < least) { least = far; best = i; }
            }
            return best;
        }
    }
}
