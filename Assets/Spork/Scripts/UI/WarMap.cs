using System.Collections.Generic;
using Spork.CreatureStage;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The sea map: the four islands as they are, whose they are and how things stand there. Beside your boat you can sail from here.
    public class WarMap : MonoBehaviour
    {
        public Canvas canvas;
        public bool IsOpen => canvas != null && canvas.enabled;
        /// For each island: Sail here.
        public readonly Button[] sail = new Button[Isles.Many];
        public readonly Text[] camps = new Text[Isles.Many], here = new Text[Isles.Many];
        readonly List<GameObject> pins = new List<GameObject>();
        readonly RectTransform[] land = new RectTransform[Isles.Many];
        Text hint;
        WarStageGame game;

        const float Size = 300f;
        static readonly Vector2[] Spots = { new Vector2(-495f, -120f), new Vector2(-165f, 120f), new Vector2(165f, -120f), new Vector2(495f, 120f) };
        /// Where an island is on the map (up is north).
        public static Vector2 Where(int island) => Spots[island];
        static readonly Dictionary<int, Sprite> drawn = new Dictionary<int, Sprite>();

        /// An island from above, in its own colours. (It changes the island in use, so whoever calls it sets that afterwards.)
        public static void Draw(int map)
        {
            if (drawn.TryGetValue(map, out var s) && s != null) return;
            const int n = 112;
            Island.Use(map);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float wx = ((x + 0.5f) / n * 2f - 1f) * Island.Extent, wz = ((y + 0.5f) / n * 2f - 1f) * Island.Extent, t = Island.Out(wx, wz);
                    Color c;
                    if (t > 1f) c = new Color(0.62f, 0.9f, 0.92f, 0.5f * Mathf.Clamp01((1.09f - t) / 0.09f));
                    else if (Island.Depth(wx, wz) > 0f) c = new Color(0.25f, 0.6f, 0.75f);
                    else
                    {
                        var w = Island.Weights(wx, wz);
                        Color grass = Color.Lerp(Island.BeachGrass[0] * w.x + Island.ForestFloor[1] * w.y + Island.HillGrass[0] * w.z, Color.white, 0.1f);
                        // Light from one side, so the hills can be seen.
                        float light = 1f + Mathf.Clamp((Island.Height(wx - 4f, wz + 4f) - Island.Height(wx + 4f, wz - 4f)) * -0.035f, -0.3f, 0.3f);
                        c = Color.Lerp(grass, Island.Sand[0], Mathf.Clamp01((t - 0.9f) / 0.05f)) * light;
                        if (Island.Land.volcano > 0f && (new Vector2(wx, wz) - Island.VolcanoSpot).magnitude < Island.LavaWide + 3f) c = new Color(1f, 0.5f, 0.15f);
                        c.a = 1f;
                    }
                    px[y * n + x] = c;
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * 0.5f);
            s.hideFlags = HideFlags.HideAndDontSave;
            drawn[map] = s;
        }

        /// The picture of an island (drawn before, or now).
        public static Sprite Picture(int map) { Draw(map); return drawn[map]; }

        static readonly Vector2 Mid = Vector2.one * 0.5f;

        public void Build(WarStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 20);
            UiKit.EnsureEventSystem();
            UiKit.Box(canvas.transform, "Dim", new Color(0.05f, 0.03f, 0.06f, 0.55f)).rectTransform.Fill(-800f);
            var sea = UiKit.Box(canvas.transform, "Sea", new Color(0.13f, 0.36f, 0.46f, 0.98f), UiKit.Round).rectTransform;
            sea.Place(Mid, Mid, new Vector2(-690f, -390f), new Vector2(690f, 390f));
            var title = UiKit.Label(sea, "The sea", 34, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            title.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(0f, -62f), new Vector2(0f, -16f));
            var war = g.data.war;
            for (int i = 0; i < Isles.Many; i++)
            {
                int k = i;
                var img = UiKit.Box(sea, "Island " + i, Color.white, drawn[war.MapOf(i, g.data.map)]);
                img.type = Image.Type.Simple;
                img.raycastTarget = false;
                land[i] = img.rectTransform;
                land[i].Place(Mid, Mid, Spots[i] - Vector2.one * Size * 0.5f, Spots[i] + Vector2.one * Size * 0.5f);
                bool high = Spots[i].y > 0f;
                // (The words of the upper ones are below them, those of the lower ones above.)
                Text Line(string words, int size, float y, Color c, FontStyle style = FontStyle.Normal)
                {
                    var t = UiKit.Label(sea, words, size, c, TextAnchor.MiddleCenter, style);
                    float at = Spots[k].y + (high ? -Size * 0.5f - 16f - y : Size * 0.5f + 116f - y);
                    t.rectTransform.Place(Mid, Mid, new Vector2(Spots[k].x - 165f, at - 16f), new Vector2(Spots[k].x + 165f, at + 16f));
                    return t;
                }
                Line(i == 0 ? "Your island" : war.isles[i - 1].tribe.name, 26, 0f, i == 0 ? Color.Lerp(g.Colour, Color.white, 0.45f) : Color.Lerp(TribeStage.TribeColours.All[war.isles[i - 1].colour], Color.white, 0.45f), FontStyle.Bold);
                Line(i == 0 ? Isles.About[0] : $"{Isles.About[i]}. {Isles.Hard[i]}.", 19, 32f, UiKit.Ink);
                camps[i] = Line("", 19, 60f, UiKit.Ink);
                here[i] = Line("You are here", 21, 100f, UiKit.Accent, FontStyle.Bold);
                sail[i] = UiKit.Btn(sea, "Sail " + i, "Sail here", 21, UiKit.ButtonBg, UiKit.Ink, () => game.SailTo(k));
                sail[i].GetComponent<RectTransform>().Place(Mid, Mid, new Vector2(Spots[i].x - 84f, here[i].rectTransform.offsetMin.y - 4f), new Vector2(Spots[i].x + 84f, here[i].rectTransform.offsetMax.y + 4f));
            }
            hint = UiKit.Label(sea, "", 19, UiKit.Muted, TextAnchor.LowerCenter);
            hint.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(0f, 14f), new Vector2(0f, 44f));
            canvas.enabled = false;
        }

        public void Open(bool atBoat)
        {
            var war = game.data.war;
            for (int i = 0; i < Isles.Many; i++)
            {
                int won = war.CampsOf(i).Count;
                camps[i].text = won == 0 && i > 0 && !war.isles[i - 1].landed ? "You haven't been there" : $"Camps taken: {won} of {Camps.Many}";
                int state = war.TownOf(i).state;
                if (state != 0) camps[i].text += state == 1 ? ".  Peace!" : ".  Yours!";
                here[i].gameObject.SetActive(i == war.at);
                sail[i].gameObject.SetActive(atBoat && i != war.at);
            }
            hint.text = atBoat ? "<b>M</b>  close" : "<b>M</b>  close.   To sail, go to your boat on the beach.";
            foreach (var p in pins) Spork.Cell.CellAssets.Kill(p);
            pins.Clear();
            void Pin(Vector3 at, Color c, float size, Sprite shape = null)
            {
                var edge = UiKit.Box(land[war.at], "pin", new Color(0.05f, 0.03f, 0.05f, 0.9f), shape != null ? shape : UiKit.Circle);
                edge.type = Image.Type.Simple;
                var on = new Vector2(at.x, at.z) / Island.Extent * Size * 0.5f;
                edge.rectTransform.Place(Mid, Mid, on - Vector2.one * size, on + Vector2.one * size);
                var i = UiKit.Box(edge.transform, "in", c, shape != null ? shape : UiKit.Circle);
                i.type = Image.Type.Simple;
                i.rectTransform.Fill(1.6f);
                pins.Add(edge.gameObject);
            }
            foreach (var c in game.camps.all) Pin(c.at, c.taken ? game.Colour : c.colour, 6f);
            if (game.camps.town != null) Pin(game.camps.town.at, game.camps.town.IsBeaten ? game.Colour : game.camps.town.post.colour, 8f);
            if (!game.Overseas) Pin(game.fireAt, game.Colour, 8f);
            Pin(game.boat.beach, new Color(0.72f, 0.48f, 0.3f), 5f);
            Pin(game.player.transform.position, Color.white, 4.5f);
            canvas.enabled = true;
        }

        public void Close() => canvas.enabled = false;
    }
}
