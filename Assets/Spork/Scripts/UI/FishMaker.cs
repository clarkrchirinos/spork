using Spork.Cell;
using Spork.Fish;
using Spork.FishStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The designer's list of the other fish in the bay, opened by typing the secret code while swimming.
    /// New and Edit open the fish editor in maker mode; Delete asks twice. Everything is saved straight away.
    public class FishMaker : MonoBehaviour
    {
        const int PerPage = 6;

        FishStageGame game;
        Canvas canvas;
        RectTransform list;
        Text pageText, emptyText;
        Button prevBtn, nextBtn;
        int page, confirmDelete = -1;

        public Canvas Canvas => canvas;
        public bool IsOpen => canvas != null && canvas.enabled;

        public void Init(FishStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 30);
            var root = canvas.transform;
            UiKit.Box(root, "dim", new Color(0f, 0.05f, 0.06f, 0.6f)).rectTransform.Fill();
            var card = UiKit.Box(root, "card", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430f, -360f), new Vector2(430f, 360f));
            UiKit.Label(card, "Fish maker", 32, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -70f), new Vector2(-32f, -26f));
            UiKit.Label(card, "Designer only. These fish live in the bay: prey are small, normal fish are the size you start at, predators are big and hunt you, and peers are always your size.", 17, UiKit.Muted, TextAnchor.UpperLeft).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -116f), new Vector2(-32f, -74f));

            list = UiKit.Rect("list", card).Place(Vector2.zero, Vector2.one, new Vector2(28f, 104f), new Vector2(-28f, -126f));
            emptyText = UiKit.Label(list, "No fish yet. Press New fish to make one.", 20, UiKit.Muted, TextAnchor.MiddleCenter);
            emptyText.rectTransform.Fill();

            prevBtn = UiKit.Btn(card, "prev", "<", 22, UiKit.ButtonBg, UiKit.Ink, () => { page--; Rebuild(); });
            prevBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(28f, 30f), new Vector2(84f, 82f));
            pageText = UiKit.Label(card, "", 17, UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            pageText.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(88f, 30f), new Vector2(178f, 82f));
            nextBtn = UiKit.Btn(card, "next", ">", 22, UiKit.ButtonBg, UiKit.Ink, () => { page++; Rebuild(); });
            nextBtn.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(182f, 30f), new Vector2(238f, 82f));

            UiKit.Btn(card, "close", "Close", 22, UiKit.ButtonBg, UiKit.Ink, game.CloseMaker).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-180f, 30f), new Vector2(-28f, 82f));
            UiKit.Btn(card, "new", "New fish", 22, UiKit.Accent, UiKit.AccentInk, NewFish).GetComponent<RectTransform>()
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-380f, 30f), new Vector2(-196f, 82f));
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
            var all = FishLibrary.All;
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
                var row = UiKit.Box(list, "row", UiKit.Well, UiKit.Round).rectTransform
                    .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - rowH), new Vector2(0f, y));
                var c = e.design.bodyColor;
                UiKit.Box(row, "colour", new Color(c.r, c.g, c.b, 1f), UiKit.Circle).rectTransform
                    .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -18f), new Vector2(52f, 18f));
                UiKit.Label(row, e.design.name, 21, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(Vector2.zero, new Vector2(0.3f, 1f), new Vector2(68f, 0f), Vector2.zero);
                var s = FishStats.From(e.design);
                string diet = s.diet switch
                {
                    Diet.Herbivore => "grazer",
                    Diet.Carnivore => "hunter",
                    Diet.Omnivore => "eats anything",
                    _ => "no mouth",
                };
                string size = e.kind == FishKind.Peer ? "your size" : FishLibrary.Scale(e.kind) + "x";
                UiKit.Label(row, e.kind + " (" + size + ")  \u00b7  " + diet + "  \u00b7  " + FishLibrary.SpawnCount(e.kind) + " in the bay",
                    16, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0.3f, 0f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-230f, 0f));
                var entry = e;
                UiKit.Btn(row, "edit", "Edit", 18, UiKit.ButtonBg, UiKit.Ink, () => Edit(entry)).GetComponent<RectTransform>()
                    .Place(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-220f, 10f), new Vector2(-122f, -10f));
                bool sure = confirmDelete == i;
                UiKit.Btn(row, "delete", sure ? "Sure?" : "Delete", 18, sure ? new Color(0.95f, 0.16f, 0.2f) : UiKit.ButtonBg, UiKit.Ink, () => Delete(entry))
                    .GetComponent<RectTransform>().Place(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-112f, 10f), new Vector2(-12f, -10f));
            }
        }

        public void NewFish()
        {
            var e = new FishEntry();
            e.design.name = "Fish " + (FishLibrary.All.Count + 1);
            game.EditFish(e, saved =>
            {
                FishLibrary.All.Add(saved);
                FishLibrary.Save();
                page = (FishLibrary.All.Count - 1) / PerPage;
            });
        }

        void Edit(FishEntry entry)
        {
            confirmDelete = -1;
            game.EditFish(entry, saved =>
            {
                int index = FishLibrary.All.IndexOf(entry);
                if (index >= 0) FishLibrary.All[index] = saved;
                FishLibrary.Save();
            });
        }

        void Delete(FishEntry entry)
        {
            int index = FishLibrary.All.IndexOf(entry);
            if (index < 0) return;
            if (confirmDelete != index) { confirmDelete = index; Rebuild(); return; }
            confirmDelete = -1;
            FishLibrary.All.RemoveAt(index);
            FishLibrary.Save();
            Rebuild();
        }
    }
}
