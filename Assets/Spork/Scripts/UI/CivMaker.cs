using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using Spork.ModernWarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The designer's list of the civilizations' creatures for the modern war stage, opened by typing the secret code while
    /// walking. New and Edit open the creature creator (every part, no DNA), where the name is given too; Delete asks twice.
    /// Under the designer's own come the stand-ins that still fill the empty places. Everything is saved straight away.
    public class CivMaker : MonoBehaviour
    {
        public const int PerPage = 7;

        CreatureStageGame game;
        Canvas canvas;
        RectTransform list;
        Text pageText, countText;
        Button prevBtn, nextBtn;
        int page;
        CivEntry confirmDelete;

        public Canvas Canvas => canvas;
        public bool IsOpen => canvas != null && canvas.enabled;

        public void Init(CreatureStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 30);
            var root = canvas.transform;
            UiKit.Box(root, "dim", new Color(0.1f, 0.2f, 0.25f, 0.45f)).rectTransform.Fill();
            var card = UiKit.Box(root, "card", CreatorLook.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, -400f), new Vector2(460f, 400f));
            UiKit.Label(card, "Civilization maker", 32, CreatorLook.Ink, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -70f), new Vector2(-32f, -26f));
            UiKit.Label(card, "Designer only. These are the peoples across the sea in the modern war stage. Every new game picks twelve at random. Stand-ins fill the places that are still empty.", 17, CreatorLook.Muted, TextAnchor.UpperLeft).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -120f), new Vector2(-32f, -74f));
            countText = UiKit.Label(card, "", 17, CreatorLook.Ink, TextAnchor.UpperRight, FontStyle.Bold);
            countText.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(400f, -66f), new Vector2(-32f, -36f));

            list = UiKit.Rect("list", card).Place(Vector2.zero, Vector2.one, new Vector2(28f, 104f), new Vector2(-28f, -130f));

            prevBtn = UiKit.Btn(card, "prev", "<", 22, CreatorLook.Tile, CreatorLook.Ink, () => { page--; Rebuild(); });
            prevBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(28f, 30f), new Vector2(84f, 82f));
            pageText = UiKit.Label(card, "", 17, CreatorLook.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            pageText.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(88f, 30f), new Vector2(178f, 82f));
            nextBtn = UiKit.Btn(card, "next", ">", 22, CreatorLook.Tile, CreatorLook.Ink, () => { page++; Rebuild(); });
            nextBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(182f, 30f), new Vector2(238f, 82f));

            UiKit.Btn(card, "close", "Close", 22, CreatorLook.Tile, CreatorLook.Ink, game.CloseMaker).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-180f, 30f), new Vector2(-28f, 82f));
            UiKit.Btn(card, "new", "New civilization", 22, CreatorLook.Coral, CreatorLook.OnCoral, NewCiv).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-420f, 30f), new Vector2(-196f, 82f));
            canvas.enabled = false;
        }

        public void Show(bool on)
        {
            canvas.enabled = on;
            confirmDelete = null;
            if (on) Rebuild();
        }

        static Color Solid(Color c) => new Color(c.r, c.g, c.b, 1f);
        static Color Faint(Color c) => new Color(c.r, c.g, c.b, c.a * 0.45f);

        void Rebuild()
        {
            for (int i = list.childCount - 1; i >= 0; i--) CellAssets.Kill(list.GetChild(i).gameObject);
            var rows = new List<CivEntry>(CivLibrary.All);
            rows.AddRange(CivLibrary.Fillers());
            int pages = Mathf.Max(1, Mathf.CeilToInt(rows.Count / (float)PerPage));
            page = Mathf.Clamp(page, 0, pages - 1);
            countText.text = CivLibrary.All.Count + " of " + CivLibrary.PerGame + " made";
            pageText.text = (page + 1) + " / " + pages;
            prevBtn.interactable = page > 0;
            nextBtn.interactable = page < pages - 1;
            for (int k = 0; k < PerPage && page * PerPage + k < rows.Count; k++) Row(rows[page * PerPage + k], k);
        }

        void Row(CivEntry e, int k)
        {
            const float rowH = 66f, gap = 10f;
            float y = -k * (rowH + gap);
            var row = UiKit.Box(list, "row", e.standIn ? Faint(CreatorLook.Tile) : CreatorLook.Tile, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, y - rowH), new Vector2(0f, y));
            Image Dot(string name, Color c, Sprite s)
            {
                var img = UiKit.Box(row, name, Solid(c), s);
                img.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -18f), new Vector2(52f, 18f));
                return img;
            }
            Dot("colour", e.design.bodyColor, UiKit.Circle);
            Dot("pattern", e.design.Accent, CreatorLook.PatternSprite(e.design.Pattern)).type = Image.Type.Simple;
            var nameText = UiKit.Label(row, e.Name, 21, CreatorLook.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            nameText.supportRichText = false;
            nameText.rectTransform.Place(Vector2.zero, new Vector2(0.4f, 1f), new Vector2(68f, 0f), Vector2.zero);
            var s = CreatureStats.From(e.design);
            string diet = s.diet switch
            {
                Diet.Herbivore => "eats plants",
                Diet.Carnivore => "hunter",
                Diet.Omnivore => "eats anything",
                _ => "no mouth",
            };
            string legs = s.legPairs == 0 ? "no legs" : s.legPairs * 2 + " legs";
            UiKit.Label(row, diet + "  \u00b7  " + legs, 16, CreatorLook.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0.4f, 0f), Vector2.one, new Vector2(8f, 0f), new Vector2(-230f, 0f));
            if (e.standIn)
            {
                UiKit.Label(row, "stand-in", 16, CreatorLook.Muted, TextAnchor.MiddleRight).rectTransform
                    .Place(new Vector2(1f, 0f), Vector2.one, new Vector2(-220f, 0f), new Vector2(-24f, 0f));
                return;
            }
            void Side(string name, string label, bool hot, float x0, float x1, UnityEngine.Events.UnityAction press) =>
                UiKit.Btn(row, name, label, 18, hot ? CreatorLook.Coral : CreatorLook.Panel, hot ? CreatorLook.OnCoral : CreatorLook.Ink, press).GetComponent<RectTransform>()
                    .Place(new Vector2(1f, 0f), Vector2.one, new Vector2(x0, 10f), new Vector2(x1, -10f));
            Side("edit", "Edit", false, -220f, -122f, () => Edit(e));
            bool sure = confirmDelete == e;
            Side("delete", sure ? "Sure?" : "Delete", sure, -112f, -12f, () => Delete(e));
        }

        public void NewCiv()
        {
            var e = new CivEntry { Name = CivLibrary.FreeName() };
            game.EditCiv(e, saved =>
            {
                Take(e, saved);
                CivLibrary.All.Add(e);
                CivLibrary.Save();
                page = (CivLibrary.All.Count - 1) / PerPage;
            });
        }

        public void Edit(CivEntry entry)
        {
            game.EditCiv(entry, saved =>
            {
                Take(entry, saved);
                CivLibrary.Save();
            });
        }

        static void Take(CivEntry e, CreatureDesign d)
        {
            e.design = d;
            e.Name = d.name.Trim();
        }

        public void Delete(CivEntry entry)
        {
            if (!CivLibrary.All.Contains(entry)) return;
            if (confirmDelete != entry) { confirmDelete = entry; Rebuild(); return; }
            confirmDelete = null;
            CivLibrary.All.Remove(entry);
            CivLibrary.Save();
            Rebuild();
        }
    }
}
