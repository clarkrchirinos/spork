using System.Collections.Generic;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.UI
{
    /// Small pictures of the tribe stage's things and ideas, drawn in code (until there are drawings). Each is a few fat lines
    /// laid over each other: from one end to the other, with its own thickness at both ends.
    public static class Pictures
    {
        const int Size = 112;
        static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();

        /// A pad to draw on: 0..100 both ways, from the bottom left.
        class Pad
        {
            public readonly Color[] px = new Color[Size * Size];

            public Pad Line(Color c, float x0, float y0, float r0, float x1, float y1, float r1)
            {
                const float k = 100f / Size;
                float dx = x1 - x0, dy = y1 - y0, len = Mathf.Max(1e-4f, dx * dx + dy * dy), r = Mathf.Max(r0, r1) + 2f;
                int ax = Mathf.Max(0, (int)((Mathf.Min(x0, x1) - r) / k)), bx = Mathf.Min(Size - 1, (int)((Mathf.Max(x0, x1) + r) / k));
                int ay = Mathf.Max(0, (int)((Mathf.Min(y0, y1) - r) / k)), by = Mathf.Min(Size - 1, (int)((Mathf.Max(y0, y1) + r) / k));
                for (int y = ay; y <= by; y++)
                    for (int x = ax; x <= bx; x++)
                    {
                        float qx = (x + 0.5f) * k, qy = (y + 0.5f) * k, t = Mathf.Clamp01(((qx - x0) * dx + (qy - y0) * dy) / len);
                        float ex = qx - x0 - dx * t, ey = qy - y0 - dy * t;
                        float a = Mathf.Clamp01((Mathf.Lerp(r0, r1, t) - Mathf.Sqrt(ex * ex + ey * ey)) / k + 0.5f);
                        if (a <= 0f) continue;
                        var was = px[y * Size + x];
                        var now = Color.Lerp(was.a > 0f ? was : c, c, a);
                        now.a = Mathf.Max(was.a, a);
                        px[y * Size + x] = now;
                    }
                return this;
            }

            public Pad Dot(Color c, float x, float y, float r) => Line(c, x, y, r, x, y, r);
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);
        static readonly Color Red = C(0.92f, 0.24f, 0.22f), Meat = C(0.8f, 0.34f, 0.28f), Bone = C(0.98f, 0.95f, 0.85f), Bark = C(0.58f, 0.37f, 0.24f), Pale = C(0.86f, 0.66f, 0.44f),
            Grey = C(0.62f, 0.62f, 0.68f), Light = C(0.8f, 0.8f, 0.85f), Pink = C(1f, 0.76f, 0.7f), Orange = C(1f, 0.52f, 0.14f), Yellow = C(1f, 0.86f, 0.32f), Green = C(0.42f, 0.8f, 0.4f),
            Blue = C(0.32f, 0.66f, 0.94f), Straw = C(0.92f, 0.72f, 0.36f), Teal = C(0.45f, 0.86f, 0.74f), Dark = C(0.12f, 0.13f, 0.2f), Tan = C(0.88f, 0.64f, 0.4f);

        static Sprite Make(string key, System.Action<Pad> draw)
        {
            if (made.TryGetValue(key, out var s) && s != null) return s;
            var pad = new Pad();
            draw(pad);
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            tex.SetPixels(pad.px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontSave;
            made[key] = s;
            return s;
        }

        static void Flame(Pad p, float x, float y, float s)
        {
            p.Line(Orange, x, y + 22f * s, 22f * s, x + 4f * s, y + 78f * s, 2f * s).Line(Orange, x - 10f * s, y + 24f * s, 13f * s, x - 20f * s, y + 56f * s, 2f * s).Line(Orange, x + 10f * s, y + 24f * s, 13f * s, x + 22f * s, y + 52f * s, 2f * s);
            p.Line(Yellow, x, y + 17f * s, 12f * s, x + 1f * s, y + 50f * s, 2f * s);
        }

        static void Joint(Pad p, float x, float y, float s)
        {
            p.Line(Bone, x + 14f * s, y - 10f * s, 5f * s, x + 34f * s, y - 26f * s, 5f * s).Dot(Bone, x + 32f * s, y - 32f * s, 7f * s).Dot(Bone, x + 40f * s, y - 24f * s, 7f * s);
            p.Line(Meat, x - 12f * s, y + 8f * s, 25f * s, x + 12f * s, y - 8f * s, 14f * s).Line(Color.Lerp(Meat, Color.white, 0.35f), x - 20f * s, y + 18f * s, 7f * s, x - 8f * s, y + 20f * s, 5f * s);
        }

        /// Where the view looks: a wedge that opens upwards.
        public static Sprite Wedge => Make("wedge", p => { for (float x = 16f; x <= 84f; x += 2f) p.Line(Color.white, 50f, 3f, 1.5f, x, 94f, 1.5f); });
        /// The tutorial's arrow (pointing up), a pointer that clicks, and the tick for something done.
        public static Sprite Pointer => Make("pointer", p =>
        {
            for (float x = 0f; x <= 36f; x += 2f) p.Line(Color.white, 50f, 90f, 5f, 14f + x * 2f, 50f, 5f);
            p.Line(Color.white, 41f, 48f, 7f, 41f, 14f, 7f).Line(Color.white, 59f, 48f, 7f, 59f, 14f, 7f).Line(Color.white, 50f, 48f, 9f, 50f, 14f, 9f);
        });
        public static Sprite Click => Make("click", p =>
        {
            for (float k = 0f; k <= 1f; k += 0.04f) p.Line(Color.white, 34f, 76f, 4f, 34f + 42f * k, 18f + 17f * k, 4f);
            p.Line(Color.white, 52f, 36f, 6f, 63f, 10f, 6f);
            p.Line(Yellow, 22f, 86f, 3f, 14f, 94f, 3f).Line(Yellow, 34f, 88f, 3f, 34f, 97f, 3f).Line(Yellow, 20f, 74f, 3f, 9f, 74f, 3f);
        });
        /// Something won.
        public static Sprite Star => Make("star", p => { for (int i = 0; i < 5; i++) { float a = (90f + i * 72f) * Mathf.Deg2Rad; p.Line(Color.white, 50f, 50f, 19f, 50f + Mathf.Cos(a) * 41f, 50f + Mathf.Sin(a) * 41f, 2.5f); } });
        public static Sprite Tick => Make("tick", p => p.Line(Color.white, 16f, 48f, 9f, 40f, 22f, 9f).Line(Color.white, 40f, 22f, 9f, 84f, 78f, 9f));
        /// How somebody feels: 0 gloomy, 1 uneasy, 2 content, 3 delighted.
        public static Sprite Face(int feels) => Make("face " + feels, p =>
        {
            var skin = feels == 0 ? C(0.5f, 0.58f, 0.74f) : feels == 1 ? C(0.93f, 0.72f, 0.4f) : feels == 2 ? C(1f, 0.83f, 0.36f) : C(0.62f, 0.86f, 0.4f);
            p.Dot(Color.Lerp(skin, Dark, 0.55f), 50f, 50f, 47f).Dot(skin, 50f, 50f, 43f);
            foreach (float x in new[] { 33f, 67f })
            {
                if (feels == 3) p.Line(Dark, x - 8f, 58f, 3.5f, x, 66f, 3.5f).Line(Dark, x, 66f, 3.5f, x + 8f, 58f, 3.5f);
                else p.Dot(Dark, x, 60f, 6f);
                float inner = x < 50f ? 8f : -8f;
                if (feels == 0) p.Line(Dark, x - inner, 70f, 3f, x + inner, 78f, 3f);
            }
            // (The mouth: down at the corners, straight, up, or wide open.)
            float bend = feels == 0 ? -10f : feels == 1 ? -2f : feels == 2 ? 11f : 15f;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 4f - 1f, b = (i + 1) / 4f - 1f;
                p.Line(Dark, 50f + a * 22f, 30f + bend * (a * a - 0.5f), 4f, 50f + b * 22f, 30f + bend * (b * b - 0.5f), 4f);
                if (feels == 3) p.Line(Dark, 50f + a * 22f, 30f + bend * (a * a - 0.5f), 2f, 50f + a * 18f, 37f, 2f);
            }
        });
        /// What somebody thinks of you: 0 furious, 1 angry, 2 cool, 3 friendly, 4 fond, 5 delighted.
        public static Sprite Mood(int feels) => Make("mood " + feels, p =>
        {
            var skin = feels == 0 ? C(0.93f, 0.33f, 0.26f) : feels == 1 ? C(0.96f, 0.58f, 0.32f) : feels == 2 ? C(0.8f, 0.78f, 0.72f) : feels == 3 ? C(1f, 0.85f, 0.4f) : feels == 4 ? C(0.8f, 0.88f, 0.4f) : C(0.55f, 0.86f, 0.42f);
            p.Dot(Color.Lerp(skin, Dark, 0.55f), 50f, 50f, 47f).Dot(skin, 50f, 50f, 43f);
            foreach (float x in new[] { 33f, 67f })
            {
                if (feels == 5) p.Line(Dark, x - 8f, 57f, 3.5f, x, 66f, 3.5f).Line(Dark, x, 66f, 3.5f, x + 8f, 57f, 3.5f);
                else if (feels == 2) p.Line(Dark, x - 6f, 60f, 4f, x + 6f, 60f, 4f);
                else p.Dot(Dark, x, 58f, 6f);
                float inner = x < 50f ? 9f : -9f;
                if (feels < 2) p.Line(Dark, x + inner, 66f, 3.4f, x - inner, feels == 0 ? 78f : 73f, 3.4f);
            }
            float bend = feels == 0 ? -13f : feels == 1 ? -8f : feels == 2 ? 0f : feels == 3 ? 8f : feels == 4 ? 12f : 15f;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 4f - 1f, b = (i + 1) / 4f - 1f;
                p.Line(Dark, 50f + a * 22f, 30f + bend * (a * a - 0.5f), 4f, 50f + b * 22f, 30f + bend * (b * b - 0.5f), 4f);
                if (feels == 5) p.Line(Dark, 50f + a * 22f, 30f + bend * (a * a - 0.5f), 2f, 50f + a * 18f, 37f, 2f);
            }
        });
        public static Sprite Sword => Make("sword", p => p.Line(Light, 40f, 40f, 7f, 84f, 84f, 5f).Line(Color.white, 44f, 42f, 2f, 86f, 86f, 2f).Line(Yellow, 24f, 48f, 5f, 48f, 24f, 5f).Line(Bark, 34f, 34f, 5f, 18f, 18f, 5f).Dot(Yellow, 14f, 14f, 7f));
        public static Sprite Hand => Make("hand", p => p.Line(Pink, 50f, 26f, 21f, 50f, 42f, 21f).Line(Pink, 34f, 48f, 7f, 27f, 78f, 6.5f).Line(Pink, 46f, 52f, 7f, 44f, 88f, 6.5f).Line(Pink, 58f, 52f, 7f, 61f, 86f, 6.5f).Line(Pink, 67f, 46f, 7f, 77f, 74f, 6f).Line(Pink, 30f, 28f, 8f, 13f, 48f, 6.5f));
        public static Sprite Heart => Make("heart", p => p.Dot(Color.white, 30f, 64f, 22f).Dot(Color.white, 70f, 64f, 22f).Line(Color.white, 50f, 52f, 26f, 50f, 14f, 3f).Line(Color.white, 26f, 54f, 17f, 50f, 14f, 3f).Line(Color.white, 74f, 54f, 17f, 50f, 14f, 3f));
        public static Sprite Egg => Make("egg", p => p.Line(Bone, 50f, 40f, 32f, 50f, 64f, 22f).Dot(Color.white, 38f, 58f, 7f).Dot(Tan, 58f, 66f, 6f).Dot(Tan, 66f, 40f, 7f).Dot(Tan, 42f, 28f, 6f).Dot(Tan, 32f, 42f, 4f).Dot(Tan, 52f, 48f, 4f));
        /// A hut going up, and somebody nobody can find.
        public static Sprite Hut => Make("hut", p => p.Line(Pale, 32f, 24f, 12f, 68f, 24f, 12f).Line(Pale, 32f, 36f, 12f, 68f, 36f, 12f).Line(Straw, 20f, 50f, 7f, 50f, 84f, 6f).Line(Straw, 80f, 50f, 7f, 50f, 84f, 6f).Line(Straw, 34f, 54f, 8f, 66f, 54f, 8f).Line(Straw, 50f, 58f, 12f, 50f, 70f, 8f).Line(Dark, 50f, 18f, 8f, 50f, 32f, 8f));
        /// A fist (beaten, or raiders), an arrow pointing up, and somebody charging.
        public static Sprite Fist => Make("fist", p => p.Line(Color.white, 34f, 14f, 15f, 60f, 14f, 15f).Line(Color.white, 34f, 38f, 22f, 60f, 38f, 22f).Line(Color.white, 23f, 66f, 9.5f, 23f, 52f, 9.5f).Line(Color.white, 41f, 72f, 9.5f, 41f, 54f, 9.5f).Line(Color.white, 59f, 72f, 9.5f, 59f, 54f, 9.5f).Line(Color.white, 77f, 66f, 9.5f, 77f, 50f, 9.5f).Line(Dark, 26f, 40f, 2.5f, 58f, 42f, 2.5f).Line(Dark, 32f, 64f, 2f, 32f, 50f, 2f).Line(Dark, 50f, 68f, 2f, 50f, 50f, 2f).Line(Dark, 68f, 66f, 2f, 68f, 50f, 2f));
        public static Sprite Arrow => Make("arrow", p => p.Line(Color.white, 50f, 60f, 34f, 50f, 88f, 3f).Line(Color.white, 26f, 38f, 12f, 50f, 82f, 7f).Line(Color.white, 74f, 38f, 12f, 50f, 82f, 7f));
        public static Sprite Charge => Make("charge", p => { for (int i = 0; i < 3; i++) p.Line(i == 2 ? Yellow : Orange, 16f + i * 24f, 80f, 7f, 38f + i * 24f, 50f, 8f).Line(i == 2 ? Yellow : Orange, 38f + i * 24f, 50f, 8f, 16f + i * 24f, 20f, 7f); });
        public static Sprite Lost => Make("lost", p => p.Line(Orange, 32f, 70f, 7f, 42f, 84f, 7f).Line(Orange, 42f, 84f, 7f, 60f, 84f, 7f).Line(Orange, 60f, 84f, 7f, 70f, 70f, 7f).Line(Orange, 70f, 70f, 7f, 66f, 58f, 7f).Line(Orange, 66f, 58f, 7f, 50f, 46f, 7f).Line(Orange, 50f, 46f, 7f, 50f, 34f, 7f).Dot(Orange, 50f, 15f, 9f));
        static Sprite FishPicture => Make("good fish", p =>
        {
            p.Line(Orange, 66f, 50f, 6f, 90f, 72f, 9f).Line(Orange, 66f, 50f, 6f, 90f, 28f, 9f).Line(Orange, 32f, 50f, 24f, 62f, 50f, 12f).Line(Orange, 40f, 68f, 8f, 54f, 80f, 4f);
            p.Line(Yellow, 24f, 40f, 9f, 52f, 40f, 6f).Line(Dark, 46f, 38f, 2f, 48f, 62f, 2f).Dot(Color.white, 26f, 57f, 7.5f).Dot(Dark, 25f, 57f, 4f);
        });

        public static Sprite Of(Good g) => g == Good.Food ? Of(TribeDiet.Kind(g)) : g == Good.Fish ? FishPicture : Of(g switch { Good.Wood => Thing.Wood, Good.Stone => Thing.Stone, Good.Shell => Thing.Shell, Good.Meat => Thing.Meat, Good.Hide => Thing.Hide, _ => Thing.Fruit });

        /// Two marks for a silly pair: a puff of soot with stars for eyes.
        public static Sprite Oops => Make("oops", p =>
        {
            foreach (var (x, y, r) in new[] { (32f, 38f, 20f), (66f, 36f, 22f), (50f, 60f, 24f), (30f, 58f, 14f), (72f, 60f, 14f) }) p.Dot(C(0.35f, 0.34f, 0.4f), x, y, r);
            foreach (float x in new[] { 38f, 62f }) p.Line(Color.white, x - 6f, 46f, 2.5f, x + 6f, 58f, 2.5f).Line(Color.white, x - 6f, 58f, 2.5f, x + 6f, 46f, 2.5f);
            p.Line(Color.white, 42f, 30f, 2.5f, 58f, 32f, 2.5f);
        });

        public static Sprite Of(Thing t) => Make("thing " + t, p =>
        {
            switch (t)
            {
                case Thing.Fruit: p.Line(Bark, 52f, 66f, 3f, 58f, 86f, 3f).Line(Green, 60f, 80f, 4f, 78f, 86f, 8f).Dot(Red, 48f, 44f, 30f).Dot(Color.Lerp(Red, Color.white, 0.45f), 37f, 55f, 7f); break;
                case Thing.Meat: Joint(p, 44f, 54f, 1.15f); break;
                case Thing.Wood:
                    foreach (var (x, y) in new[] { (22f, 32f), (30f, 60f) }) p.Line(Bark, x, y, 14f, x + 46f, y + 6f, 14f).Dot(Pale, x + 46f, y + 6f, 11f).Dot(Bark, x + 46f, y + 6f, 6f).Dot(Pale, x + 46f, y + 6f, 3f);
                    break;
                case Thing.Stone: p.Line(Grey, 34f, 40f, 24f, 66f, 38f, 22f).Line(Grey, 44f, 54f, 20f, 56f, 54f, 18f).Line(Light, 38f, 58f, 8f, 52f, 62f, 7f); break;
                case Thing.Shell:
                    for (int i = -3; i <= 3; i++) { float a = i * 21f * Mathf.Deg2Rad; p.Line(i % 2 == 0 ? Pink : Color.Lerp(Pink, Color.white, 0.45f), 50f, 24f, 5f, 50f + Mathf.Sin(a) * 48f, 24f + Mathf.Cos(a) * 48f, 9.5f); }
                    p.Line(Pink, 38f, 20f, 6f, 62f, 20f, 6f);
                    break;
                case Thing.Hide:
                    // A skin laid out flat: a leg at each corner, a neck, a tail, and spots.
                    foreach (float s in new[] { -1f, 1f }) p.Line(Tan, 50f + s * 14f, 66f, 13f, 50f + s * 34f, 82f, 7f).Line(Tan, 50f + s * 14f, 34f, 13f, 50f + s * 34f, 16f, 7f);
                    p.Line(Tan, 50f, 34f, 24f, 50f, 64f, 24f).Line(Tan, 50f, 76f, 12f, 50f, 88f, 8f).Line(Tan, 50f, 20f, 5f, 50f, 8f, 2.5f);
                    p.Dot(Bark, 40f, 62f, 6f).Dot(Bark, 58f, 54f, 7f).Dot(Bark, 42f, 38f, 5f).Dot(Bark, 60f, 34f, 4f).Dot(Bark, 54f, 72f, 3.5f);
                    break;
                default: Flame(p, 50f, 10f, 1f); break;
            }
        });

        /// (Cooking and baskets show what your tribe eats.)
        public static Sprite Of(Idea idea) => Make("idea " + idea + (idea == Idea.Cooking && !TribeDiet.Meat ? " fruit" : idea == Idea.Baskets && !TribeDiet.Plants ? " meat" : ""), p =>
        {
            switch (idea)
            {
                case Idea.Cooking:
                    Flame(p, 50f, 4f, 0.62f);
                    p.Line(Bark, 10f, 66f, 3f, 90f, 66f, 3f);
                    if (!TribeDiet.Meat) { foreach (float x in new[] { 26f, 50f, 74f }) p.Dot(Red, x, 67f, 12f).Dot(Color.Lerp(Red, Color.white, 0.45f), x - 4f, 72f, 3.5f); break; }
                    p.Line(Meat, 36f, 68f, 18f, 62f, 66f, 13f).Line(Color.Lerp(Meat, Color.white, 0.35f), 32f, 76f, 5f, 44f, 78f, 4f);
                    break;
                case Idea.Baskets:
                    for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f; p.Line(Bark, 50f + Mathf.Cos(a) * 30f, 52f + Mathf.Sin(a) * 36f, 3.5f, 50f + Mathf.Cos(b) * 30f, 52f + Mathf.Sin(b) * 36f, 3.5f); }
                    if (TribeDiet.Plants) p.Dot(Red, 38f, 58f, 11f).Dot(Red, 60f, 58f, 12f);
                    else { Joint(p, 40f, 60f, 0.5f); Joint(p, 62f, 62f, 0.5f); }
                    for (int i = 0; i < 4; i++) p.Line(i % 2 == 0 ? Straw : Color.Lerp(Straw, Bark, 0.45f), 34f - i * 2.5f, 17f + i * 11f, 6f, 66f + i * 2.5f, 17f + i * 11f, 6f);
                    break;
                case Idea.Fishing:
                    p.Line(Orange, 70f, 58f, 4f, 88f, 74f, 7f).Line(Orange, 70f, 58f, 4f, 88f, 44f, 7f).Line(Orange, 36f, 58f, 19f, 64f, 58f, 9f).Dot(Color.white, 32f, 63f, 6f).Dot(Dark, 31f, 63f, 3f);
                    for (int i = 0; i < 4; i++) p.Line(Blue, 14f + i * 20f, 22f, 4f, 24f + i * 20f, 30f, 4f).Line(Blue, 24f + i * 20f, 30f, 4f, 34f + i * 20f, 22f, 4f);
                    break;
                case Idea.Garden:
                    foreach (var (x, h) in new[] { (24f, 52f), (50f, 74f), (76f, 58f) }) p.Line(Green, x, 24f, 3.5f, x, h, 3.5f).Line(Green, x, h - 14f, 3f, x - 11f, h - 5f, 6f).Line(Green, x, h - 18f, 3f, x + 11f, h - 9f, 6f).Dot(Red, x, h + 5f, 9f);
                    p.Line(Bark, 14f, 18f, 9f, 86f, 18f, 9f);
                    break;
                case Idea.Spears: p.Line(Bark, 16f, 16f, 4.5f, 70f, 70f, 4.5f).Line(Light, 68f, 68f, 12f, 90f, 90f, 1f).Line(Red, 57f, 67f, 4f, 67f, 57f, 4f); break;
                case Idea.Slings: p.Line(Straw, 18f, 88f, 3f, 48f, 34f, 3f).Line(Straw, 44f, 92f, 3f, 76f, 38f, 3f).Line(Bark, 46f, 30f, 11f, 74f, 32f, 11f).Dot(Grey, 60f, 40f, 16f).Dot(Light, 55f, 46f, 5f); break;
                case Idea.Shields: p.Dot(Straw, 50f, 50f, 40f).Dot(C(0.3f, 0.6f, 0.68f), 50f, 50f, 34f).Dot(Straw, 50f, 50f, 12f); foreach (var (x, y) in new[] { (50f, 74f), (50f, 26f), (26f, 50f), (74f, 50f) }) p.Dot(Straw, x, y, 4f); break;
                case Idea.Wall:
                    for (int y = 0; y < 4; y++) for (int x = 0; x < 4 - y % 2; x++) { float a = 17f + x * 22f + y % 2 * 11f; p.Line((x + y) % 2 == 0 ? Grey : Light, a - 2f, 20f + y * 20f, 9f, a + 3f, 20f + y * 20f, 9f); }
                    break;
                case Idea.Drums: p.Line(Bark, 14f, 86f, 3.5f, 40f, 66f, 3.5f).Dot(Bone, 41f, 66f, 6f).Line(Bark, 86f, 86f, 3.5f, 60f, 66f, 3.5f); p.Line(Red, 38f, 24f, 15f, 62f, 24f, 15f).Line(Red, 32f, 46f, 15f, 68f, 46f, 15f).Line(Bone, 28f, 58f, 9f, 72f, 58f, 9f).Dot(Bone, 59f, 66f, 6f); break;
                case Idea.FacePaint:
                    p.Dot(Teal, 50f, 48f, 38f);
                    foreach (float s in new[] { -1f, 1f }) { p.Dot(Color.white, 50f + s * 15f, 60f, 9f).Dot(Dark, 50f + s * 14f, 60f, 5f); for (int i = 0; i < 3; i++) p.Dot(Red, 50f + s * (12f + i * 8f), 41f - i * 1f, 4f); }
                    p.Line(Dark, 42f, 26f, 2.5f, 58f, 26f, 2.5f);
                    break;
                case Idea.FireDance:
                    Flame(p, 74f, 10f, 0.6f);
                    p.Line(Teal, 34f, 34f, 5f, 24f, 12f, 5f).Line(Teal, 38f, 34f, 5f, 50f, 18f, 5f).Line(Teal, 34f, 56f, 4f, 12f, 72f, 4f).Line(Teal, 38f, 56f, 4f, 54f, 74f, 4f).Line(Teal, 35f, 36f, 12f, 36f, 54f, 13f).Dot(Teal, 33f, 76f, 14f).Dot(Dark, 38f, 78f, 3f).Dot(Dark, 28f, 78f, 3f);
                    break;
                case Idea.Gifts:
                    p.Line(Red, 28f, 28f, 14f, 72f, 28f, 14f).Line(Red, 28f, 46f, 14f, 72f, 46f, 14f).Line(Yellow, 50f, 18f, 5f, 50f, 56f, 5f).Line(Yellow, 50f, 60f, 3f, 32f, 76f, 9f).Line(Yellow, 50f, 60f, 3f, 68f, 76f, 9f).Dot(Orange, 50f, 62f, 6f);
                    break;
                case Idea.Paths:
                    foreach (var (x, y, r) in new[] { (30f, 16f, 13f), (54f, 28f, 11f), (68f, 46f, 9.5f), (56f, 62f, 8f), (40f, 74f, 6.5f), (46f, 87f, 5f) }) p.Line(Grey, x - r * 0.6f, y, r * 0.7f, x + r * 0.6f, y, r * 0.7f).Line(Light, x - r * 0.5f, y + r * 0.25f, r * 0.3f, x + r * 0.3f, y + r * 0.25f, r * 0.3f);
                    break;
                case Idea.Bridge:
                    for (int i = 0; i < 3; i++) p.Line(Blue, 10f + i * 28f, 18f, 4f, 24f + i * 28f, 18f, 4f);
                    foreach (float x in new[] { 30f, 50f, 70f }) p.Line(Bark, x, 16f, 4f, x, 54f, 4f);
                    p.Line(Pale, 8f, 42f, 6f, 30f, 54f, 6f).Line(Pale, 30f, 54f, 6f, 70f, 54f, 6f).Line(Pale, 70f, 54f, 6f, 92f, 42f, 6f).Line(Straw, 10f, 64f, 2.5f, 32f, 76f, 2.5f).Line(Straw, 32f, 76f, 2.5f, 68f, 76f, 2.5f).Line(Straw, 68f, 76f, 2.5f, 90f, 64f, 2.5f);
                    break;
                default:
                    p.Line(Bark, 48f, 30f, 3.5f, 48f, 90f, 3.5f).Line(Bone, 56f, 48f, 4f, 56f, 80f, 4f).Line(Bone, 64f, 50f, 8f, 60f, 74f, 5f).Line(Bone, 74f, 50f, 5f, 62f, 76f, 3f);
                    foreach (float y in new[] { 26f, 34f }) p.Line(y < 30f ? Bark : Pale, 20f, y, 6f, 80f, y, 6f);
                    for (int i = 0; i < 3; i++) p.Line(Blue, 14f + i * 28f, 12f, 4f, 28f + i * 28f, 12f, 4f);
                    break;
            }
        });
    }
}
