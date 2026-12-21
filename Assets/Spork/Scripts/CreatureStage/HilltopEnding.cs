using Spork.Cell;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.CreatureStage
{
    /// The end of the creature stage, when the brain bar is full. After a quick fade, the creature stands on the hilltop
    /// looking out over the island with its pack round it, while the camera rises and circles slowly. Then the screen
    /// fades and a card says the tribe stage comes next, with a Main Menu button.
    public class HilltopEnding : MonoBehaviour
    {
        public enum Phase { None, FadeIn, Scene, FadeOut, Card }

        public const float FirstFade = 0.8f, SceneTime = 6f, LastFade = 1.4f;
        /// The camera circles this far round (degrees) while rising from CamLow to CamHigh, this far out.
        public const float CamTurn = 70f, CamLow = 2.5f, CamHigh = 9f, CamFar = 10f;
        /// Pack friends stand this far from the creature.
        public const float PackRing = 3.2f;
        public const string CardText = "Your creature is getting clever.\nThe tribe stage comes next.";

        public Phase phase;
        public float clock;
        public Canvas card;
        public Image fade;
        public Text cardText;
        public Button menuButton;
        public Vector3 top;
        CreatureStageGame game;
        float yaw;

        public bool Active => phase != Phase.None;
        public bool CardShowing => card != null && card.enabled && cardText.transform.parent.gameObject.activeSelf;

        public void Init(CreatureStageGame g)
        {
            game = g;
            BuildCard();
        }

        /// The highest point of the island.
        public Vector3 Hilltop()
        {
            foreach (var (name, at, _) in game.island.places)
                if (name == "the hilltop") return new Vector3(at.x, Island.Height(at.x, at.z), at.z);
            return CreatureStageGame.NestFront;
        }

        public void Begin()
        {
            if (Active) return;
            game.mode = CreatureStageGame.Mode.Ending;
            if (game.social.Active) game.EndSocial();
            game.mating.Cancel();
            game.hud.SetHint(null);
            game.hud.Show(false);
            game.cam.follow = false;
            game.player.velocity = Vector3.zero;
            game.player.move = Vector2.zero;
            card.enabled = true;
            phase = Phase.FadeIn;
            clock = 0f;
        }

        /// On the hilltop: looking out (away from the island's middle), with the pack in a half ring behind.
        void StandOnTop()
        {
            top = Hilltop();
            var outward = new Vector3(top.x, 0f, top.z);
            if (outward.sqrMagnitude < 1f) outward = Vector3.forward;
            outward.Normalize();
            yaw = Quaternion.LookRotation(outward).eulerAngles.y;
            var p = game.player;
            p.transform.SetPositionAndRotation(top, Quaternion.Euler(0f, yaw, 0f));
            p.velocity = Vector3.zero;
            int n = game.wild.pack.Count;
            for (int i = 0; i < n; i++)
            {
                var w = game.wild.pack[i];
                float a = yaw + 180f + (n == 1 ? 0f : Mathf.Lerp(-70f, 70f, i / (float)(n - 1)));
                var at = top + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (PackRing + w.Radius);
                at.y = Island.Height(at.x, at.z);
                w.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                w.velocity = Vector3.zero;
                w.gameObject.SetActive(true);
            }
        }

        public void Step(float dt)
        {
            if (phase == Phase.None) return;
            clock += dt;
            switch (phase)
            {
                case Phase.FadeIn:
                    SetFade(clock < FirstFade * 0.5f ? clock / (FirstFade * 0.5f) : 1f - (clock - FirstFade * 0.5f) / (FirstFade * 0.5f));
                    if (clock >= FirstFade * 0.5f && top == Vector3.zero) StandOnTop();
                    if (clock >= FirstFade) { phase = Phase.Scene; clock = 0f; SetFade(0f); }
                    break;
                case Phase.Scene:
                    if (clock >= SceneTime) { phase = Phase.FadeOut; clock = 0f; }
                    break;
                case Phase.FadeOut:
                    SetFade(clock / LastFade);
                    if (clock >= LastFade) ShowCard();
                    break;
            }
            if (phase == Phase.FadeIn && top == Vector3.zero) return;
            Animate(dt);
        }

        void Animate(float dt)
        {
            var p = game.player;
            p.body.walk = 0f;
            p.body.Tick(dt, 0f);
            p.body.Animate(clock);
            foreach (var w in game.wild.pack)
            {
                w.body.walk = 0f;
                w.body.Tick(dt, 0f);
                w.body.Animate(clock + w.seed);
            }
            var c = game.cam.Cam;
            if (c == null) return;
            float k = phase == Phase.Scene ? Mathf.Clamp01(clock / SceneTime) : phase == Phase.FadeIn ? 0f : 1f;
            k = k * k * (3f - 2f * k);
            // From in front of the creature, swinging round to the side as it rises.
            float a = yaw + 180f + 160f - CamTurn * k;
            var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            c.transform.position = top + dir * Mathf.Lerp(CamFar * 0.6f, CamFar, k) * p.size + Vector3.up * Mathf.Lerp(CamLow, CamHigh, k);
            c.transform.LookAt(top + Vector3.up * (1.2f * p.size));
        }

        void SetFade(float a) => fade.color = new Color(0.04f, 0.06f, 0.1f, Mathf.Clamp01(a));

        void ShowCard()
        {
            phase = Phase.Card;
            clock = 0f;
            SetFade(1f);
            cardText.transform.parent.gameObject.SetActive(true);
            Spork.Menu.MainMenu.FreeMouse();
        }

        void BuildCard()
        {
            var host = new GameObject("Ending card");
            host.transform.SetParent(transform, false);
            card = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(card.transform, "Fade", new Color(0.04f, 0.06f, 0.1f, 0f), null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            var box = UiKit.Box(card.transform, "Card", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330f, -130f), new Vector2(330f, 130f));
            cardText = UiKit.Label(box, CardText, 30, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            cardText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(24f, 80f), new Vector2(-24f, -20f));
            menuButton = UiKit.Btn(box, "Main menu", "Main Menu", 22, UiKit.Accent, UiKit.AccentInk,
                () => Spork.Menu.MainMenu.Load(Spork.Menu.MainMenu.SceneName));
            menuButton.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f, 22f), new Vector2(110f, 74f));
            box.gameObject.SetActive(false);
            card.enabled = false;
        }

        /// Ends the scene early and puts everything back (for the checks).
        public void Stop()
        {
            phase = Phase.None;
            top = Vector3.zero;
            SetFade(0f);
            cardText.transform.parent.gameObject.SetActive(false);
            card.enabled = false;
            if (game != null) { game.hud.Show(true); game.cam.follow = true; game.mode = CreatureStageGame.Mode.Walking; }
        }
    }
}
