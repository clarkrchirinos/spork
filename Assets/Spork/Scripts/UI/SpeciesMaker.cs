using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The designer's list of the island's wild species, opened by typing the secret code while walking.
    /// New and Edit open the creature editor in maker mode (every part, no DNA, a kind picker); Delete asks twice.
    /// Everything is saved straight away.
    public class SpeciesMaker : MonoBehaviour
    {
        public const int PerPage = 7;

        CreatureStageGame game;
        Canvas canvas;
        RectTransform list;
        Text pageText, emptyText;
        Button prevBtn, nextBtn;
        int page, confirmDelete = -1;

        public Canvas Canvas => canvas;
        public bool IsOpen => canvas != null && canvas.enabled;
        public int Page => page;

        public void Init(CreatureStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 30);
            var root = canvas.transform;
            UiKit.Box(root, "dim", new Color(0.1f, 0.2f, 0.25f, 0.45f)).rectTransform.Fill();
            var card = UiKit.Box(root, "card", CreatorLook.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, -400f), new Vector2(460f, 400f));
            UiKit.Label(card, "Species maker", 32, CreatorLook.Ink, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -70f), new Vector2(-32f, -26f));
            UiKit.Label(card, "Designer only. These are the island's wild creatures. Shy ones run from you, calm ones mind their own business, fierce ones attack near their nest, and giants are huge and can't be befriended.", 17, CreatorLook.Muted, TextAnchor.UpperLeft).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -120f), new Vector2(-32f, -74f));

            list = UiKit.Rect("list", card).Place(Vector2.zero, Vector2.one, new Vector2(28f, 104f), new Vector2(-28f, -130f));
            emptyText = UiKit.Label(list, "No species yet. Press New species to make one.", 20, CreatorLook.Muted, TextAnchor.MiddleCenter);
            emptyText.rectTransform.Fill();

            prevBtn = UiKit.Btn(card, "prev", "<", 22, CreatorLook.Tile, CreatorLook.Ink, () => { page--; Rebuild(); });
            prevBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(28f, 30f), new Vector2(84f, 82f));
            pageText = UiKit.Label(card, "", 17, CreatorLook.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            pageText.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(88f, 30f), new Vector2(178f, 82f));
            nextBtn = UiKit.Btn(card, "next", ">", 22, CreatorLook.Tile, CreatorLook.Ink, () => { page++; Rebuild(); });
            nextBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(182f, 30f), new Vector2(238f, 82f));

            UiKit.Btn(card, "close", "Close", 22, CreatorLook.Tile, CreatorLook.Ink, game.CloseMaker).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-180f, 30f), new Vector2(-28f, 82f));
            UiKit.Btn(card, "new", "New species", 22, CreatorLook.Coral, CreatorLook.OnCoral, NewSpecies).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-400f, 30f), new Vector2(-196f, 82f));
            canvas.enabled = false;
        }

        public void Show(bool on)
        {
            canvas.enabled = on;
            confirmDelete = -1;
            if (on) Rebuild();
        }

        void Rebuild()
        {
            for (int i = list.childCount - 1; i >= 0; i--)
                if (list.GetChild(i) != emptyText.transform) CellAssets.Kill(list.GetChild(i).gameObject);
            var all = SpeciesLibrary.All;
            int pages = Mathf.Max(1, Mathf.CeilToInt(all.Count / (float)PerPage));
            page = Mathf.Clamp(page, 0, pages - 1);
            emptyText.gameObject.SetActive(all.Count == 0);
            pageText.text = (page + 1) + " / " + pages;
            prevBtn.interactable = page > 0;
            nextBtn.interactable = page < pages - 1;

            const float rowH = 66f, gap = 10f;
            for (int k = 0; k < PerPage; k++)
            {
                int i = page * PerPage + k;
                if (i >= all.Count) break;
                var e = all[i];
                float y = -k * (rowH + gap);
                var row = UiKit.Box(list, "row", CreatorLook.Tile, UiKit.Round).rectTransform
                    .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - rowH), new Vector2(0f, y));
                var c = e.design.bodyColor;
                UiKit.Box(row, "colour", new Color(c.r, c.g, c.b, 1f), UiKit.Circle).rectTransform
                    .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -18f), new Vector2(52f, 18f));
                var mark = e.design.Accent;
                var marks = UiKit.Box(row, "pattern", new Color(mark.r, mark.g, mark.b, 1f), CreatorLook.PatternSprite(e.design.Pattern));
                marks.type = Image.Type.Simple;
                marks.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -18f), new Vector2(52f, 18f));
                UiKit.Label(row, e.design.name, 21, CreatorLook.Ink, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(Vector2.zero, new Vector2(0.34f, 1f), new Vector2(68f, 0f), Vector2.zero);
                var s = CreatureStats.From(e.design);
                string diet = s.diet switch
                {
                    Diet.Herbivore => "eats plants",
                    Diet.Carnivore => "hunter",
                    Diet.Omnivore => "eats anything",
                    _ => "no mouth",
                };
                string legs = s.legPairs == 0 ? "no legs" : s.legPairs * 2 + " legs";
                UiKit.Label(row, e.kind + " (" + SpeciesLibrary.Scale(e.kind) + "x)  \u00b7  " + diet + "  \u00b7  " + legs,
                    16, CreatorLook.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0.34f, 0f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-230f, 0f));
                var entry = e;
                UiKit.Btn(row, "edit", "Edit", 18, CreatorLook.Panel, CreatorLook.Ink, () => Edit(entry)).GetComponent<RectTransform>()
                    .Place(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-220f, 10f), new Vector2(-122f, -10f));
                bool sure = confirmDelete == i;
                UiKit.Btn(row, "delete", sure ? "Sure?" : "Delete", 18, sure ? CreatorLook.Coral : CreatorLook.Panel, sure ? CreatorLook.OnCoral : CreatorLook.Ink, () => Delete(entry))
                    .GetComponent<RectTransform>().Place(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-112f, 10f), new Vector2(-12f, -10f));
            }
        }

        public void NewSpecies()
        {
            var e = new SpeciesEntry();
            e.design.name = "Species " + (SpeciesLibrary.All.Count + 1);
            game.EditSpecies(e, saved =>
            {
                SpeciesLibrary.All.Add(saved);
                SpeciesLibrary.Save();
                page = (SpeciesLibrary.All.Count - 1) / PerPage;
            });
        }

        public void Edit(SpeciesEntry entry)
        {
            confirmDelete = -1;
            game.EditSpecies(entry, saved =>
            {
                int index = SpeciesLibrary.All.IndexOf(entry);
                if (index >= 0) SpeciesLibrary.All[index] = saved;
                SpeciesLibrary.Save();
            });
        }

        public void Delete(SpeciesEntry entry)
        {
            int index = SpeciesLibrary.All.IndexOf(entry);
            if (index < 0) return;
            if (confirmDelete != index) { confirmDelete = index; Rebuild(); return; }
            confirmDelete = -1;
            SpeciesLibrary.All.RemoveAt(index);
            SpeciesLibrary.Save();
            Rebuild();
        }
    }
}
