using Spork.FishStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The fish stage's swimming screen: the bar of three brain segments at the top with the current objective under it,
    /// DNA, health and stamina at the bottom left, messages, and a fade.
    public class FishHud : MonoBehaviour
    {
        public const int Segments = 3;
        public static readonly Color BrainPink = new Color(1f, 0.56f, 0.72f);
        public static readonly Color StaminaColor = new Color(0.36f, 0.8f, 1f);
        public static readonly Color TiredColor = new Color(0.55f, 0.62f, 0.68f);

        FishStageGame game;
        Canvas canvas;
        public readonly Image[] brainFill = new Image[Segments];
        readonly RectTransform[] brainRt = new RectTransform[Segments];
        public Text objectiveText, dnaText, toastText, popText;
        Image toastBox, fade, hurt, staminaFillImage;
        RectTransform healthFill, staminaFill, popRt, arrow, pointer, distanceRt, munchFill;
        CanvasGroup pointerGroup;
        Image munchBox;
        public Text distanceText, munchText;
        /// Where the arrow is now (screen pixels), which way it points, and whether it was showing last step.
        Vector2 pointerPos;
        float pointerAngle, pointerClock;
        bool pointerShown;
        float toastUntil, popTime = -1f, hurtNow;
        float[] pulse = new float[Segments];
        public float stamina = 1f, health = 1f;
        public int brainLevel;

        public Canvas Canvas => canvas;

        public void Build(FishStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 10);
            var root = canvas.transform;

            // Blindness: darkness all round the fish, with a soft clear circle on it (under everything else on the screen).
            BuildBlind(root);

            // Top: three brain-shaped segments in a row, the objective under them.
            var top = UiKit.Box(root, "Top bar", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-330f, -128f), new Vector2(330f, -12f));
            UiKit.Label(top, "Brain", 17, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -58f), new Vector2(90f, -10f));
            var brain = BrainSprite();
            for (int i = 0; i < Segments; i++)
            {
                float x0 = 92f + i * 150f;
                var empty = UiKit.Box(top, "brain " + (i + 1), UiKit.Well, brain);
                brainRt[i] = empty.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, -66f), new Vector2(x0 + 72f, -8f));
                var fill = UiKit.Box(empty.transform, "fill", BrainPink, brain);
                fill.rectTransform.Fill(3f);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillAmount = 0f;
                brainFill[i] = fill;
                if (i < Segments - 1)
                    UiKit.Box(top, "link", UiKit.Well, UiKit.Round).rectTransform
                        .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0 + 78f, -40f), new Vector2(x0 + 144f, -34f));
            }
            dnaText = UiKit.Label(top, "DNA 0", 22, UiKit.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            dnaText.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-150f, -60f), new Vector2(-18f, -14f));
            objectiveText = UiKit.Label(top, "", 19, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            objectiveText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 8f), new Vector2(-14f, 48f));

            // Bottom left: health (red). Stamina is a wide bar at the bottom middle that shows only while sprinting.
            healthFill = Meter(root, "Health", 16f, new Color(0.93f, 0.3f, 0.32f), out _);
            staminaFill = StaminaBar(root, out staminaFillImage);
            // Ink (only with an ink sack): fills up after each squirt; Q squirts when it's full.
            inkFill = Meter(root, "Ink (Q)", 112f, InkColor, out inkFillImage);
            inkBox = inkFill.parent.parent.gameObject;
            inkReadyText = UiKit.Label(inkBox.transform, "Press Q", 14, UiKit.Accent, TextAnchor.LowerCenter, FontStyle.Bold);
            inkReadyText.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(-10f, 2f), new Vector2(10f, 26f));
            inkBox.SetActive(false);

            // Top left: Call mate (E). Locked, with a padlock, unless the fish is in its home cave.
            mateButton = UiKit.Btn(root, "Call mate", "Call mate  (E)", 18, UiKit.Panel, UiKit.Ink, () => game.mating.Call());
            mateButton.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -70f), new Vector2(236f, -16f));
            mateLabel = mateButton.GetComponentInChildren<Text>();
            mateLabel.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(48f, 0f), new Vector2(-8f, 0f));
            mateLabel.alignment = TextAnchor.MiddleLeft;
            padlock = UiKit.Box(mateButton.transform, "Padlock", Color.white, PadlockSprite());
            padlock.raycastTarget = false;
            padlock.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, -17f), new Vector2(40f, 17f));
            heart = UiKit.Box(mateButton.transform, "Heart", Color.white, HeartSprite());
            heart.raycastTarget = false;
            heart.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, -15f), new Vector2(40f, 15f));
            mateNote = UiKit.Label(root, "Only available in your cave", 16, new Color(0.92f, 0.95f, 0.97f), TextAnchor.UpperLeft, FontStyle.Bold);
            mateNote.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.75f);
            mateNote.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -98f), new Vector2(300f, -74f));
            mateNote.raycastTarget = false;
            SetMateUnlocked(false);
            SetHealth(1f);
            SetStamina(1f, false);
            staminaGroup.alpha = 0f;

            // The way to the objective's place: an arrow that glides round the screen's edge (or bobs over the place when
            // it's in view), with how far away it is under it.
            pointer = UiKit.Rect("Pointer", root);
            pointer.anchorMin = pointer.anchorMax = Vector2.zero;
            pointer.sizeDelta = new Vector2(80f, 80f);
            pointerGroup = pointer.gameObject.AddComponent<CanvasGroup>();
            pointerGroup.blocksRaycasts = false;
            pointerGroup.alpha = 0f;
            var arrowImg = UiKit.Box(pointer, "Arrow", UiKit.Accent, ArrowSprite());
            arrowImg.raycastTarget = false;
            arrow = arrowImg.rectTransform;
            arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0.5f);
            arrow.sizeDelta = new Vector2(76f, 76f);
            arrow.anchoredPosition = Vector2.zero;
            distanceText = UiKit.Label(pointer, "", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            distanceText.raycastTarget = false;
            distanceText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            distanceRt = distanceText.rectTransform;
            distanceRt.anchorMin = distanceRt.anchorMax = new Vector2(0.5f, 0.5f);
            distanceRt.sizeDelta = new Vector2(90f, 24f);
            pointer.gameObject.SetActive(false);

            // Eating seaweed: hold left click; this bar fills while the fish munches.
            munchBox = UiKit.Box(root, "Munch", UiKit.Panel, UiKit.Round);
            munchBox.raycastTarget = false;
            munchBox.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 150f), new Vector2(150f, 214f));
            munchText = UiKit.Label(munchBox.transform, "Hold left click to eat", 17, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            munchText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, -6f));
            var munchWell = UiKit.Box(munchBox.transform, "meter", UiKit.Well, UiKit.Round).rectTransform
                .Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 10f), new Vector2(-14f, 26f));
            munchFill = UiKit.Box(munchWell, "fill", new Color(0.45f, 0.85f, 0.4f), UiKit.Round).rectTransform;
            munchBox.gameObject.SetActive(false);

            popText = UiKit.Label(root, "", 22, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            popRt = popText.rectTransform;
            popRt.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(200f, -170f), new Vector2(400f, -136f));

            toastBox = UiKit.Box(root, "Message", UiKit.Panel, UiKit.Round);
            toastBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-420f, -216f), new Vector2(420f, -140f));
            toastText = UiKit.Label(toastBox.transform, "", 19, UiKit.Ink, TextAnchor.MiddleCenter);
            toastText.rectTransform.Fill(8f);
            // Long messages shrink to fit the box.
            toastText.resizeTextForBestFit = true;
            toastText.resizeTextMinSize = 13;
            toastText.resizeTextMaxSize = 19;
            toastBox.raycastTarget = false;
            toastBox.gameObject.SetActive(false);

            hurt = UiKit.Box(root, "Hurt", new Color(0.9f, 0.05f, 0.08f, 0f));
            hurt.rectTransform.Fill();
            hurt.raycastTarget = false;
            fade = UiKit.Box(root, "Fade", new Color(0f, 0f, 0f, 0f));
            fade.rectTransform.Fill();
            fade.raycastTarget = false;
        }

        static RectTransform Meter(Transform root, string name, float x, Color color, out Image fillImage)
        {
            var box = UiKit.Box(root, name, UiKit.Panel, UiKit.Round).rectTransform
                .Place(Vector2.zero, Vector2.zero, new Vector2(x, 16f), new Vector2(x + 84f, 400f));
            UiKit.Label(box, name, 15, UiKit.Muted, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -34f), new Vector2(0f, -10f));
            var well = UiKit.Box(box, "meter", UiKit.Well, UiKit.Round).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(18f, 16f), new Vector2(-18f, -42f));
            fillImage = UiKit.Box(well, "fill", color, UiKit.Round);
            return fillImage.rectTransform;
        }

        static void SetTall(RectTransform fill, float frac)
        {
            frac = Mathf.Clamp01(frac);
            fill.gameObject.SetActive(frac > 0.005f);
            fill.Place(Vector2.zero, new Vector2(1f, frac), new Vector2(4f, 4f), new Vector2(-4f, -4f));
            fill.SetAsFirstSibling();
        }

        public static readonly Color InkColor = new Color(0.55f, 0.36f, 0.85f);
        RectTransform inkFill;
        Image inkFillImage;
        GameObject inkBox;
        public Text inkReadyText;
        public Button mateButton;
        Text mateLabel;
        public Text mateNote;
        public Image padlock, heart;
        public bool MateUnlocked { get; private set; }

        /// The ink bar: null hides it (no ink sack); otherwise how full the sack is. "Press Q" shows when it's full.
        public void SetInk(float? charge)
        {
            inkBox.SetActive(charge.HasValue);
            if (!charge.HasValue) return;
            SetTall(inkFill, charge.Value);
            bool full = charge.Value >= 1f;
            inkReadyText.gameObject.SetActive(full);
            inkFillImage.color = full ? InkColor : Color.Lerp(TiredColor, InkColor, 0.4f);
        }

        public bool InkShowing => inkBox.activeSelf;

        /// The Call mate button: locked (padlock, greyed, "Only available in your cave" under it) unless the fish is in
        /// its home cave.
        public void SetMateUnlocked(bool on)
        {
            MateUnlocked = on;
            padlock.gameObject.SetActive(!on);
            heart.gameObject.SetActive(on);
            mateNote.gameObject.SetActive(!on);
            mateButton.interactable = on;
            mateLabel.color = on ? UiKit.Ink : UiKit.Muted;
            mateButton.GetComponent<Image>().color = on ? UiKit.ButtonBg : UiKit.Panel;
        }

        public void SetHealth(float frac)
        {
            health = Mathf.Clamp01(frac);
            SetTall(healthFill, health);
        }

        /// The stamina meter: blue while there's stamina, grey while the fish is tired (ran out and is filling up again).
        public void SetStamina(float frac, bool tired)
        {
            stamina = Mathf.Clamp01(frac);
            staminaFill.gameObject.SetActive(stamina > 0.005f);
            staminaFill.Place(Vector2.zero, new Vector2(stamina, 1f), new Vector2(4f, 4f), new Vector2(-4f, -4f));
            staminaFill.SetAsFirstSibling();
            staminaFillImage.color = tired ? TiredColor : StaminaColor;
        }

        /// The stamina bar's box (it fades in and out as a whole).
        public CanvasGroup staminaGroup;
        /// How long the stamina bar stays after sprinting stops, and how fast it fades (seconds).
        public const float StaminaLinger = 0.8f, StaminaFade = 0.25f;
        float staminaShownUntil = -1f, staminaClock;

        /// Shows the stamina bar while sprinting; it fades away a moment after sprinting stops.
        public void StepStamina(bool sprinting, float dt)
        {
            staminaClock += dt;
            if (sprinting) staminaShownUntil = staminaClock + StaminaLinger;
            float want = staminaClock < staminaShownUntil ? 1f : 0f;
            staminaGroup.alpha = Mathf.MoveTowards(staminaGroup.alpha, want, dt / StaminaFade);
        }

        public bool StaminaShowing => staminaGroup.alpha > 0.01f;

        /// The stamina bar: wide and low, at the bottom middle of the screen, with "Stamina" over it.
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
            fillImage = UiKit.Box(well, "fill", StaminaColor, UiKit.Round);
            return fillImage.rectTransform;
        }

        /// Fills the first `level` brain segments (the next one pulses as it fills).
        public void SetBrain(int level)
        {
            for (int i = 0; i < Segments; i++)
            {
                if (i < level && brainFill[i].fillAmount < 1f) pulse[i] = 1f;
                brainFill[i].fillAmount = i < level ? 1f : 0f;
            }
            brainLevel = level;
        }

        public void SetObjective(string text) => objectiveText.text = text;
        public void SetDna(int dna) => dnaText.text = "DNA  " + dna;

        /// How quickly the arrow glides to where it should be, how far it bobs over a place in view, and how close the
        /// fish must be before the arrow goes away (it's there already).
        public const float PointerGlide = 9f, PointerBob = 9f, PointerHideWithin = 3f;
        /// How far from the middle of the screen the arrow circles when the place is out of view (canvas pixels).
        public const float RingWidth = 330f, RingHeight = 220f;

        /// Where the arrow should be and which way it should point, in screen pixels: over the place, pointing down, when
        /// it's in view; otherwise on an oval round the middle of the screen, pointing toward it.
        public Vector2 PointerGoal(Vector3 place, Camera cam, out float angle, out bool onScreen)
        {
            var sp = cam.WorldToScreenPoint(place);
            var size = new Vector2(cam.pixelWidth, cam.pixelHeight);
            float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            var c = size * 0.5f;
            onScreen = sp.z > 0f && sp.x > 70f * scale && sp.x < size.x - 70f * scale && sp.y > 70f * scale && sp.y < size.y - 190f * scale;
            if (onScreen)
            {
                angle = -90f;
                return new Vector2(sp.x, sp.y + 56f * scale);
            }
            var d = new Vector2(sp.x, sp.y) - c;
            if (sp.z < 0f) d = -d;
            var dir = d.sqrMagnitude > 1f ? d.normalized : Vector2.down;
            // A ring round the middle of the screen, close to the fish, where the eye already is (and clear of the meters
            // and the brain bar). It is wider than tall, like the screen.
            float a = Mathf.Min(RingWidth * scale, c.x - 90f * scale), b = Mathf.Min(RingHeight * scale, c.y - 120f * scale);
            float k = 1f / Mathf.Sqrt(dir.x * dir.x / (a * a) + dir.y * dir.y / (b * b));
            angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            return c + dir * k;
        }

        /// Points the arrow at a place in the world (null hides it), gliding there over dt seconds. `from` (the player)
        /// gives the distance shown under it.
        public void PointAt(Vector3? place, Camera cam, float dt = 1f / 60f, Vector3? from = null)
        {
            float dist = place.HasValue && from.HasValue ? (place.Value - from.Value).magnitude : float.MaxValue;
            bool show = place.HasValue && cam != null && dist > PointerHideWithin;
            // Fade in and out rather than popping.
            pointerGroup.alpha = Mathf.MoveTowards(pointerGroup.alpha, show ? 1f : 0f, dt * 4f);
            if (!show)
            {
                if (pointerGroup.alpha <= 0f) { pointer.gameObject.SetActive(false); pointerShown = false; }
                return;
            }
            pointer.gameObject.SetActive(true);
            pointerClock += dt;
            var goal = PointerGoal(place.Value, cam, out float angle, out bool onScreen);
            if (!pointerShown)
            {
                // Just appeared: start where it belongs.
                pointerPos = goal;
                pointerAngle = angle;
                pointerShown = true;
            }
            float k = 1f - Mathf.Exp(-PointerGlide * dt);
            pointerPos = Vector2.Lerp(pointerPos, goal, k);
            pointerAngle = Mathf.LerpAngle(pointerAngle, angle, k);
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            // A gentle bob along the way it points, and a soft pulse.
            var along = new Vector2(Mathf.Cos(pointerAngle * Mathf.Deg2Rad), Mathf.Sin(pointerAngle * Mathf.Deg2Rad));
            float bob = Mathf.Sin(pointerClock * 4f) * PointerBob * scale;
            pointer.anchoredPosition = (pointerPos + along * bob) / scale;
            arrow.localRotation = Quaternion.Euler(0f, 0f, pointerAngle);
            arrow.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(pointerClock * 4f + 1f));
            // The distance sits on the far side of the arrow from where it points.
            distanceRt.anchoredPosition = -along * 52f;
            distanceText.text = from.HasValue ? Mathf.RoundToInt(dist) + " m" : "";
        }

        public bool PointerShowing => pointer.gameObject.activeSelf && pointerGroup.alpha > 0f;
        public Vector2 PointerScreenPos => pointerPos;
        public float PointerAngle => pointerAngle;

        /// The seaweed-eating bar: null hides it; 0 shows "Hold left click to eat"; above 0 it fills as the fish munches.
        public void SetMunch(float? progress)
        {
            munchBox.gameObject.SetActive(progress.HasValue);
            if (!progress.HasValue) return;
            float p = Mathf.Clamp01(progress.Value);
            munchText.text = p > 0f ? "Munching..." : "Hold left click to eat";
            munchFill.gameObject.SetActive(p > 0.005f);
            munchFill.Place(Vector2.zero, new Vector2(p, 1f), new Vector2(3f, 3f), new Vector2(-3f, -3f));
        }

        public bool MunchShowing => munchBox.gameObject.activeSelf;

        public void Hurt() => hurtNow = 0.35f;

        public void Toast(string text, float secs = 4f)
        {
            toastText.text = text;
            toastBox.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + secs;
        }

        public string LastToast => toastText.text;

        public void Pop(string text)
        {
            popText.text = text;
            popTime = 0f;
        }

        public void SetFade(Color c, float alpha) => fade.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        public void Show(bool on) => canvas.enabled = on;

        // ---- Blindness ----
        /// How far round the fish you can still see when blind, as a multiple of its size on screen: clear out to
        /// BlindClear, fully dark by BlindDark.
        public const float BlindClear = 1.5f, BlindDark = 3.2f;
        /// How quickly the dark comes and goes (a full fade takes 1 / this seconds).
        public const float BlindFadeSpeed = 0.6f;
        RectTransform blindRt;
        CanvasGroup blindGroup;
        public float blindNow, blindTarget;
        public bool BlindShowing => blindNow > 0.01f;
        /// Where the clear circle is (canvas units from the bottom left) and how wide (to full dark).
        public Vector2 blindCentre;
        public float blindRadius;

        /// Fades the dark in or out (the game calls this each step).
        public void StepBlind(float dt)
        {
            if (blindGroup == null || Mathf.Approximately(blindNow, blindTarget)) return;
            blindNow = Mathf.MoveTowards(blindNow, blindTarget, dt * BlindFadeSpeed);
            blindGroup.alpha = blindNow;
        }

        void BuildBlind(Transform root)
        {
            var host = UiKit.Rect("Blindness", root).Fill();
            blindGroup = host.gameObject.AddComponent<CanvasGroup>();
            blindGroup.alpha = 0f;
            blindGroup.blocksRaycasts = false;
            blindGroup.interactable = false;
            var hole = UiKit.Rect("Clear circle", host);
            hole.anchorMin = hole.anchorMax = Vector2.zero;
            var img = hole.gameObject.AddComponent<RawImage>();
            img.texture = BlindHole();
            img.raycastTarget = false;
            blindRt = hole;
            // Four big black sheets round the circle so the dark reaches every edge of the screen.
            var black = new Color(0f, 0f, 0f, 1f);
            void Sheet(string n, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
            {
                var s = UiKit.Box(hole, n, black);
                s.raycastTarget = false;
                s.rectTransform.Place(aMin, aMax, oMin, oMax);
            }
            const float far = 6000f;
            Sheet("left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-far, -far), new Vector2(0f, far));
            Sheet("right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, -far), new Vector2(far, far));
            Sheet("below", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, -far), Vector2.zero);
            Sheet("above", new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, far));
        }

        /// A black square with a soft clear circle in it: clear in the middle, fully black by the edge.
        static Texture2D BlindHole()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            float clear = BlindClear / BlindDark * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(clear, 0.5f, Mathf.Sqrt(dx * dx + dy * dy)));
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// Turns the blindness on or off (it fades, unless instant).
        public void SetBlind(bool on, bool instant = false)
        {
            blindTarget = on ? 1f : 0f;
            if (instant) { blindNow = blindTarget; blindGroup.alpha = blindNow; }
        }

        /// Keeps the clear circle on the fish: centre is the fish, radius its size (world units).
        public void PlaceBlind(Camera cam, Vector3 centre, float radius)
        {
            if (cam == null || blindRt == null) return;
            var sc = cam.WorldToScreenPoint(centre);
            var edge = cam.WorldToScreenPoint(centre + cam.transform.right * radius);
            float toCanvas = 1f / Mathf.Max(0.0001f, canvas.scaleFactor);
            if (sc.z <= 0f) sc = new Vector3(cam.pixelWidth * 0.5f, cam.pixelHeight * 0.5f, 1f);
            float r = Mathf.Max(20f, (new Vector2(edge.x, edge.y) - new Vector2(sc.x, sc.y)).magnitude) * toCanvas * BlindDark;
            blindCentre = new Vector2(sc.x, sc.y) * toCanvas;
            blindRadius = r;
            blindRt.anchoredPosition = blindCentre;
            blindRt.sizeDelta = new Vector2(r * 2f, r * 2f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (toastBox.gameObject.activeSelf && Time.unscaledTime > toastUntil) toastBox.gameObject.SetActive(false);
            if (popTime >= 0f)
            {
                popTime += dt;
                float k = popTime / 1.2f;
                popRt.anchoredPosition = new Vector2(0f, k * 30f);
                popText.color = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 1f - k);
                if (k >= 1f) { popTime = -1f; popText.text = ""; }
            }
            hurtNow = Mathf.Max(0f, hurtNow - dt);
            hurt.color = new Color(0.9f, 0.05f, 0.08f, hurtNow);
            for (int i = 0; i < Segments; i++)
            {
                if (pulse[i] <= 0f) { brainRt[i].localScale = Vector3.one; continue; }
                pulse[i] = Mathf.Max(0f, pulse[i] - dt * 0.6f);
                brainRt[i].localScale = Vector3.one * (1f + Mathf.Sin(pulse[i] * Mathf.PI * 4f) * 0.18f * pulse[i]);
            }
        }

        static Sprite brainSprite, arrowSprite, padlockSprite, heartSprite;

        /// Draws a sprite from a shape function (inside: 0..1 coverage for a point in -1..1), smoothed at the edges.
        static Sprite Draw(int n, System.Func<float, float, Color> shade)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            const int ss = 3;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Color sum = Color.clear;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = (x + (sx + 0.5f) / ss) / n * 2f - 1f, v = (y + (sy + 0.5f) / ss) / n * 2f - 1f;
                            var c = shade(u, v);
                            sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    sum /= ss * ss;
                    px[y * n + x] = sum.a > 0f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// A padlock: a grey shackle (the loop on top) over a gold body with a dark keyhole.
        public static Sprite PadlockSprite()
        {
            if (padlockSprite != null) return padlockSprite;
            return padlockSprite = Draw(64, (u, v) =>
            {
                // The body: a rounded box in the lower part.
                float bx = Mathf.Abs(u) - 0.62f, by = Mathf.Abs(v + 0.32f) - 0.5f;
                bool body = Mathf.Max(bx, by) < 0f && new Vector2(Mathf.Max(bx + 0.12f, 0f), Mathf.Max(by + 0.12f, 0f)).magnitude < 0.12f;
                // The keyhole: a round hole with a slot under it.
                bool hole = (new Vector2(u, v + 0.22f).magnitude < 0.13f) || (Mathf.Abs(u) < 0.055f && v < -0.22f && v > -0.55f);
                if (body) return hole ? new Color(0.2f, 0.14f, 0.05f, 1f) : Color.Lerp(new Color(0.85f, 0.6f, 0.12f), new Color(1f, 0.82f, 0.3f), (v + 0.8f) / 1f);
                // The shackle: a thick upside-down U above the body.
                float r = new Vector2(u, v - 0.28f).magnitude;
                bool arc = v >= 0.28f && r > 0.3f && r < 0.47f;
                bool legs = v < 0.28f && v > 0.1f && Mathf.Abs(Mathf.Abs(u) - 0.385f) < 0.085f;
                if (arc || legs) return new Color(0.78f, 0.8f, 0.84f, 1f);
                return Color.clear;
            });
        }

        /// A pink heart (shown on the Call mate button once it's unlocked).
        public static Sprite HeartSprite()
        {
            if (heartSprite != null) return heartSprite;
            return heartSprite = Draw(64, (u, v) =>
            {
                float x = u * 1.25f, y = v * 1.25f + 0.15f;
                float a = x * x + y * y - 1f;
                if (a * a * a - x * x * y * y * y > 0f) return Color.clear;
                return Color.Lerp(new Color(0.9f, 0.18f, 0.45f), new Color(1f, 0.55f, 0.75f), Mathf.Clamp01(v * 0.6f + 0.5f));
            });
        }

        /// A brain from the side: two rounded lobes with a wavy outline and a few folds drawn in.
        public static Sprite BrainSprite()
        {
            if (brainSprite != null) return brainSprite;
            const int w = 144, h = 116;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    // The main shape: a wide dome, a little flatter underneath, with a bumpy edge.
                    float ang = Mathf.Atan2(v, u);
                    float bump = 1f + 0.05f * Mathf.Sin(ang * 9f);
                    float vv = v > 0f ? v / 0.95f : v / 0.7f;
                    float r = Mathf.Sqrt(u * u + vv * vv) / bump;
                    // The small stem at the bottom right.
                    float sx = (u - 0.35f) / 0.16f, sy = (v + 0.78f) / 0.25f;
                    bool stem = sx * sx + sy * sy < 1f;
                    float a = Mathf.Clamp01((0.94f - r) * 30f);
                    if (stem) a = 1f;
                    // Folds: dark wavy lines inside the shape.
                    float fold1 = Mathf.Abs(v - 0.12f - 0.14f * Mathf.Sin(u * 7f));
                    float fold2 = Mathf.Abs(u + 0.05f - 0.12f * Mathf.Sin(v * 8f));
                    float fold3 = Mathf.Abs(v + 0.32f - 0.1f * Mathf.Sin(u * 9f + 1f));
                    bool line = r < 0.82f && (fold1 < 0.035f || (fold2 < 0.035f && v > -0.2f) || (fold3 < 0.03f && u < 0.5f));
                    byte g = line ? (byte)150 : (byte)255;
                    px[y * w + x] = new Color32(g, g, g, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            brainSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return brainSprite;
        }

        /// A rounded chevron arrow pointing right (turned to point the way): a bright body with a dark outline, smooth edges.
        static Sprite ArrowSprite()
        {
            if (arrowSprite != null) return arrowSprite;
            const int n = 96, ss = 4;
            // How far inside the arrow shape a point is (positive inside), in texture units (0..1).
            float Inside(float u, float v)
            {
                // A wide head: the part of a triangle (tip at the right) in front of a notch cut into its back.
                float tip = 0.9f, back = 0.2f, half = 0.36f;
                float t = (tip - u) / (tip - back);
                float side = t * half - Mathf.Abs(v);
                float front = tip - u, behind = u - back;
                float notch = (u - back) - (half - Mathf.Abs(v)) * 0.55f;
                return Mathf.Min(Mathf.Min(side * 0.9f, front), Mathf.Min(behind, notch * 0.9f));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            const float outline = 0.045f, round = 0.02f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fill = 0f, all = 0f;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = (x + (sx + 0.5f) / ss) / n, v = (y + (sy + 0.5f) / ss) / n - 0.5f;
                            float d = Inside(u, v) + round;
                            if (d > outline) fill++;
                            if (d > 0f) all++;
                        }
                    fill /= ss * ss;
                    all /= ss * ss;
                    // White body (tinted by the image colour); dark outline round it.
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(40f, 255f, all > 0f ? fill / all : 0f));
                    px[y * n + x] = new Color32(g, g, g, (byte)Mathf.RoundToInt(all * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            arrowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return arrowSprite;
        }
    }
}
