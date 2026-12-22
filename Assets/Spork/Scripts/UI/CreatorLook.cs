using UnityEngine;

namespace Spork.UI
{
    /// The creature creator's own look: soft greys (easy on the eyes), with dark ink and a warm coral accent.
    public static class CreatorLook
    {
        public static readonly Color Panel = new Color(0.66f, 0.67f, 0.69f, 0.96f);
        public static readonly Color Tile = new Color(0.78f, 0.79f, 0.8f, 1f);
        public static readonly Color TileHover = new Color(0.88f, 0.8f, 0.56f, 1f);
        public static readonly Color TileLocked = new Color(0.58f, 0.59f, 0.61f, 1f);
        public static readonly Color Ink = new Color(0.17f, 0.2f, 0.27f);
        public static readonly Color Muted = new Color(0.19f, 0.21f, 0.27f);
        public static readonly Color Coral = new Color(0.8f, 0.3f, 0.23f);
        public static readonly Color OnCoral = new Color(0.95f, 0.94f, 0.92f);
        public static readonly Color Sun = new Color(0.9f, 0.7f, 0.26f);
        /// Handles, dice, padlocks: light grey rather than white.
        public static readonly Color Light = new Color(0.83f, 0.84f, 0.85f);
        public static readonly Color Leaf = new Color(0.33f, 0.68f, 0.42f);
        public static readonly Color Warn = new Color(0.62f, 0.07f, 0.06f);

        /// A rounded panel with a soft shadow under it.
        public static RectTransform Card(Transform parent, string name)
        {
            var box = UiKit.Box(parent, name, Panel, UiKit.Round);
            Lift(box.gameObject);
            return box.rectTransform;
        }

        public static void Lift(GameObject go)
        {
            var s = go.AddComponent<UnityEngine.UI.Shadow>();
            s.effectColor = new Color(0.1f, 0.15f, 0.2f, 0.18f);
            s.effectDistance = new Vector2(0f, -4f);
        }

        public static UnityEngine.UI.Button Btn(Transform parent, string name, string label, int size, UnityEngine.Events.UnityAction onClick) =>
            UiKit.Btn(parent, name, label, size, Tile, Ink, onClick);

        /// Marks a button as the chosen one (or not).
        public static void Lit(UnityEngine.UI.Button b, bool on)
        {
            b.GetComponent<UnityEngine.UI.Image>().color = on ? Coral : Tile;
            var t = b.GetComponentInChildren<UnityEngine.UI.Text>();
            if (t != null) t.color = on ? OnCoral : Ink;
        }

        static Sprite[] patterns;

        /// What a pattern looks like, as a white shape to put (tinted) over the body colour on a round button.
        public static Sprite PatternSprite(Spork.Creature.CreaturePattern p)
        {
            patterns ??= new Sprite[7];
            int i = (int)p;
            if (patterns[i] != null) return patterns[i];
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            var dots = new System.Collections.Generic.List<Vector3>();
            var rnd = new System.Random(4);
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 5; x++)
                    dots.Add(new Vector3((x + (y % 2) * 0.5f - 2.2f) * 0.5f + (float)rnd.NextDouble() * 0.16f, (y - 2f) * 0.46f + (float)rnd.NextDouble() * 0.16f, 0.09f + (float)rnd.NextDouble() * 0.08f));
            float Soft(float d) => Mathf.Clamp01(0.5f - d * n * 0.5f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float near = 9f, second = 9f, spot = 9f;
                    foreach (var d in dots)
                    {
                        float m = new Vector2(u - d.x, v - d.y).magnitude;
                        spot = Mathf.Min(spot, m - d.z);
                        if (m < near) { second = near; near = m; } else if (m < second) second = m;
                    }
                    float a = p switch
                    {
                        Spork.Creature.CreaturePattern.Spots => Soft(spot),
                        Spork.Creature.CreaturePattern.Stripes => Soft((0.25f - Mathf.Sin(u * 9f + Mathf.Sin(v * 4f) * 0.8f)) * 0.1f),
                        Spork.Creature.CreaturePattern.Patches => Soft(0.07f - (second - near)),
                        Spork.Creature.CreaturePattern.Saddle => Soft(0.05f - v + Mathf.Sin(u * 11f) * 0.07f),
                        Spork.Creature.CreaturePattern.Bands => u > -0.1f ? Soft(-Mathf.Sin(u * 11f) * 0.1f) : 0f,
                        _ => 0f,
                    };
                    // Kept inside the round button.
                    a *= Soft(new Vector2(u, v).magnitude - 0.97f);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontSave;
            return patterns[i] = s;
        }
    }
}
