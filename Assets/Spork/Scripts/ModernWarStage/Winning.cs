using System.Linq;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// (Saved by number.)
    public enum Way { Force, Trade, Friendship }

    /// The three ways to win a city, and how far each has got (0 to 1).
    public static class Winning
    {
        /// How much of its towers and its hall is broken.
        public static float Fought(Town t)
        {
            if (t.hall == null) return 0f;
            float most = t.hall.most, left = Mathf.Max(0f, t.hall.strength);
            foreach (var f in t.towers) if (f.at != Vector3.zero) { most += f.most; left += Mathf.Max(0f, f.strength); }
            return Mathf.Clamp01(1f - left / most);
        }

        /// How many trips it takes until they would sell: fewer with those who live by trade.
        public static int Trips(Civ c) => c.character == Character.Trading ? 4 : c.character == Character.Fierce ? 9 : 6;
        public static float Traded(Town t, Civ c) => Mathf.Clamp01(t.trips / Trips(c));
        public static float Befriended(Civ c) => Mathf.Clamp01(Mathf.InverseLerp(Mathf.Min(0f, Civ.NatureOf(c.character)), Civ.Delighted, c.Mood));

        /// What they want for a city: less the better they like you, more the richer it is.
        public static int Price(Town t, Civ c) => Mathf.RoundToInt((9600f + 1000f * t.rank) * (0.55f + 0.45f * t.spot.size) * (1.3f - 0.65f * c.Mood) / 100f) * 100;

        /// Why it can't be bought now; null: it can.
        public static string WhyNotSold(Town t, Civ c, int cities, float shells)
        {
            if (c.war) return "You are at war.";
            if (c.character == Character.Fierce && cities == 1) return "They would never sell their last city.";
            int left = Mathf.CeilToInt(Trips(c) - t.trips - 0.01f);
            if (left > 0) return left == 1 ? "After one more trip of your boat they would sell it." : $"After {left} more trips of your boat they would sell it.";
            return shells < Price(t, c) ? $"You need {Price(t, c) - Mathf.FloorToInt(shells)} more shells." : null;
        }

        /// What peace costs: less if you are winning, or if they are afraid of you.
        public static int Peace(Civ c, int cities)
        {
            float beaten = -(c.Of(Deed.Towers) + c.Of(Deed.City) + c.Of(Deed.Vehicles)), afraid = -c.Of(Deed.Warlike);
            return Mathf.RoundToInt((2800f + 1000f * cities) * (c.character == Character.Fierce ? 1.3f : 1f) * Mathf.Clamp(1f - beaten * 1.6f - afraid * 1.2f, 0.25f, 1f) / 100f) * 100;
        }
    }
}
