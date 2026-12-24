using Spork.CreatureStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The creature stage's screen: the brain bar of 5 segments along the top (each fills with XP, shown as a fill inside
    /// the segment, with the XP count beside it) with the goal under it, DNA at the top right, news in small words at the left, health and hunger at the bottom left, stamina at the
    /// bottom middle while sprinting, a hint line saying what left click or E does here, messages, and the hurt flash.
    public class LandHud : MonoBehaviour
    {
        public const int Segments = Brain.Segments;
        public static readonly Color BrainPink = FishHud.BrainPink;

        Canvas canvas;
        public readonly Image[] brainFill = new Image[Segments];
        readonly RectTransform[] brainRt = new RectTransform[Segments];
        readonly float[] pulse = new float[Segments];
        public Text xpText, dnaText, popText, hintText, goalText, wayText;
        /// What just happened, in small words at the left.
        public EventList events;
        public Image hintBox;
        Image hurt, fade;
        RectTransform healthFill, hungerFill, staminaFill, popRt;
        Image hungerFillImage;
        /// The belly's colour, and its colour when it is low.
        public static readonly Color HungerColor = new Color(0.98f, 0.66f, 0.25f), HungryColor = new Color(0.92f, 0.36f, 0.16f);
        Image staminaFillImage;
        public CanvasGroup staminaGroup;
        float hurtNow, popTime = -1f, staminaShownUntil = -1f, clock;
        public float health = 1f, hunger = 1f, stamina = 1f;
        public int xp;

        public Canvas Canvas => canvas;

        // Damage numbers: they pop up over what was hit, rise and fade.
        class Number { public Text text; public Vector3 at; public float age = 9f; }
        readonly System.Collections.Generic.List<Number> numbers = new System.Collections.Generic.List<Number>();
        public const float NumberTime = 0.9f, NumberRise = 1.3f;
        /// How many damage numbers are showing (for the checks).
        public int NumbersShowing => numbers.FindAll(n => n.age < NumberTime).Count;

        /// Shows how hard a hit was over the creature that took it.
        public void Damage(Vector3 at, float amount, Camera cam)
        {
            var n = numbers.Find(x => x.age >= NumberTime);
            if (n == null)
            {
                n = new Number { text = UiKit.Label(canvas.transform, "", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold) };
                n.text.raycastTarget = false;
                n.text.gameObject.AddComponent<Outline>().effectColor = new Color(0.35f, 0f, 0.02f, 0.9f);
                n.text.rectTransform.anchorMin = n.text.rectTransform.anchorMax = Vector2.zero;
                n.text.rectTransform.sizeDelta = new Vector2(140f, 44f);
                numbers.Add(n);
            }
            n.at = at;
            n.age = 0f;
            n.text.text = Mathf.Max(1, Mathf.RoundToInt(amount * 10f)).ToString();
            StepDamage(0f, cam);
        }

        public void StepDamage(float dt, Camera cam)
        {
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            foreach (var n in numbers)
            {
                n.age += dt;
                var sp = cam != null ? cam.WorldToScreenPoint(n.at + Vector3.up * NumberRise * n.age) : Vector3.back;
                bool on = n.age < NumberTime && sp.z > 0f;
                if (n.text.gameObject.activeSelf != on) n.text.gameObject.SetActive(on);
                if (!on) continue;
                float k = n.age / NumberTime;
                n.text.rectTransform.anchoredPosition = new Vector2(sp.x, sp.y) / scale;
                n.text.rectTransform.localScale = Vector3.one * (1f + 0.6f * Mathf.Max(0f, 1f - k * 5f));
                n.text.color = new Color(1f, 0.93f, 0.75f, Mathf.Clamp01((1f - k) * 2f));
            }
        }

        public void Build()
        {
            canvas = UiKit.MakeCanvas(gameObject, 10);
            var root = canvas.transform;

            // Top: brain-shaped segments in a row, and the goal under them.
            const float step = 74f, size = 58f, from = 128f, high = 126f;
            float width = from * 2f + Segments * step - (step - size);
            var top = UiKit.Box(root, "Top bar", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-width * 0.5f, -12f - high), new Vector2(width * 0.5f, -12f));
            UiKit.Label(top, "Brain", 17, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -36f), new Vector2(from - 8f, -10f));
            var brain = FishHud.BrainSprite();
            for (int i = 0; i < Segments; i++)
            {
                float x0 = from + i * step;
                var empty = UiKit.Box(top, "brain " + (i + 1), UiKit.Well, brain);
                brainRt[i] = empty.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, -10f - size * 0.8f), new Vector2(x0 + size, -10f));
                var fill = UiKit.Box(empty.transform, "fill", BrainPink, brain);
                fill.rectTransform.Fill(3f);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillAmount = 0f;
                brainFill[i] = fill;
            }
            dnaText = UiKit.Label(top, "DNA 0", 22, UiKit.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            dnaText.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-from + 4f, -36f), new Vector2(-20f, -10f));
            packText = UiKit.Label(top, "", 16, UiKit.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            packText.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-from + 4f, -60f), new Vector2(-20f, -36f));
            xpText = UiKit.Label(top, "", 16, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            xpText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -60f), new Vector2(from - 2f, -36f));
            goalText = UiKit.Label(top, "", 20, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            goalText.rectTransform.Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 32f), new Vector2(-14f, 62f));
            goalText.resizeTextForBestFit = true;
            goalText.resizeTextMinSize = 14;
            goalText.resizeTextMaxSize = 20;
            wayText = UiKit.Label(top, "", 16, UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            wayText.rectTransform.Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 8f), new Vector2(-14f, 32f));

            healthFill = Meter(root, "Health", 16f, new Color(0.93f, 0.3f, 0.32f));
            hungerFill = Meter(root, "Hunger", 108f, HungerColor);
            hungerFillImage = hungerFill.GetComponent<Image>();
            staminaFill = StaminaBar(root, out staminaFillImage);
            staminaGroup.alpha = 0f;

            // What left click (or E) does right here: shake the tree, eat berries, ...
            hintBox = UiKit.Box(root, "Hint", UiKit.Panel, UiKit.Round);
            hintBox.raycastTarget = false;
            hintBox.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-220f, 100f), new Vector2(220f, 146f));
            hintText = UiKit.Label(hintBox.transform, "", 18, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            hintText.rectTransform.Fill(6f);
            hintBox.gameObject.SetActive(false);

            popText = UiKit.Label(root, "", 22, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            popText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            popRt = popText.rectTransform;
            popRt.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-240f, -200f), new Vector2(240f, -164f));

            events = new EventList(root);

            // The creature being fought: its name and a health bar, under the brain bar.
            targetBox = UiKit.Box(root, "Target", UiKit.Panel, UiKit.Round);
            targetBox.raycastTarget = false;
            targetBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-200f, -262f), new Vector2(200f, -212f));
            targetText = UiKit.Label(targetBox.transform, "", 16, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            targetText.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(8f, -24f), new Vector2(-8f, -3f));
            var twell = UiKit.Box(targetBox.transform, "meter", UiKit.Well, UiKit.Round).rectTransform
                .Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 7f), new Vector2(-14f, 21f));
            targetFill = UiKit.Box(twell, "fill", new Color(0.93f, 0.3f, 0.32f), UiKit.Round).rectTransform;
            targetBox.gameObject.SetActive(false);

            // Making friends: the creature's name, the friendship bar, and the move it's doing with a closing ring.
            friendBox = UiKit.Box(root, "Friendship", UiKit.Panel, UiKit.Round);
            friendBox.raycastTarget = false;
            friendBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-230f, -344f), new Vector2(230f, -212f));
            friendName = UiKit.Label(friendBox.transform, "", 16, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            friendName.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(8f, -26f), new Vector2(-8f, -4f));
            var fwell = UiKit.Box(friendBox.transform, "meter", UiKit.Well, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -48f), new Vector2(-16f, -30f));
            friendFill = UiKit.Box(fwell, "fill", FriendPink, UiKit.Round).rectTransform;
            ring = UiKit.Box(friendBox.transform, "ring", UiKit.Accent, UiKit.Round);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(92f, 78f));
            askText = UiKit.Label(friendBox.transform, "", 24, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            askText.rectTransform.Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(108f, 10f), new Vector2(-12f, 78f));
            friendBox.gameObject.SetActive(false);

            hurt = UiKit.Box(root, "Hurt", new Color(0.9f, 0.05f, 0.08f, 0f));
            hurt.rectTransform.Fill();
            hurt.raycastTarget = false;
            fade = UiKit.Box(root, "Fade", new Color(0f, 0f, 0f, 0f));
            fade.rectTransform.Fill();
            fade.raycastTarget = false;
            SetHealth(1f);
            SetHunger(1f, false);
            SetStamina(1f, false);
        }

        static RectTransform Meter(Transform root, string name, float x, Color color)
        {
            var box = UiKit.Box(root, name, UiKit.Panel, UiKit.Round).rectTransform
                .Place(Vector2.zero, Vector2.zero, new Vector2(x, 16f), new Vector2(x + 84f, 300f));
            UiKit.Label(box, name, 15, UiKit.Muted, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -34f), new Vector2(0f, -10f));
            var well = UiKit.Box(box, "meter", UiKit.Well, UiKit.Round).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(18f, 16f), new Vector2(-18f, -42f));
            return UiKit.Box(well, "fill", color, UiKit.Round).rectTransform;
        }

        RectTransform StaminaBar(Transform root, out Image fillImage)
        {
            var box = UiKit.Box(root, "Stamina", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-200f, 24f), new Vector2(200f, 86f));
            staminaGroup = box.gameObject.AddComponent<CanvasGroup>();
            staminaGroup.blocksRaycasts = false;
            UiKit.Label(box, "Stamina", 15, UiKit.Muted, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -26f), new Vector2(0f, -4f));
            var well = UiKit.Box(box, "meter", UiKit.Well, UiKit.Round).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(14f, 10f), new Vector2(-14f, -28f));
            fillImage = UiKit.Box(well, "fill", FishHud.StaminaColor, UiKit.Round);
            return fillImage.rectTransform;
        }

        public void SetHealth(float frac)
        {
            health = Mathf.Clamp01(frac);
            healthFill.gameObject.SetActive(health > 0.005f);
            healthFill.Place(Vector2.zero, new Vector2(1f, health), new Vector2(4f, 4f), new Vector2(-4f, -4f));
        }

        /// How full the belly is; hungry: low enough that the stomach growls (the bar turns red and throbs).
        public void SetHunger(float frac, bool hungry)
        {
            hunger = Mathf.Clamp01(frac);
            hungerFill.gameObject.SetActive(hunger > 0.005f);
            hungerFill.Place(Vector2.zero, new Vector2(1f, hunger), new Vector2(4f, 4f), new Vector2(-4f, -4f));
            hungerFillImage.color = hungry ? Color.Lerp(HungryColor, HungerColor, 0.25f + 0.25f * Mathf.Sin(clock * 5f)) : HungerColor;
        }

        public void SetStamina(float frac, bool tired)
        {
            stamina = Mathf.Clamp01(frac);
            staminaFill.gameObject.SetActive(stamina > 0.005f);
            staminaFill.Place(Vector2.zero, new Vector2(stamina, 1f), new Vector2(4f, 4f), new Vector2(-4f, -4f));
            staminaFillImage.color = tired ? FishHud.TiredColor : FishHud.StaminaColor;
        }

        public void StepStamina(bool sprinting, float dt)
        {
            if (sprinting) staminaShownUntil = clock + FishHud.StaminaLinger;
            float want = clock < staminaShownUntil ? 1f : 0f;
            staminaGroup.alpha = Mathf.MoveTowards(staminaGroup.alpha, want, dt / FishHud.StaminaFade);
        }

        public bool StaminaShowing => staminaGroup.alpha > 0.01f;

        /// The brain bar: whole segments full, the next one part full with the XP toward it. A segment that has just
        /// filled pulses.
        public void SetXp(int total)
        {
            xp = total;
            for (int i = 0; i < Segments; i++)
            {
                float f = Brain.SegmentFill(total, i);
                if (f >= 1f && brainFill[i].fillAmount < 1f) pulse[i] = 1f;
                brainFill[i].fillAmount = f;
            }
            xpText.text = Brain.LevelOf(total) >= Segments ? "Your brain is full!" : $"XP  {Brain.IntoSegment(total)} / {Brain.PerSegment}";
        }

        public void SetDna(int dna) => dnaText.text = "DNA  " + dna;

        Text packText;
        public void SetPack(int n) => packText.text = n > 0 ? "Pack  " + n + "/" + Wildlife.MaxPack : "";
        public string PackLabel => packText.text;

        public void SetHint(string text)
        {
            bool on = !string.IsNullOrEmpty(text);
            hintBox.gameObject.SetActive(on);
            if (on) hintText.text = text;
        }

        public string Hint => hintBox.gameObject.activeSelf ? hintText.text : "";

        public void Hurt() => hurtNow = 0.35f;

        Image friendBox, ring;
        Text friendName, askText;
        RectTransform friendFill;
        public static readonly Color FriendPink = new Color(1f, 0.5f, 0.72f);
        /// For the checks: the friendship shown, and the move asked for.
        public float FriendBar { get; private set; }
        public string Asking => friendBox.gameObject.activeSelf ? askText.text : "";
        public bool FriendShowing => friendBox.gameObject.activeSelf;

        /// Shows making friends with a creature (name, bar 0..1, the move it's doing and how much of its ring is left), or
        /// hides it with a null name.
        public void SetFriend(string name, float bar, string move, int key, float ringLeft)
        {
            bool on = !string.IsNullOrEmpty(name);
            friendBox.gameObject.SetActive(on);
            if (!on) return;
            friendName.text = "Making friends with the " + name;
            FriendBar = Mathf.Clamp01(bar);
            friendFill.anchorMin = Vector2.zero;
            friendFill.anchorMax = new Vector2(FriendBar, 1f);
            friendFill.offsetMin = friendFill.offsetMax = Vector2.zero;
            bool asking = !string.IsNullOrEmpty(move);
            ring.gameObject.SetActive(asking);
            ring.fillAmount = ringLeft;
            askText.text = asking ? move + "!   Press " + key : "Watch...";
        }

        Image targetBox;
        Text targetText;
        RectTransform targetFill;
        /// The health shown in the target bar (for the checks), and its label.
        public float TargetHealth { get; private set; }
        public string TargetName => targetBox.gameObject.activeSelf ? targetText.text : "";

        /// Shows the creature being fought (name, health 0..1), or hides the bar with null.
        public void SetTarget(string name, float frac)
        {
            bool on = !string.IsNullOrEmpty(name);
            targetBox.gameObject.SetActive(on);
            if (!on) return;
            targetText.text = name;
            TargetHealth = Mathf.Clamp01(frac);
            targetFill.anchorMin = Vector2.zero;
            targetFill.anchorMax = new Vector2(TargetHealth, 1f);
            targetFill.offsetMin = targetFill.offsetMax = Vector2.zero;
        }

        /// Something to tell, in small words at the left. bad: it is something to look out for.
        public void Toast(string text, float secs = 4f, bool bad = false) => events.Add(text, secs, bad);

        public string LastToast => events.Last;
        public bool ToastShowing => events.Showing > 0;

        static readonly Color Watch = new Color(1f, 0.55f, 0.42f), Well = new Color(0.55f, 0.95f, 0.6f);

        /// The one thing to do now, and where it is in words. danger: look out; done: it was just done.
        public void SetGoal(string text, string way, bool danger, bool done)
        {
            if (goalText.text != text) goalText.text = text;
            if (wayText.text != way) wayText.text = way;
            goalText.color = danger ? Watch : UiKit.Accent;
            wayText.color = done ? Well : UiKit.Muted;
        }

        public void Pop(string text)
        {
            popText.text = text;
            popTime = 0f;
        }

        public void SetFade(Color c, float alpha) => fade.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        public void Show(bool on) => canvas.enabled = on;

        /// Moves the messages, the pop-up, the hurt flash and the pulses on (the game calls this every step).
        public void Step(float dt)
        {
            clock += dt;
            events.Step(dt, -16f);
            if (popTime >= 0f)
            {
                popTime += dt;
                float k = popTime / 1.2f;
                popRt.anchoredPosition = new Vector2(0f, -182f + k * 26f);
                popText.color = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 1f - k);
                if (k >= 1f) { popTime = -1f; popText.text = ""; }
            }
            hurtNow = Mathf.Max(0f, hurtNow - dt);
            hurt.color = new Color(0.9f, 0.05f, 0.08f, Mathf.Max(hurtNow, UiKit.LowHealthGlow(health, clock)));
            for (int i = 0; i < Segments; i++)
            {
                if (pulse[i] <= 0f) { brainRt[i].localScale = Vector3.one; continue; }
                pulse[i] = Mathf.Max(0f, pulse[i] - dt * 0.6f);
                brainRt[i].localScale = Vector3.one * (1f + Mathf.Sin(pulse[i] * Mathf.PI * 4f) * 0.18f * pulse[i]);
            }
        }
    }
}
