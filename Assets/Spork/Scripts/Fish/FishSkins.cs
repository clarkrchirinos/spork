using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;

namespace Spork.Fish
{
    /// The materials of the fishes' skins, one per look. A fish wears the same second colour, belly and pattern as the land
    /// creature it will become.
    public static class FishSkins
    {
        static readonly Dictionary<(Color, BodyTexture, bool), Material> made = new Dictionary<(Color, BodyTexture, bool), Material>();
        static CreatureDesign look;

        /// scales: with fish scales and a pattern (a fish), or plain (a cell's eyelids).
        public static Material Of(Color body, BodyTexture texture = BodyTexture.Smooth, bool scales = true)
        {
            body.a = 1f;
            var key = (body, texture, scales);
            if (made.TryGetValue(key, out var m) && m != null) return m;
            look ??= new CreatureDesign();
            look.bodyColor = body;
            m = new Material(Sea.Skin) { name = "fish skin" };
            m.SetColor("_BaseColor", body);
            m.SetColor("_AccentColor", look.Accent);
            m.SetColor("_BellyColor", look.Belly);
            m.SetFloat("_Pattern", scales ? (float)look.Pattern : 0f);
            m.SetFloat("_Shine", texture == BodyTexture.Smooth ? 0.75f : texture == BodyTexture.Normal ? 0.5f : 0.25f);
            // The polygon skins are made of flat faces: scales would only blur them.
            m.SetFloat("_Scales", !scales || texture == BodyTexture.MorePolygon ? 0f : texture == BodyTexture.Polygon ? 0.35f : 1f);
            made[key] = m;
            return m;
        }
    }
}
