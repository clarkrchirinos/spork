using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// Whoever you talk with, at the bottom of the screen: their face, alive, what they say, and up to four answers.
    public class TalkPanel : MonoBehaviour
    {
        public const int Most = 4;
        const int Dots = 360;
        static readonly Vector3 Room = new Vector3(0f, -950f, 0f);

        public Canvas canvas;
        public Text who, feels, words, small;
        public readonly List<Button> answers = new List<Button>();
        public Button leave;
        readonly List<Text> labels = new List<Text>();
        Text leaveText;
        RectTransform box;
        Image light;
        RawImage picture;
        RenderTexture face;
        Camera eye;
        CreatureBody body;
        People shown;
        SpaceStageGame game;
        Talk talk;
        float up;
        Bounds room;

        public bool IsOpen => canvas != null && canvas.enabled;
        /// Is there somebody in the picture?
        public bool Alive => body != null;

        public void Build(SpaceStageGame g)
        {
            (game, talk) = (g, g.talk);
            canvas = UiKit.MakeCanvas(gameObject, 15);
            box = UiKit.Box(canvas.transform, "Talk", new Color(0.05f, 0.06f, 0.12f, 0.9f), UiKit.Round).rectTransform;
            var frame = UiKit.Box(box, "face", new Color(0.02f, 0.03f, 0.07f, 1f), UiKit.Round).rectTransform;
            frame.Place(Vector2.zero, Vector2.up, new Vector2(16f, 16f), new Vector2(256f, -16f));
            frame.gameObject.AddComponent<Mask>();
            picture = UiKit.Rect("picture", frame).Fill().gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            Text Words(int size, FontStyle how, Vector2 min, Vector2 max, Color c) { var t = UiKit.Label(box, "", size, c, TextAnchor.UpperLeft, how); t.rectTransform.Place(Vector2.up, Vector2.one, min, max); t.raycastTarget = false; return t; }
            who = Words(22, FontStyle.Bold, new Vector2(276f, -44f), new Vector2(-170f, -14f), UiKit.Accent);
            light = UiKit.Box(box, "light", Color.white, UiKit.Circle);
            light.type = Image.Type.Simple;
            light.raycastTarget = false;
            feels = Words(16, FontStyle.Normal, new Vector2(298f, -66f), new Vector2(-170f, -44f), new Color(0.78f, 0.84f, 0.95f));
            light.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(277f, -62f), new Vector2(290f, -49f));
            words = Words(23, FontStyle.Normal, new Vector2(276f, -136f), new Vector2(-24f, -76f), UiKit.Ink);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            small = Words(16, FontStyle.Normal, new Vector2(276f, -160f), new Vector2(-24f, -138f), new Color(0.72f, 0.78f, 0.9f));
            for (int i = 0; i < Most; i++)
            {
                int n = i;
                var b = UiKit.Btn(box, "answer " + (i + 1), "", 18, new Color(0.15f, 0.2f, 0.38f, 1f), UiKit.Ink, () => talk.Choose(n));
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                float x = i % 2 == 0 ? 0f : 0.5f;
                ((RectTransform)b.transform).Place(new Vector2(x, 0f), new Vector2(x + 0.5f, 0f), new Vector2(i % 2 == 0 ? 276f : 138f + 6f, i < 2 ? 64f : 16f), new Vector2(i % 2 == 0 ? 138f - 6f : -24f, i < 2 ? 106f : 58f));
                answers.Add(b);
                var t = b.GetComponentInChildren<Text>();
                t.supportRichText = true;
                labels.Add(t);
            }
            leave = UiKit.Btn(box, "leave", "Goodbye", 17, new Color(0.1f, 0.13f, 0.26f, 1f), UiKit.Ink, () => talk.Leave());
            leave.navigation = new Navigation { mode = Navigation.Mode.None };
            ((RectTransform)leave.transform).Place(Vector2.one, Vector2.one, new Vector2(-158f, -52f), new Vector2(-16f, -14f));
            leaveText = leave.GetComponentInChildren<Text>();
            leaveText.supportRichText = true;
            canvas.enabled = false;
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            if (!talk.On) { if (canvas.enabled) Shut(); return; }
            if (!canvas.enabled) { canvas.enabled = true; up = 0f; }
            up = Mathf.MoveTowards(up, 1f, dt * 4.5f);
            float low = Mathf.Lerp(-270f, 18f, 1f - (1f - up) * (1f - up));
            box.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-540f, low), new Vector2(540f, low + 276f));
            var p = talk.who;
            if (shown != p) Take(p);
            string name = p.yours ? p.name : p.Big;
            if (who.text != name) who.text = name;
            if (feels.text != talk.Feels) feels.text = talk.Feels;
            light.color = game.space.Foe(p) ? People.Light(Temper.Pirates) : game.space.Mood(p) >= SpaceSave.Friend ? People.Light(Temper.Friendly) : People.Light(p.temper == Temper.Pirates ? Temper.Careful : p.temper);
            if (words.text != talk.words) words.text = talk.words;
            if (small.text != talk.small) small.text = talk.small;
            for (int i = 0; i < Most; i++)
            {
                bool on = i < talk.choices.Count;
                if (answers[i].gameObject.activeSelf != on) answers[i].gameObject.SetActive(on);
                if (!on) continue;
                var c = talk.choices[i];
                string s = $"<color=#FFB52E><b>{i + 1}</b></color>  {c.label}";
                if (labels[i].text != s) labels[i].text = s;
                if (answers[i].interactable != c.can) answers[i].interactable = c.can;
                labels[i].color = c.can ? UiKit.Ink : new Color(0.6f, 0.65f, 0.75f, 0.8f);
            }
            string l = $"<b>E</b>  {talk.leave}";
            if (leaveText.text != l) leaveText.text = l;
            Live(dt);
        }

        public void ReadInput()
        {
            var kb = Keyboard.current;
            if (kb == null || talk.clock < 0.15f) return;
            if (kb.eKey.wasPressedThisFrame) { talk.Leave(); return; }
            var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key };
            for (int i = 0; i < digits.Length; i++) if (digits[i].wasPressedThisFrame) { talk.Choose(i); return; }
        }

        // ---------- Their face ----------

        void Take(People p)
        {
            Drop();
            shown = p;
            if (face == null) face = new RenderTexture(Dots, Dots, 24, RenderTextureFormat.ARGB32) { name = "their face", hideFlags = HideFlags.DontSave };
            picture.texture = face;
            body = new GameObject("their face").AddComponent<CreatureBody>();
            body.transform.SetParent(game.transform, false);
            body.transform.position = Room;
            body.Build(p.body);
            body.groundAt = q => Room.y;
            body.Tick(0f, 0f);
            body.Animate(0f);
            bool any = false;
            foreach (var r in body.GetComponentsInChildren<Renderer>(true)) { r.gameObject.layer = Photos.Layer; if (!r.enabled || !r.gameObject.activeInHierarchy) continue; if (!any) room = r.bounds; else room.Encapsulate(r.bounds); any = true; }
            eye = new GameObject("eye").AddComponent<Camera>();
            eye.transform.SetParent(game.transform, false);
            eye.enabled = false;
            eye.cullingMask = 1 << Photos.Layer;
            eye.clearFlags = CameraClearFlags.SolidColor;
            Color.RGBToHSV(p.colour, out float h, out _, out _);
            eye.backgroundColor = Color.HSVToRGB(Mathf.Repeat(h + 0.5f, 1f), 0.42f, 0.34f);
            eye.fieldOfView = 24f;
            eye.aspect = 1f;
            body.gameObject.SetActive(false);
        }

        /// It looks out at you, nods while it talks, and greets in its own way.
        void Live(float dt)
        {
            var b = body;
            b.gameObject.SetActive(true);
            var (up_, turn) = (0f, 0f);
            float since = talk.clock;
            // (It greets when you come, and once more when it is glad.)
            if (since < Greets.Takes) (up_, turn) = Greets.Pose(b, shown.plan.greet, since);
            else
            {
                b.airborne = false;
                bool says = talk.said < 1.7f;
                b.lean = new Vector3(says ? 2.5f * Mathf.Sin(since * 5.2f) : 0f, 0f, 2f * Mathf.Sin(since * 0.9f));
                b.nod = Mathf.Lerp(b.nod, says ? 5f + 5f * Mathf.Sin(since * 6.1f) : 0f, 1f - Mathf.Exp(-8f * dt));
                b.armReach = Mathf.Lerp(b.armReach, talk.glad > 0f ? 0.9f : says ? 0.25f + 0.15f * Mathf.Sin(since * 4f) : 0f, 1f - Mathf.Exp(-6f * dt));
                if (talk.glad > 0f) up_ = Mathf.Abs(Mathf.Sin(since * 7f)) * 0.12f * talk.glad;
            }
            if (talk.said < 1.7f && Mathf.Repeat(talk.said, 0.42f) < dt) b.MouthVisual?.Act(since);
            var side = new Vector3(0.5f, 0.12f, 1f).normalized;
            // The upper part of them: the head and what is round it.
            float tall = room.size.y, wide = Mathf.Max(room.size.x, room.size.z);
            float show = Mathf.Max(tall * 0.6f, Mathf.Min(wide * 0.62f, tall)), far = show * 0.5f / Mathf.Tan(12f * Mathf.Deg2Rad) + room.size.z * 0.12f;
            var head = new Vector3(Room.x, room.max.y - show * 0.46f, Room.z + Mathf.Lerp(room.center.z - Room.z, b.HeadZ, 0.55f));
            eye.transform.position = head + side * far;
            eye.transform.LookAt(head);
            (eye.nearClipPlane, eye.farClipPlane) = (Mathf.Max(0.02f, far * 0.05f), far * 4f);
            b.transform.SetPositionAndRotation(Room + Vector3.up * up_ * b.Height, Quaternion.Euler(0f, turn, 0f));
            b.lookAt = eye.transform.position;
            b.Tick(dt, 0f);
            b.Animate(since);
            Photos.Light(game.system.sunlight, side, () => Photos.Render(eye, face));
            b.gameObject.SetActive(false);
        }

        void Drop()
        {
            if (body != null) CellAssets.Kill(body.gameObject);
            if (eye != null) CellAssets.Kill(eye.gameObject);
            (body, eye, shown) = (null, null, null);
        }

        void Shut() { canvas.enabled = false; Drop(); }

        void OnDestroy()
        {
            Drop();
            if (face != null) { face.Release(); CellAssets.Kill(face); }
        }
    }
}
