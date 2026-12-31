using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The strangers on the tribe stage's screen: four round signs at the top with their chiefs' faces and hearts, a picture over
    /// a village of what it asks for, a ? over somebody lost, and the card of one tribe.
    public class StrangerHud
    {
        class Sign { public Button button; public Image face, badge, ring, fist; public Text empty, mark; public Image[] hearts; public Button wish; public Image wishPicture, lost; }

        readonly TribeStageGame game;
        readonly Sign[] signs = new Sign[TribeLibrary.PerGame];
        readonly RectTransform card;
        readonly Image cardFace, cardRim;
        readonly Image[] cardHearts;
        public readonly Text title, about, ask, answer, likes;
        public readonly Button askButton, giftButton, closeButton, attackButton;
        /// Attack was pressed once: once more, and they go.
        bool sure;
        /// The tribe whose card is open, or null.
        public StrangerTribe Open { get; private set; }
        float clock;

        static readonly Color Full = new Color(1f, 0.36f, 0.45f), Empty = new Color(0.12f, 0.07f, 0.05f, 0.9f);

        public Button SignOf(int i) => signs[i].button;
        public bool WishShowing(int i) => signs[i].wish.gameObject.activeSelf;
        public bool FistShowing(int i) => signs[i].fist.gameObject.activeSelf && signs[i].fist.sprite == Pictures.Fist;
        public bool FriendShowing(int i) => signs[i].fist.gameObject.activeSelf && signs[i].fist.sprite == Pictures.Heart;
        /// Two guests with their heads together, and hearts over those who are friends now.
        readonly RectTransform psst;
        public bool PsstShowing => psst.gameObject.activeSelf;
        readonly List<(Image heart, Member who, float until)> love = new List<(Image, Member, float)>();
        public int LoveShowing => love.Count;
        readonly Transform over;

        public void Love(Member who)
        {
            var h = Picture(over, Pictures.Heart, Full);
            h.transform.SetAsFirstSibling();
            love.Add((h, who, clock + 5f + who.seed % 10 * 0.12f));
        }

        void StepFeast(Camera cam)
        {
            var two = game.strangers.Whispering;
            Over(psst, two.HasValue ? (two.Value.a.Position + two.Value.b.Position) * 0.5f + Vector3.up * (two.Value.a.Height + 0.5f) : (Vector3?)null, cam, 34f);
            for (int i = love.Count - 1; i >= 0; i--)
            {
                var (heart, who, until) = love[i];
                if (clock > until || who == null) { Object.Destroy(heart.gameObject); love.RemoveAt(i); continue; }
                float up = 1f + 0.25f * Mathf.Sin(clock * 5f + who.seed);
                Over(heart.transform, who.Position + Vector3.up * (who.Height + 0.3f + 0.35f * up), cam, 13f + 3f * up);
            }
        }
        /// Only tribes that have come (or are on their way) have a sign; those there are stand in the middle.
        public bool SignShowing(int i) => signs[i].button.gameObject.activeSelf;
        int placed = -1;
        void PlaceSigns(int count)
        {
            if (count == placed) return;
            placed = count;
            var top = new Vector2(0.5f, 1f);
            for (int i = 0; i < signs.Length; i++)
            {
                float x = (i - (count - 1) * 0.5f) * 92f;
                ((RectTransform)signs[i].button.transform).Place(top, top, new Vector2(x - 34f, -80f), new Vector2(x + 34f, -12f));
                for (int k = 0; k < Strangers.Hearts; k++) signs[i].hearts[k].rectTransform.Place(top, top, new Vector2(x - 36f + k * 18.5f, -100f), new Vector2(x - 19.5f + k * 18.5f, -83.5f));
            }
        }
        public bool LostShowing(int i) => signs[i].lost.gameObject.activeSelf;
        public int HeartsShowing(int i) => signs[i].hearts.Count(h => h.gameObject.activeSelf && h.color == Full);

        static Image Picture(Transform parent, Sprite s, Color c)
        {
            var i = UiKit.Box(parent, "picture", c, s);
            i.type = Image.Type.Simple;
            i.preserveAspect = true;
            i.raycastTarget = false;
            return i;
        }

        static Button Press(Transform parent, string name, int size, UnityEngine.Events.UnityAction click, Sprite shape = null)
        {
            var b = UiKit.Btn(parent, name, "", size, UiKit.ButtonBg, UiKit.Ink, click, shape);
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            return b;
        }

        /// A round picture of somebody's face.
        internal static Image Round(Transform parent, float inset)
        {
            var mask = UiKit.Box(parent, "round", Color.white, UiKit.Circle);
            mask.type = Image.Type.Simple;
            mask.raycastTarget = false;
            mask.rectTransform.Fill(inset);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var face = Picture(mask.transform, null, Color.white);
            face.rectTransform.Fill();
            return face;
        }

        static Image[] Hearts(Transform parent, Vector2 anchor, float x, float y, float size, float gap)
        {
            var row = new Image[Strangers.Hearts];
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = Picture(parent, Pictures.Heart, Empty);
                row[i].rectTransform.Place(anchor, anchor, new Vector2(x + i * gap, y - size), new Vector2(x + i * gap + size, y));
            }
            return row;
        }

        static RectTransform Put(Component c, float x, float y, float w, float h) => ((RectTransform)c.transform).Place(Vector2.up, Vector2.up, new Vector2(x, -y - h), new Vector2(x + w, -y));

        public StrangerHud(TribeStageGame g, Transform root)
        {
            game = g;
            over = root;
            var bubble = UiKit.Box(root, "Psst", new Color(1f, 1f, 1f, 0.94f), UiKit.Circle);
            bubble.type = Image.Type.Simple;
            bubble.raycastTarget = false;
            psst = bubble.rectTransform;
            UiKit.Label(psst, "psst!", 20, new Color(0.2f, 0.13f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Fill();
            psst.gameObject.SetActive(false);
            var top = new Vector2(0.5f, 1f);
            for (int i = 0; i < signs.Length; i++)
            {
                int k = i;
                var s = signs[i] = new Sign();
                // (Pictures out on the island lie under everything else.)
                s.wish = Press(root, "wish " + i, 16, () => Show(k), UiKit.Circle);
                s.wish.image.type = Image.Type.Simple;
                s.wish.image.color = new Color(1f, 1f, 1f, 0.94f);
                s.wishPicture = Picture(s.wish.transform, null, Color.white);
                s.wishPicture.rectTransform.Fill(10f);
                s.wish.transform.SetAsFirstSibling();
                s.lost = Picture(root, UiKit.Circle, new Color(1f, 1f, 1f, 0.94f));
                Picture(s.lost.transform, Pictures.Lost, Color.white).rectTransform.Fill(8f);
                s.lost.transform.SetAsFirstSibling();

                s.button = Press(root, "sign " + i, 30, () => Fly(k), UiKit.Circle);
                s.button.image.type = Image.Type.Simple;

                s.ring = s.button.image;
                s.face = Round(s.button.transform, 5f);
                s.empty = s.button.GetComponentInChildren<Text>();
                s.badge = Picture(s.button.transform, UiKit.Circle, UiKit.Accent);
                s.badge.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-22f, -22f), new Vector2(6f, 6f));
                s.mark = UiKit.Label(s.badge.transform, "!", 20, UiKit.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
                s.fist = Picture(s.badge.transform, Pictures.Fist, Color.white);
                s.fist.rectTransform.Fill(5f);
                s.hearts = Hearts(root, top, 0f, -92f, 19f, 21f);
                s.button.gameObject.SetActive(false);
            }
            PlaceSigns(1);

            var box = UiKit.Box(root, "Tribe card", UiKit.Panel, UiKit.Round);
            card = box.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-396f, -628f), new Vector2(-16f, -130f));
            var rim = cardRim = UiKit.Box(card, "rim", UiKit.Accent, UiKit.Circle);
            rim.type = Image.Type.Simple;
            Put(rim, 14f, 14f, 92f, 92f);
            cardFace = Round(rim.transform, 4f);
            title = UiKit.Label(card, "", 25, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(title, 118f, 12f, 210f, 34f);
            about = UiKit.Label(card, "", 15, UiKit.Muted, TextAnchor.UpperLeft);
            Put(about, 118f, 46f, 250f, 24f);
            cardHearts = Hearts(card, Vector2.up, 118f, -74f, 30f, 35f);
            closeButton = Press(card, "Close", 20, Close);
            closeButton.GetComponentInChildren<Text>().text = "X";
            Put(closeButton, 332f, 12f, 36f, 36f);
            ask = UiKit.Label(card, "", 18, UiKit.Ink, TextAnchor.UpperLeft);
            Put(ask, 18f, 120f, 346f, 72f);
            askButton = Press(card, "Do it", 20, DoIt);
            Put(askButton, 18f, 200f, 344f, 48f);
            askButton.image.color = UiKit.Accent;
            askButton.GetComponentInChildren<Text>().color = UiKit.AccentInk;
            answer = UiKit.Label(card, "", 15, UiKit.Accent, TextAnchor.MiddleLeft);
            Put(answer, 18f, 250f, 346f, 24f);
            likes = UiKit.Label(card, "", 16, UiKit.Ink, TextAnchor.UpperLeft);
            likes.supportRichText = true;
            Put(likes, 18f, 280f, 346f, 104f);
            giftButton = Press(card, "Gift", 18, GiveGift);
            Put(giftButton, 18f, 392f, 344f, 42f);
            attackButton = Press(card, "Attack", 18, Attack);
            attackButton.image.color = Red;
            Put(attackButton, 18f, 442f, 344f, 42f);
            card.gameObject.SetActive(false);
        }

        static readonly Color Red = new Color(0.62f, 0.17f, 0.16f);

        /// Everyone picked goes and attacks them (or your guards and hunters).
        void Attack()
        {
            var t = Open;
            if (t == null || !t.CanBeAttacked) return;
            if (!t.Angry && !sure) { sure = true; Refresh(); return; }
            int went = game.fights.Attack(t);
            if (went == 0) { answer.text = "Pick some of your members first, then press Attack."; sure = false; Refresh(); return; }
            game.hud.Toast(went + (went == 1 ? " goes" : " go") + " to fight the " + t.Name + ". Click the ground to call them back.", 6f);
            Close();
        }

        List<StrangerTribe> Tribes => game.strangers.tribes;

        /// A sign was clicked: the view flies there, and the card opens if they have settled.
        void Fly(int i)
        {
            if (i >= Tribes.Count || Tribes[i].Standing == Standing.AtSea) { game.hud.Toast("Nobody has come from over the sea yet. Watch out for sails!", 3f); return; }
            var t = Tribes[i];
            if (t.Standing == Standing.Left) { game.hud.Toast("The " + t.Name + " have left the island.", 3f); return; }
            if (t.Standing == Standing.JoinedYou) { game.hud.Toast("The " + t.Name + " joined your tribe.", 3f); return; }
            if (t.Standing == Standing.Sailing) game.view.LookAt(t.landing, 60f);
            else game.view.LookAt(t.at, TribeCamera.VillageDistance);
            if (t.Here) Show(t);
        }

        void Show(int i) { if (i < Tribes.Count) Show(Tribes[i]); }

        public void Show(StrangerTribe t)
        {
            if (!t.Here) { game.hud.Toast("They are still settling in. Come back in a moment.", 3f); return; }
            Open = t;
            sure = false;
            answer.text = "";
            card.gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            Open = null;
            card.gameObject.SetActive(false);
        }

        void DoIt()
        {
            var t = Open;
            if (t == null) return;
            if (t.Full)
            {
                string no = game.strangers.NoFeast(t);
                if (no == null && game.strangers.Invite(t))
                {
                    game.view.LookAt(t.at, TribeCamera.VillageDistance);
                    Close();
                    return;
                }
                answer.text = no ?? "";
            }
            else if (t.favour.Ask == Ask.Bring) answer.text = game.strangers.Send(t, false, out string why) ? "" : why;
            else if (t.favour.Ask == Ask.Help) answer.text = game.strangers.SendHelp(t) ? "They are on their way." : "Nobody is free to go, or can get there.";
            Refresh();
        }

        void GiveGift()
        {
            if (Open == null) return;
            answer.text = game.strangers.Send(Open, true, out string why) ? "" : why;
            Refresh();
        }

        /// How each kind of tribe begins what it says.
        static string Hello(TribeMood m) => m switch { TribeMood.Cheerful => "Hello, hello! ", TribeMood.Proud => "We need no help. But... ", TribeMood.Dreamy => "Mmm... the sea is so big. ", _ => "Hmpf. You again. " };

        void Refresh()
        {
            var t = Open;
            if (!t.Here) { Close(); return; }
            var f = t.favour;
            var all = game.strangers;
            cardFace.sprite = t.face;
            title.text = "The " + t.Name;
            title.color = Color.Lerp(t.Colour, Color.white, 0.5f);
            cardRim.color = t.Colour;
            title.fontSize = t.Name.Length > 12 ? 19 : 25;
            var diet = t.village.Chief.stats.diet;
            bool pays = t.Standing == Standing.PaysYou, friend = t.Standing == Standing.Friend, feast = t.feast != 0, war = t.Angry || t.Raiding;
            about.text = t.entry.Mood + ". " + t.village.members.Count + " live here. " + (diet == Spork.Cell.Diet.Herbivore ? "Plant eaters." : diet == Spork.Cell.Diet.Carnivore ? "Meat eaters." : "They eat anything.");
            for (int i = 0; i < cardHearts.Length; i++) cardHearts[i].color = i < t.hearts ? Full : Empty;
            bool going = all.Carrying(t, false), leading = all.Leader(t) != null;
            ask.text = pays ? "You beat them, and they stayed. They bring you " + Strangers.Pays + " of something every " + Strangers.PayEvery / 60f + " minutes, and never raid you."
                : friend ? "You are friends for good! They never raid you, and bring you " + Strangers.FriendGives + " of something every " + Strangers.PayEvery / 60f + " minutes."
                : t.feast == (int)FeastPart.Trap ? "They came to your feast to betray you!"
                : feast ? t.feast == (int)FeastPart.Coming ? "They are on their way to your feast." : "They are at your feast."
                : t.Raiding ? "Some of them are on their way to rob your store!"
                : t.Angry ? "They are angry, and fight anybody of yours who comes near. Leave them alone for " + Mathf.CeilToInt(t.angry / 60f) + (t.angry > 60f ? " minutes" : " minute") + " and they will calm down."
                : t.Full ? "They love your tribe! Ask them to a feast, and you are friends for good. But look at them closely on their way: not every guest means well."
                : f.Ask switch
                {
                    Ask.Bring => going ? "Somebody is bringing them " + f.much + " " + Strangers.Name(f.Good) + "." : Hello(t.entry.Mood) + "Could you spare " + f.much + " " + Strangers.Name(f.Good) + "?",
                    Ask.Lost => leading ? "You found the one that was lost! It is on its way home." : Hello(t.entry.Mood) + "One of us is lost " + all.Where(t) + ". Pick somebody, then click the one with the ?.",
                    Ask.Help => Hello(t.entry.Mood) + "Could you help us build a hut? It is " + Mathf.FloorToInt(f.progress * 100f) + "% done.",
                    _ => "They don't need anything just now.",
                };
            bool invite = t.Full && !war && !feast && t.Standing == Standing.Stranger;
            askButton.gameObject.SetActive(invite || !t.Full && !going && !war && !pays && (f.Ask == Ask.Bring || f.Ask == Ask.Help));
            if (invite) askButton.GetComponentInChildren<Text>().text = "Invite them to a feast: " + Strangers.FeastFood + " food";
            else if (f.Ask != Ask.None) askButton.GetComponentInChildren<Text>().text = f.Ask == Ask.Bring ? "Bring " + f.much + " " + Strangers.Name(f.Good) + " (have " + game.home.Count(f.Good) + ")" : "Send " + Strangers.Helpers + " to help";
            likes.text = "<b>What they like</b>\n" + string.Join("\n", Ideas.Liked(t.entry.likes).Select(i => t.liked.Contains(i) ? Ideas.Name((Idea)i) + ": you have it!" : "An idea: <i>" + Ideas.Of((Idea)i).hint + "</i>"));
            bool gifts = game.home.Knows(Idea.Gifts);
            giftButton.gameObject.SetActive(!t.gifted && !t.Full && !war && !pays);
            attackButton.gameObject.SetActive(t.CanBeAttacked);
            attackButton.GetComponentInChildren<Text>().text = t.Angry ? "Attack them" : sure ? (t.hearts > 0 ? "Really? You lose all their hearts!" : "Really? Press again to attack") : "Attack";
            giftButton.interactable = gifts && !all.Carrying(t, true);
            giftButton.GetComponentInChildren<Text>().text = !gifts ? "A gift? Nobody has thought of that yet" : all.Carrying(t, true) ? "A gift is on its way" : "Send a gift: " + Strangers.GiftShells + " shells (have " + game.home.Count(Good.Shell) + ")";
        }

        float nextLook;

        public void Step(float dt, Camera cam)
        {
            clock += dt;
            StepFeast(cam);
            if (Open != null && clock >= nextLook) { nextLook = clock + 0.2f; Refresh(); }
            PlaceSigns(Mathf.Max(1, Tribes.Count(o => o.Standing != Standing.AtSea)));
            for (int i = 0; i < signs.Length; i++)
            {
                var s = signs[i];
                var t = i < Tribes.Count ? Tribes[i] : null;
                bool here = t != null && t.Standing != Standing.AtSea;
                if (s.button.gameObject.activeSelf != here) s.button.gameObject.SetActive(here);
                bool known = t != null && (t.village != null || t.Settled);
                s.face.sprite = known ? t.face : null;
                s.face.enabled = known;
                s.empty.text = known ? "" : "?";
                s.empty.color = UiKit.Muted;
                bool wants = known && t.Here && !t.Angry && !t.Raiding && t.favour.Ask != Ask.None;
                // A fist: you beat them. (Those who left are only a shadow.)
                bool beaten = known && t.Settled && t.Standing != Standing.Friend, gone = known && t.Standing == Standing.Left;
                bool friend = known && t.Standing == Standing.Friend, ready = known && t.Full && t.Standing == Standing.Stranger;
                s.badge.gameObject.SetActive(wants || beaten || friend || ready);
                s.badge.color = beaten ? Red : friend ? Full : UiKit.Accent;
                s.fist.gameObject.SetActive(beaten || friend);
                s.fist.sprite = friend ? Pictures.Heart : Pictures.Fist;
                s.mark.enabled = !beaten && !friend;
                s.face.color = gone ? new Color(0.35f, 0.4f, 0.42f) : Color.white;
                // While they are on their way the sign glows.
                s.ring.color = known && (t.Angry || t.Raiding) ? Color.Lerp(Red, new Color(1f, 0.4f, 0.3f), 0.5f + 0.5f * Mathf.Sin(clock * 6f)) : beaten ? (gone ? UiKit.ButtonBg : t.Colour) : !known ? new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 0.6f) : t.Here ? t.Colour : Color.Lerp(UiKit.ButtonBg, t.Colour, 0.5f + 0.5f * Mathf.Sin(clock * 5f));
                for (int k = 0; k < s.hearts.Length; k++)
                {
                    s.hearts[k].gameObject.SetActive(known && t.Here && !beaten);
                    s.hearts[k].color = known && k < t.hearts ? Full : Empty;
                }
                bool lost = wants && t.favour.Ask == Ask.Lost;
                Over(s.wish.transform, wants ? t.at + Vector3.up * 5.2f : (Vector3?)null, cam, 30f);
                if (wants) s.wishPicture.sprite = t.favour.Ask == Ask.Bring ? Pictures.Of(t.favour.Good) : t.favour.Ask == Ask.Help ? Pictures.Hut : Pictures.Lost;
                Over(s.lost.transform, lost ? t.Lost.Position + Vector3.up * (t.Lost.Height + 0.6f) : (Vector3?)null, cam, 22f);
            }
        }

        /// Puts a round picture over a place on the island, or away.
        static void Over(Transform what, Vector3? at, Camera cam, float r)
        {
            var p = at.HasValue ? cam.WorldToViewportPoint(at.Value) : Vector3.back;
            bool on = p.z > 0f && p.x > -0.1f && p.x < 1.1f && p.y > -0.1f && p.y < 1.1f;
            if (what.gameObject.activeSelf != on) what.gameObject.SetActive(on);
            if (on) ((RectTransform)what).Place(p, p, new Vector2(-r, 0f), new Vector2(r, r * 2f));
        }
    }
}
