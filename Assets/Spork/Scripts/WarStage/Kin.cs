using System.Collections.Generic;
using Spork.Creature;
using Spork.Fish;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The other tribes were once yours: long ago they sailed away, and in all those years they changed. So each is a version of your
    /// creature: the same parts in the same places, but another build and colour, and something of its own.
    public static class Kin
    {
        /// The weak town, the thick walls, the big guns, and the best at everything.
        public const int Village = 0, Walls = 1, Guns = 2, Best = 3;

        struct Build { public float headW, headH, chest, belly, tail, legs, thick, eyes; public CreaturePattern pattern; }
        static readonly Build[] Builds =
        {
            // Small and round, with big eyes.
            new Build { headW = 1.12f, headH = 1.14f, chest = 1.08f, belly = 1.24f, tail = 1.05f, legs = 0.74f, thick = 1.05f, eyes = 1.3f, pattern = CreaturePattern.Patches },
            // Broad and heavy, close to the ground.
            new Build { headW = 1.1f, headH = 0.96f, chest = 1.3f, belly = 1.34f, tail = 1.3f, legs = 0.86f, thick = 1.6f, eyes = 0.9f, pattern = CreaturePattern.Bands },
            // All head and shoulders.
            new Build { headW = 1.26f, headH = 1.22f, chest = 1.26f, belly = 0.96f, tail = 0.88f, legs = 1.04f, thick = 1.3f, eyes = 0.95f, pattern = CreaturePattern.Stripes },
            // Slim, on long legs.
            new Build { headW = 0.92f, headH = 0.94f, chest = 0.86f, belly = 0.78f, tail = 0.8f, legs = 1.3f, thick = 0.9f, eyes = 1.08f, pattern = CreaturePattern.Spots },
        };

        /// Your creature after some of those years (much: 0 just like you, 1 as they are today).
        public static CreatureDesign Of(CreatureDesign you, int kind, Color colour, float much = 1f)
        {
            var d = you.Clone();
            var b = Builds[Mathf.Clamp(kind, 0, Builds.Length - 1)];
            float M(float full) => Mathf.Lerp(1f, full, much);
            int n = d.sections.Count;
            for (int i = 0; i < n; i++)
            {
                float u = n > 1 ? i / (n - 1f) : 0f;
                // (From the head over the chest and the belly to the tail.)
                float Along(float head) => u < 0.33f ? Mathf.Lerp(head, b.chest, u / 0.33f) : u < 0.66f ? Mathf.Lerp(b.chest, b.belly, (u - 0.33f) / 0.33f) : Mathf.Lerp(b.belly, b.tail, (u - 0.66f) / 0.34f);
                var s = d.sections[i];
                s.width = Mathf.Clamp(s.width * M(Along(b.headW)), 0.06f, 0.95f);
                s.height = Mathf.Clamp(s.height * M(Along(b.headH)), 0.06f, 0.95f);
            }
            foreach (var l in d.legs)
            {
                l.knee *= M(b.legs);
                l.foot *= M(b.legs);
                l.thickness *= M(b.thick);
                l.planted = true;
                l.Clamp();
            }
            // (How high it stands comes from its legs.)
            d.lift = 0f;

            Color.RGBToHSV(d.bodyColor, out float h, out float s0, out float v);
            Color.RGBToHSV(colour, out float h1, out float s1, out float v1);
            var theirs = Color.HSVToRGB(h1, Mathf.Clamp(Mathf.Lerp(s0, s1, 0.5f) * 0.82f, 0.36f, 0.78f), Mathf.Clamp(Mathf.Lerp(v, v1, 0.4f), 0.5f, 0.95f));
            if (d.accentColor.a > 0.5f)
            {
                Color.RGBToHSV(d.accentColor, out float ah, out float asat, out float av);
                var other = Color.HSVToRGB(Mathf.Repeat(ah + h1 - h, 1f), asat, av);
                d.accentColor = Color.Lerp(d.accentColor, other, much);
                d.accentColor.a = 1f;
            }
            d.bodyColor = Color.Lerp(d.bodyColor, theirs, much);
            d.bodyColor.a = 1f;
            if (much >= 0.5f) d.pattern = b.pattern == you.Pattern ? CreaturePattern.Saddle : b.pattern;

            foreach (var p in d.parts)
                if (CreaturePartCatalog.Get(p.id)?.group == CreaturePartGroup.Eyes) p.scale *= M(b.eyes);
            if (much < 0.6f) return d;
            // Something of their own, growing in.
            float grown = Mathf.InverseLerp(0.4f, 1f, much);
            switch (kind)
            {
                case Village: Own(d, "nose_button", 0.95f, 0f, 1.2f * grown); Own(d, "frill", 0.7f, 90f, 0.8f * grown); break;
                case Walls: Own(d, "backspikes", 0.52f, 0f, 1.15f * grown); Own(d, "backspikes", 0.3f, 0f, 0.95f * grown); Own(d, "tailclub", 0f, 0f, grown); break;
                case Guns: Own(d, "horn", 0.95f, 0f, 1.15f * grown); Own(d, "horn", 0.88f, 38f, 0.85f * grown); break;
                default: Own(d, "crest", 0.5f, 0f, 1.2f * grown); Own(d, "plume", 0f, 0f, 1.1f * grown); break;
            }
            return d;
        }

        /// A part more, in its place and its twin on the other side, unless something else is there. One you have already grows bigger.
        static void Own(CreatureDesign d, string id, float along, float around, float size)
        {
            var def = CreaturePartCatalog.Get(id);
            var same = d.parts.FindAll(p => p.id == id);
            if (def == null || same.Exists(p => Mathf.Abs(p.along - along) < 0.12f)) { foreach (var p in same) p.scale = Mathf.Min(1.9f, p.scale * 1.25f); return; }
            foreach (var p in d.parts)
            {
                if (def.mount == CreaturePartDef.Mount.Tail && CreaturePartCatalog.Get(p.id)?.mount == CreaturePartDef.Mount.Tail) return;
                if (def.mount != CreaturePartDef.Mount.Tail && Mathf.Abs(p.along - along) < 0.09f && Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(p.around, around)), Mathf.Abs(Mathf.DeltaAngle(p.around, -around))) < 24f) return;
            }
            d.AddPair(id, along, around, size);
        }

        /// Makes all the tribes of a game out of your chief, once. They keep their names, huts and colours.
        public static void Make(WarSave war)
        {
            if (war.kin) return;
            war.kin = true;
            Color C(int i) => TribeColours.All[Mathf.Clamp(i, 0, TribeColours.All.Length - 1)];
            war.town.tribe.design = Of(war.chief, Village, C(war.town.colour));
            for (int i = 0; i < war.isles.Count; i++) war.isles[i].tribe.design = Of(war.chief, i + 1, C(war.isles[i].colour));
            war.raiders.design = Of(war.chief, Best, C(war.raiderColour));
        }
    }
}
