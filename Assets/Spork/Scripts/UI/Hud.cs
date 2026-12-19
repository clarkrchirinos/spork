using Spork.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The swimming screen: the evolution progress bar across the top, DNA, the cell editor button,
    /// and the "!" button that advances to the next stage once the bar is full.
    public class Hud : MonoBehaviour
    {
        CellStageGame game;
        Canvas canvas;
        RectTransform fill, popRt;
        Text pct, dnaText, toastText, popText, zoneText;
        Image toastBox, fade, hurt;
        RectTransform healthFill;
        float hurtNow;
        RawImage blind;
        Button bang;
        RectTransform bangRt, advance;
        float toastUntil, popTime = -1f;
        float blindNow, blindTarget;

        public void Build(CellStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 10);
            var root = canvas.transform;

            // Without eyes the world fades to black around the cell. Sits under everything else.
            blind = UiKit.Rect("Blindness", root).Fill().gameObject.AddComponent<RawImage>();
            blind.texture = BlindTexture();
            blind.color = new Color(1f, 1f, 1f, 0f);
            blind.raycastTarget = false;

            // Top bar
            var top = UiKit.Box(root, "Top bar", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -100f), new Vector2(-16f, -12f));

            UiKit.Btn(top, "Call Mate", "Call Mate  (E)", 20, UiKit.ButtonBg, UiKit.Ink, game.CallMate).GetComponent<RectTransform>()
                .Place(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(14f, 16f), new Vector2(196f, -16f));

            var barArea = UiKit.Rect("Progress", top).Place(Vector2.zero, Vector2.one, new Vector2(218f, 14f), new Vector2(-262f, -12f));
            zoneText = UiKit.Label(barArea, "Evolution", 17, UiKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
            zoneText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.7f, 1f), new Vector2(2f, -24f), Vector2.zero);
            pct = UiKit.Label(barArea, "0%", 16, UiKit.Ink, TextAnchor.UpperRight, FontStyle.Bold);
            pct.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(-2f, 0f));
            var well = UiKit.Box(barArea, "bar", UiKit.Well, UiKit.Round).rectTransform
                .Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 2f), new Vector2(0f, 32f));
            fill = UiKit.Box(well, "fill", UiKit.FillColor, UiKit.Round).rectTransform;
            var shine = UiKit.Box(fill, "shine", new Color(1f, 1f, 1f, 0.22f), UiKit.Round).rectTransform;
            shine.Place(new Vector2(0f, 0.55f), Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, -3f));
            // One section per zone: crossing a tick makes the cell swim up.
            for (int i = 1; i < Zones.All.Length; i++)
            {
                float x = i / (float)Zones.All.Length;
                UiKit.Box(well, "tick", new Color(0f, 0f, 0f, 0.35f)).rectTransform
                    .Place(new Vector2(x, 0f), new Vector2(x, 1f), new Vector2(-1f, 4f), new Vector2(1f, -4f));
            }

            dnaText = UiKit.Label(top, "DNA 0", 24, UiKit.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            dnaText.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-250f, 0f), new Vector2(-100f, 0f));

            var b = UiKit.Btn(top, "Advance", "!", 46, UiKit.Accent, UiKit.AccentInk, game.Advance, UiKit.Circle);
            bang = b;
            bangRt = b.GetComponent<RectTransform>();
            bangRt.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, -34f), new Vector2(-16f, 34f));

            // Health: a tall bar at the bottom left. It drains from the top, in quarters.
            var hp = UiKit.Box(root, "Health", UiKit.Panel, UiKit.Round).rectTransform
                .Place(Vector2.zero, Vector2.zero, new Vector2(16f, 16f), new Vector2(100f, 496f));
            UiKit.Label(hp, "Health", 16, UiKit.Muted, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -34f), new Vector2(0f, -10f));
            var healthWell = UiKit.Box(hp, "meter", UiKit.Well, UiKit.Round).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(18f, 16f), new Vector2(-18f, -42f));
            healthFill = UiKit.Box(healthWell, "fill", new Color(0.93f, 0.3f, 0.32f), UiKit.Round).rectTransform;
            // Lines at each quarter: one hit takes one section.
            for (int i = 1; i < 4; i++)
            {
                float y = i / 4f;
                UiKit.Box(healthWell, "quarter", new Color(0f, 0f, 0f, 0.4f)).rectTransform
                    .Place(new Vector2(0f, y), new Vector2(1f, y), new Vector2(3f, -1f), new Vector2(-3f, 1f));
            }
            SetHealth(1f);

            // DNA gained pop-up and messages
            popText = UiKit.Label(root, "", 22, UiKit.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            popRt = popText.rectTransform;
            popRt.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-300f, -140f), new Vector2(-116f, -108f));

            toastBox = UiKit.Box(root, "Message", UiKit.Panel, UiKit.Round);
            toastBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-380f, -168f), new Vector2(380f, -114f));
            toastText = UiKit.Label(toastBox.transform, "", 19, UiKit.Ink, TextAnchor.MiddleCenter);
            toastText.rectTransform.Fill(10f);
            toastBox.raycastTarget = false;
            toastBox.gameObject.SetActive(false);

            // "!" pressed: ready to leave the pool
            advance = UiKit.Box(root, "Advance screen", new Color(0f, 0.05f, 0.06f, 0.72f)).rectTransform.Fill();
            var card = UiKit.Box(advance, "card", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320f, -190f), new Vector2(320f, 190f));
            var big = UiKit.Box(card, "mark", UiKit.Accent, UiKit.Circle).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-46f, -126f), new Vector2(46f, -34f));
            UiKit.Label(big, "!", 64, UiKit.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Label(card, "Ready to leave the pool", 32, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -180f), new Vector2(-24f, -138f));
            UiKit.Label(card, "Your cell has grown enough to evolve. The fish stage comes next, but it isn't built yet.", 19, UiKit.Muted, TextAnchor.UpperCenter).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -260f), new Vector2(-40f, -192f));
            UiKit.Btn(card, "Keep swimming", "Keep swimming", 20, UiKit.ButtonBg, UiKit.Ink, game.KeepSwimming).GetComponent<RectTransform>()
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-120f, 28f), new Vector2(120f, 84f));
            advance.gameObject.SetActive(false);

            // Red flash when bitten
            hurt = UiKit.Box(root, "Hurt", new Color(0.9f, 0.05f, 0.08f, 0f));
            hurt.rectTransform.Fill();
            hurt.raycastTarget = false;

            // Swim-up flash, on top of everything
            fade = UiKit.Box(root, "Fade", new Color(0.85f, 0.97f, 1f, 0f));
            fade.rectTransform.Fill();
            fade.raycastTarget = false;
        }

        static Texture2D BlindTexture()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.09f, 0.3f, r));
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// Fades the world to black around the cell when it has no eyes.
        public void SetBlind(bool on, bool instant = false)
        {
            blindTarget = on ? 1f : 0f;
            if (instant)
            {
                blindNow = blindTarget;
                blind.color = new Color(1f, 1f, 1f, blindNow);
            }
        }

        /// Covers the screen with a colour (alpha 0 = clear). Used while swimming up into the next zone.
        public void SetFade(Color c, float alpha) => fade.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));

        public void Refresh()
        {
            if (game == null) return;
            UiKit.SetMeter(fill, game.progress);
            pct.text = Mathf.RoundToInt(game.progress * 100f) + "%";
            dnaText.text = "DNA  " + game.dna;
            zoneText.text = "Evolution  \u00b7  " + Zones.All[game.zone].name;
            bang.interactable = game.progress >= 1f;
        }

        public void SetHealth(float frac)
        {
            frac = Mathf.Clamp01(frac);
            healthFill.gameObject.SetActive(frac > 0.005f);
            healthFill.Place(Vector2.zero, new Vector2(1f, frac), new Vector2(4f, 4f), new Vector2(-4f, -4f));
            healthFill.SetAsFirstSibling();
        }

        public void Hurt() => hurtNow = 0.35f;

        public void Toast(string text)
        {
            toastText.text = text;
            toastBox.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 4f;
        }

        public void Pop(string text)
        {
            popText.text = text;
            popTime = 0f;
        }

        public void Show(bool on) => canvas.enabled = on;

        public void ShowAdvance(bool on) => advance.gameObject.SetActive(on);

        public Canvas Canvas => canvas;

        void Update()
        {
            float t = Time.unscaledTime;
            if (!Mathf.Approximately(blindNow, blindTarget))
            {
                blindNow = Mathf.MoveTowards(blindNow, blindTarget, Time.unscaledDeltaTime * 0.6f);
                blind.color = new Color(1f, 1f, 1f, blindNow);
            }
            if (hurtNow > 0f || hurt.color.a > 0f)
            {
                hurtNow = Mathf.Max(0f, hurtNow - Time.unscaledDeltaTime * 0.9f);
                hurt.color = new Color(0.9f, 0.05f, 0.08f, hurtNow);
            }
            bangRt.localScale = Vector3.one * (bang.interactable ? 1f + Mathf.Sin(t * 5f) * 0.07f : 1f);

            if (toastBox.gameObject.activeSelf && t > toastUntil) toastBox.gameObject.SetActive(false);

            if (popTime >= 0f)
            {
                popTime += Time.unscaledDeltaTime;
                float k = popTime / 1.1f;
                popRt.anchoredPosition = new Vector2(popRt.anchoredPosition.x, -124f + k * 18f);
                popText.color = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 1f - k);
                if (k >= 1f)
                {
                    popTime = -1f;
                    popText.text = "";
                }
            }
        }
    }
}
