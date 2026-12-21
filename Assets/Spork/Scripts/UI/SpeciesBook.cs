using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The creature book (B): every species on the island, how it acts, and how you're getting on with it, with what is left
    /// to find along the bottom. Species you haven't met show as "???". The game stands still while it's open.
    public class SpeciesBook : MonoBehaviour
    {
        Canvas canvas;
        CreatureStageGame game;
        RectTransform page;
        public bool IsOpen => canvas != null && canvas.enabled;
        public Canvas Canvas => canvas;

        public static readonly Color ShyColor = new Color(0.55f, 0.85f, 1f), CalmColor = new Color(0.6f, 0.95f, 0.6f), FierceColor = new Color(1f, 0.5f, 0.42f);

        public void Build(CreatureStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 25);
            UiKit.Box(canvas.transform, "Dim", new Color(0f, 0.03f, 0.05f, 0.6f)).rectTransform.Fill(-800f);
            canvas.enabled = false;
        }

        public void Show(bool on)
        {
            canvas.enabled = on;
            if (page != null) Spork.Cell.CellAssets.Kill(page.gameObject);
            page = null;
            if (on) Fill();
        }

        /// How things stand with a species, in a few words.
        public static string Standing(Nest n)
        {
            int friends = n.members.FindAll(m => m.friend).Count, beaten = n.members.FindAll(m => m.beatenOnce).Count, all = n.members.Count;
            if (n.beaten) return "Beaten: nest empty";
            if (n.befriended) return "All friends!";
            if (friends > 0) return "Friends  " + friends + " of " + all;
            if (n.fought) return "Fought  " + beaten + " of " + all + " beaten";
            return n.met ? "Met" : "Not met yet";
        }

        /// What is found so far, for the bottom of the page.
        public string Totals()
        {
            int parts = 0, got = 0;
            foreach (var d in CreaturePartCatalog.All)
            {
                if (d.devOnly) continue;
                parts++;
                if (game.unlocked.Contains(d.id)) got++;
            }
            var nests = game.wild.nests;
            return "Species met  " + nests.FindAll(n => n.met).Count + "/" + nests.Count
                + "     Places  " + game.found.Count + "/" + game.island.places.Count
                + "     Bone piles  " + game.bones.Dug + "/" + game.bones.piles.Count
                + "     Parts  " + got + "/" + parts;
        }

        void Fill()
        {
            page = UiKit.Box(canvas.transform, "Page", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-640f, -430f), new Vector2(640f, 430f));
            UiKit.Label(page, "Creature book", 34, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0.6f, 1f), new Vector2(34f, -74f), new Vector2(0f, -18f));
            UiKit.Label(page, "B or Esc: close", 18, UiKit.Muted, TextAnchor.MiddleRight, FontStyle.Bold).rectTransform
                .Place(new Vector2(0.6f, 1f), Vector2.one, new Vector2(0f, -74f), new Vector2(-34f, -18f));
            var nests = game.wild.nests;
            int rows = Mathf.Max(1, Mathf.CeilToInt(nests.Count / 2f));
            float rowH = Mathf.Min(68f, 690f / rows);
            for (int i = 0; i < nests.Count; i++)
            {
                var n = nests[i];
                bool right = i >= rows;
                float y = -88f - (i % rows) * rowH;
                var row = UiKit.Box(page, "row", UiKit.Well, UiKit.Round).rectTransform
                    .Place(new Vector2(right ? 0.5f : 0f, 1f), new Vector2(right ? 1f : 0.5f, 1f), new Vector2(right ? 8f : 28f, y - rowH + 8f), new Vector2(right ? -28f : -8f, y));
                var c = n.met ? n.entry.design.bodyColor : new Color(0.12f, 0.2f, 0.22f);
                UiKit.Box(row, "colour", new Color(c.r, c.g, c.b, 1f), UiKit.Circle).rectTransform
                    .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, -17f), new Vector2(48f, 17f));
                UiKit.Label(row, n.met ? n.Name : "???", 21, n.met ? UiKit.Ink : UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                    .Place(Vector2.zero, new Vector2(0.45f, 1f), new Vector2(62f, 0f), Vector2.zero);
                if (n.met)
                {
                    var k = n.entry.kind;
                    UiKit.Label(row, k.ToString(), 18, k == CreatureKind.Shy ? ShyColor : k == CreatureKind.Fierce ? FierceColor : CalmColor, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                        .Place(new Vector2(0.45f, 0f), new Vector2(0.6f, 1f), Vector2.zero, Vector2.zero);
                }
                UiKit.Label(row, Standing(n), 18, n.befriended ? LandHud.FriendPink : n.beaten ? UiKit.Accent : UiKit.Muted, TextAnchor.MiddleRight, FontStyle.Bold).rectTransform
                    .Place(new Vector2(0.6f, 0f), Vector2.one, Vector2.zero, new Vector2(-16f, 0f));
            }
            UiKit.Label(page, Totals(), 20, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(20f, 14f), new Vector2(-20f, 60f));
        }
    }
}
