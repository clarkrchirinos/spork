using System;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The designer's list of the strange tribes that land in the tribe stage, opened by typing the secret code while
    /// walking. New and Edit open the creature editor (every part, no DNA); Details has the name, the mood, the two liked
    /// ideas and the hut shape; Delete asks twice. Everything is saved straight away.
    public class TribeMaker : MonoBehaviour
    {
        public const int PerPage = 7;

        CreatureStageGame game;
        Canvas canvas;
        RectTransform listPage, detailPage, list;
        Text pageText, countText, emptyText, detailTitle;
        InputField nameField;
        Button prevBtn, nextBtn;
        Button[] moods, ideas, huts;
        Image[] hutPictures;
        int page;
        TribeEntry confirmDelete, shown;

        public Canvas Canvas => canvas;
        public bool IsOpen => canvas != null && canvas.enabled;
        /// The tribe whose details are open (null while the list shows).
        public TribeEntry Shown => shown;

        public void Init(CreatureStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 30);
            var root = canvas.transform;
            UiKit.Box(root, "dim", new Color(0.1f, 0.2f, 0.25f, 0.45f)).rectTransform.Fill();
            var card = UiKit.Box(root, "card", CreatorLook.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, -400f), new Vector2(460f, 400f));
            BuildList(listPage = UiKit.Rect("list page", card).Fill());
            BuildDetails(detailPage = UiKit.Rect("detail page", card).Fill());
            canvas.enabled = false;
        }

        static void Title(Text t) => t.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -70f), new Vector2(-32f, -26f));

        void BuildList(RectTransform card)
        {
            Title(UiKit.Label(card, "Tribe maker", 32, CreatorLook.Ink, TextAnchor.UpperLeft, FontStyle.Bold));
            UiKit.Label(card, "Designer only. These are the strangers who land on your island in the tribe stage. Every new game picks four of them at random.", 17, CreatorLook.Muted, TextAnchor.UpperLeft).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -120f), new Vector2(-32f, -74f));
            countText = UiKit.Label(card, "", 17, CreatorLook.Ink, TextAnchor.UpperRight, FontStyle.Bold);
            countText.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(300f, -66f), new Vector2(-32f, -36f));

            list = UiKit.Rect("list", card).Place(Vector2.zero, Vector2.one, new Vector2(28f, 104f), new Vector2(-28f, -130f));
            emptyText = UiKit.Label(list, "No tribes yet. Press New tribe to make one.\nUntil you have four, simple stand-ins fill the empty places.", 20, CreatorLook.Muted, TextAnchor.MiddleCenter);

            prevBtn = UiKit.Btn(card, "prev", "<", 22, CreatorLook.Tile, CreatorLook.Ink, () => { page--; Rebuild(); });
            prevBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(28f, 30f), new Vector2(84f, 82f));
            pageText = UiKit.Label(card, "", 17, CreatorLook.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            pageText.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(88f, 30f), new Vector2(178f, 82f));
            nextBtn = UiKit.Btn(card, "next", ">", 22, CreatorLook.Tile, CreatorLook.Ink, () => { page++; Rebuild(); });
            nextBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(182f, 30f), new Vector2(238f, 82f));

            UiKit.Btn(card, "close", "Close", 22, CreatorLook.Tile, CreatorLook.Ink, game.CloseMaker).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-180f, 30f), new Vector2(-28f, 82f));
            UiKit.Btn(card, "new", "New tribe", 22, CreatorLook.Coral, CreatorLook.OnCoral, NewTribe).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-400f, 30f), new Vector2(-196f, 82f));
        }

        void BuildDetails(RectTransform card)
        {
            detailTitle = UiKit.Label(card, "", 32, CreatorLook.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            Title(detailTitle);

            // A heading with a line of explanation, y down from the card's top.
            void Head(string what, string why, float y)
            {
                UiKit.Label(card, what, 20, CreatorLook.Ink, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -y - 28f), new Vector2(-32f, -y));
                UiKit.Label(card, why, 16, CreatorLook.Muted, TextAnchor.MiddleLeft).rectTransform
                    .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(170f, -y - 28f), new Vector2(-32f, -y));
            }
            // Buttons side by side in rows, across the card.
            Button[] Row(string kind, int count, int perRow, float y, float height, Func<int, string> label, Action<int> press)
            {
                var made = new Button[count];
                for (int i = 0; i < count; i++)
                {
                    int k = i, col = i % perRow;
                    float top = y + i / perRow * (height + 8f);
                    made[i] = CreatorLook.Btn(card, kind + " " + label(i), label(i), 18, () => press(k));
                    made[i].GetComponent<RectTransform>().Place(new Vector2(col / (float)perRow, 1f), new Vector2((col + 1) / (float)perRow, 1f),
                        new Vector2(Mathf.Lerp(32f, 4f, col / (perRow - 1f)), -top - height), new Vector2(-Mathf.Lerp(4f, 32f, col / (perRow - 1f)), -top));
                }
                return made;
            }

            Head("Name", "What the tribe and its creatures are called.", 84f);
            var box = UiKit.Box(card, "name", CreatorLook.Tile, UiKit.Round);
            box.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -164f), new Vector2(452f, -116f));
            var text = UiKit.Label(box.transform, "", 24, CreatorLook.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            text.supportRichText = false;
            text.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f));
            nameField = box.gameObject.AddComponent<InputField>();
            nameField.textComponent = text;
            nameField.characterLimit = 24;
            nameField.targetGraphic = box;
            nameField.customCaretColor = true;
            nameField.caretColor = CreatorLook.Coral;
            nameField.onEndEdit.AddListener(Rename);

            Head("Mood", "Decides which favours they ask for most, and how they sound.", 184f);
            moods = Row("mood", TribeLibrary.MoodCount, 4, 216f, 48f, i => ((TribeMood)i).ToString(), SetMood);

            Head("Likes", "Discover one of these two ideas and you win a piece of their heart.", 284f);
            ideas = Row("idea", TribeLibrary.IdeaCount, 5, 316f, 42f, i => TribeLibrary.IdeaName(i + 1), i => Like(i + 1));

            Head("Huts", "The shape of their huts.", 480f);
            huts = Row("hut", TribeLibrary.Huts.Length, 4, 512f, 160f, i => TribeLibrary.Huts[i], SetHut);
            hutPictures = new Image[huts.Length];
            for (int i = 0; i < huts.Length; i++)
            {
                huts[i].GetComponentInChildren<Text>().rectTransform.Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 6f), new Vector2(0f, 38f));
                var plate = UiKit.Box(huts[i].transform, "plate", CreatorLook.Light, UiKit.Round);
                plate.raycastTarget = false;
                plate.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-64f, -118f), new Vector2(64f, -8f));
                hutPictures[i] = UiKit.Box(plate.transform, "picture", Color.white, HutSprite(i));
                hutPictures[i].type = Image.Type.Simple;
                hutPictures[i].raycastTarget = false;
                hutPictures[i].rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-50f, -50f), new Vector2(50f, 50f));
            }

            UiKit.Btn(card, "edit creature", "Edit its creature", 22, CreatorLook.Tile, CreatorLook.Ink, () => { KeepTypedName(); Edit(shown); }).GetComponent<RectTransform>()
                .Place(Vector2.zero, Vector2.zero, new Vector2(32f, 30f), new Vector2(262f, 82f));
            UiKit.Btn(card, "done", "Done", 22, CreatorLook.Coral, CreatorLook.OnCoral, () => { KeepTypedName(); Details(null); }).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-180f, 30f), new Vector2(-28f, 82f));
        }

        public void Show(bool on)
        {
            canvas.enabled = on;
            confirmDelete = null;
            if (on) Rebuild();
        }

        /// Opens a tribe's details, or goes back to the list (null).
        public void Details(TribeEntry entry)
        {
            shown = entry;
            confirmDelete = null;
            Rebuild();
        }

        void Rebuild()
        {
            listPage.gameObject.SetActive(shown == null);
            detailPage.gameObject.SetActive(shown != null);
            if (shown != null) RefreshDetails();
            else RebuildList();
        }

        void RefreshDetails()
        {
            detailTitle.text = shown.name;
            nameField.SetTextWithoutNotify(shown.name);
            for (int i = 0; i < moods.Length; i++) CreatorLook.Lit(moods[i], shown.mood == i);
            for (int i = 0; i < ideas.Length; i++) CreatorLook.Lit(ideas[i], Array.IndexOf(shown.likes, i + 1) >= 0);
            for (int i = 0; i < huts.Length; i++)
            {
                CreatorLook.Lit(huts[i], shown.hut == i);
                hutPictures[i].color = Solid(shown.design.bodyColor);
            }
        }

        static Color Solid(Color c) => new Color(c.r, c.g, c.b, 1f);

        void RebuildList()
        {
            for (int i = list.childCount - 1; i >= 0; i--)
                if (list.GetChild(i) != emptyText.transform) CellAssets.Kill(list.GetChild(i).gameObject);
            var all = TribeLibrary.All;
            int pages = Mathf.Max(1, Mathf.CeilToInt(all.Count / (float)PerPage));
            page = Mathf.Clamp(page, 0, pages - 1);
            emptyText.gameObject.SetActive(all.Count == 0);
            countText.text = all.Count + " of " + TribeLibrary.Goal + " made"
                + (all.Count > 0 && all.Count < TribeLibrary.PerGame ? " \u00b7 stand-ins fill up to four" : "");
            pageText.text = (page + 1) + " / " + pages;
            prevBtn.interactable = page > 0;
            nextBtn.interactable = page < pages - 1;

            const float rowH = 66f, gap = 10f;
            for (int k = 0; k < PerPage && page * PerPage + k < all.Count; k++)
            {
                var e = all[page * PerPage + k];
                float y = -k * (rowH + gap);
                var row = UiKit.Box(list, "row", CreatorLook.Tile, UiKit.Round).rectTransform
                    .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, y - rowH), new Vector2(0f, y));
                Image Dot(string name, Color c, Sprite s)
                {
                    var img = UiKit.Box(row, name, Solid(c), s);
                    img.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -18f), new Vector2(52f, 18f));
                    return img;
                }
                Dot("colour", e.design.bodyColor, UiKit.Circle);
                Dot("pattern", e.design.Accent, CreatorLook.PatternSprite(e.design.Pattern)).type = Image.Type.Simple;
                var nameText = UiKit.Label(row, e.name, 21, CreatorLook.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                nameText.supportRichText = false;
                nameText.rectTransform.Place(Vector2.zero, new Vector2(0.32f, 1f), new Vector2(68f, 0f), Vector2.zero);
                var s = CreatureStats.From(e.design);
                string diet = s.diet switch
                {
                    Diet.Herbivore => "eats plants",
                    Diet.Carnivore => "hunter",
                    Diet.Omnivore => "eats anything",
                    _ => "no mouth",
                };
                string legs = s.legPairs == 0 ? "no legs" : s.legPairs * 2 + " legs";
                UiKit.Label(row, e.Mood + "  \u00b7  " + diet + "  \u00b7  " + legs + "\nLikes " + TribeLibrary.IdeaName(e.likes[0]) + ", " + TribeLibrary.IdeaName(e.likes[1]) + "  \u00b7  " + TribeLibrary.Huts[e.hut],
                    15, CreatorLook.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0.32f, 0f), Vector2.one, new Vector2(8f, 0f), new Vector2(-298f, 0f));
                void Side(string name, string label, bool hot, float x0, float x1, UnityEngine.Events.UnityAction press) =>
                    UiKit.Btn(row, name, label, 18, hot ? CreatorLook.Coral : CreatorLook.Panel, hot ? CreatorLook.OnCoral : CreatorLook.Ink, press).GetComponent<RectTransform>()
                        .Place(new Vector2(1f, 0f), Vector2.one, new Vector2(x0, 10f), new Vector2(x1, -10f));
                Side("edit", "Edit", false, -292f, -210f, () => Edit(e));
                Side("details", "Details", false, -202f, -110f, () => Details(e));
                bool sure = confirmDelete == e;
                Side("delete", sure ? "Sure?" : "Delete", sure, -102f, -12f, () => Delete(e));
            }
        }

        /// The creature comes first; once it's done, its tribe's details open.
        public void NewTribe()
        {
            int n = TribeLibrary.All.Count;
            var e = new TribeEntry
            {
                name = "Tribe " + (n + 1),
                mood = n % TribeLibrary.MoodCount,
                hut = n % TribeLibrary.Huts.Length,
                likes = new[] { n * 2 % TribeLibrary.IdeaCount + 1, (n * 2 + 1) % TribeLibrary.IdeaCount + 1 },
            };
            e.design.name = e.name;
            game.EditTribe(e.design, saved =>
            {
                TakeCreature(e, saved);
                TribeLibrary.All.Add(e);
                TribeLibrary.Save();
                page = (TribeLibrary.All.Count - 1) / PerPage;
                shown = e;
            });
        }

        /// Changes the tribe's creature. (It comes back to where it was opened from: the list or the details.)
        public void Edit(TribeEntry entry)
        {
            game.EditTribe(entry.design, saved =>
            {
                TakeCreature(entry, saved);
                TribeLibrary.Save();
            });
        }

        /// The tribe and its creature share one name, which can be typed in either place.
        static void TakeCreature(TribeEntry e, CreatureDesign d)
        {
            e.design = d;
            e.name = d.name;
        }

        public void Delete(TribeEntry entry)
        {
            if (!TribeLibrary.All.Contains(entry)) return;
            if (confirmDelete != entry) { confirmDelete = entry; Rebuild(); return; }
            confirmDelete = null;
            TribeLibrary.All.Remove(entry);
            TribeLibrary.Save();
            Rebuild();
        }

        // ---------- The details ----------

        void Changed()
        {
            TribeLibrary.Save();
            RefreshDetails();
        }

        void KeepTypedName() => Rename(nameField.text);

        /// An empty name keeps the old one.
        public void Rename(string name)
        {
            if (shown == null) return;
            name = name.Trim();
            if (name.Length == 0 || name == shown.name) { nameField.SetTextWithoutNotify(shown.name); return; }
            shown.name = shown.design.name = name;
            Changed();
        }

        public void SetMood(int mood) { shown.mood = mood; Changed(); }
        public void SetHut(int hut) { shown.hut = hut; Changed(); }

        /// There are always two: a new one takes the place of the one chosen longest ago.
        public void Like(int idea)
        {
            if (Array.IndexOf(shown.likes, idea) >= 0) return;
            shown.likes = new[] { shown.likes[1], idea };
            Changed();
        }

        // ---------- Pictures of the hut shapes ----------

        static readonly Sprite[] hutSprites = new Sprite[TribeLibrary.Huts.Length];

        /// A simple picture of a hut shape: pale walls, a darker roof and a dark door, to be tinted in the tribe's colour.
        public static Sprite HutSprite(int hut)
        {
            if (hutSprites[hut] != null) return hutSprites[hut];
            const int n = 160;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / n * 2f - 1f), v = (y + 0.5f) / n * 2f - 1f;
                    var c = new Color(1f, 1f, 1f, 0f);
                    // Paints a shape over what's there (d: how far outside it the point is).
                    void Paint(float d, float shade)
                    {
                        float a = Mathf.Clamp01(0.5f - d * n * 0.5f);
                        c = new Color(Mathf.Lerp(c.r, shade, a), Mathf.Lerp(c.g, shade, a), Mathf.Lerp(c.b, shade, a), Mathf.Max(c.a, a));
                    }
                    // A block that narrows from halfLow (at low) to halfHigh (at high).
                    float Block(float halfLow, float halfHigh, float low, float high) =>
                        Mathf.Max(u - Mathf.Lerp(halfLow, halfHigh, Mathf.InverseLerp(low, high, v)), Mathf.Max(low - v, v - high));
                    float Door(float half, float low, float top) =>
                        Mathf.Max(low - v, v < top ? u - half : new Vector2(u, v - top).magnitude - half);
                    const float wall = 1f, roof = 0.62f, dark = 0.22f;
                    switch (hut)
                    {
                        case 0:
                            Paint(Mathf.Max(new Vector2(u, (v + 0.62f) * 0.68f).magnitude - 0.86f, -0.62f - v), wall);
                            Paint(Mathf.Max(new Vector2(u, (v + 0.62f) * 0.68f).magnitude - 0.86f, 0.3f - v), roof);
                            Paint(Door(0.2f, -0.62f, -0.25f), dark);
                            break;
                        case 1:
                            // Two poles cross at the top.
                            Paint(Mathf.Max(Mathf.Abs(u - Mathf.Abs(v - 0.62f) * 0.55f) - 0.035f, Mathf.Max(0.3f - v, v - 0.92f)), dark);
                            Paint(Block(0.82f, 0.03f, -0.62f, 0.66f), wall);
                            Paint(Block(0.42f, 0.03f, 0f, 0.66f), roof);
                            Paint(Block(0.24f, 0.01f, -0.62f, 0f), dark);
                            break;
                        case 2:
                            Paint(Block(0.84f, 0.84f, -0.62f, 0.02f), wall);
                            Paint(Block(0.98f, 0.66f, -0.02f, 0.46f), roof);
                            Paint(Door(0.17f, -0.62f, -0.3f), dark);
                            break;
                        default:
                            Paint(Mathf.Max(Mathf.Abs(u - 0.46f) - 0.05f, Mathf.Max(-0.88f - v, v + 0.2f)), dark);
                            Paint(Block(0.7f, 0.7f, -0.38f, -0.28f), roof);
                            Paint(Block(0.58f, 0.58f, -0.28f, 0.2f), wall);
                            Paint(Block(0.86f, 0.04f, 0.14f, 0.82f), roof);
                            Paint(Door(0.15f, -0.28f, -0.06f), dark);
                            break;
                    }
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontSave;
            return hutSprites[hut] = s;
        }
    }
}
