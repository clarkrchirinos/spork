using System.Collections.Generic;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The small round map at the bottom right: the island from above (north is always up), your village, and every other tribe
    /// from when its raft can be seen. A light wedge shows where you are looking. A click on it takes the view there.
    public class TribeMap : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        /// How wide it is, how many dots its picture has, and how much sea is left round the island.
        const float Wide = 208f, Rim = 5f, SeaRound = 1.1f;
        const int Dots = 192;
        /// A click this near to a village (on the map) means the village.
        const float Near = 22f;
        static readonly Color Shallow = new Color(0.36f, 0.72f, 0.8f), Deep = new Color(0.16f, 0.42f, 0.62f), Alarm = new Color(1f, 0.25f, 0.2f);

        class Sign { public RectTransform at; public Image ring, face; public PointerOver over; }

        TribeStageGame game;
        RectTransform picture, look;
        Image island;
        Texture2D made;
        Sign home;
        Text nameText;
        RectTransform nameBox;
        /// The press began on a village: dragging on doesn't move the view away from it again.
        bool held;
        /// How often it took the view somewhere (the tutorial looks at it).
        public int wents;
        public RectTransform HomeSign => home.at;
        /// The name that shows over the sign the pointer is on ("" for none).
        public string NameShown => nameBox.gameObject.activeSelf ? nameText.text : "";
        public void PointAt(int i, bool on) => (i < 0 ? home : others[i]).over.over = on;
        readonly List<Sign> others = new List<Sign>();
        float clock, reach;

        public bool Open => gameObject.activeSelf;
        public void Toggle() => gameObject.SetActive(!Open);

        public static TribeMap Make(TribeStageGame g, Transform root)
        {
            var frame = UiKit.Box(root, "Map", UiKit.Panel, UiKit.Circle);
            frame.type = Image.Type.Simple;
            frame.rectTransform.Place(Vector2.right, Vector2.right, new Vector2(-16f - Wide, 16f), new Vector2(-16f, 16f + Wide));
            var map = frame.gameObject.AddComponent<TribeMap>();
            map.game = g;
            var mask = UiKit.Box(frame.transform, "round", Color.white, UiKit.Circle);
            mask.type = Image.Type.Simple;
            mask.raycastTarget = false;
            mask.rectTransform.Fill(Rim);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            map.island = UiKit.Box(mask.transform, "island", Color.white);
            map.island.type = Image.Type.Simple;
            map.island.raycastTarget = false;
            map.island.rectTransform.Fill();
            map.picture = mask.rectTransform;
            var wedge = UiKit.Box(mask.transform, "look", new Color(1f, 1f, 1f, 0.6f), Pictures.Wedge);
            wedge.type = Image.Type.Simple;
            wedge.raycastTarget = false;
            map.look = wedge.rectTransform;
            map.look.pivot = new Vector2(0.5f, 0f);
            // (The signs lie over the rim, so a village on the coast isn't cut off.)
            map.home = map.NewSign("home", 17f);
            map.home.face.sprite = Pictures.Hut;
            var name = UiKit.Box(frame.transform, "name", UiKit.Panel, UiKit.Round);
            name.raycastTarget = false;
            map.nameBox = name.rectTransform;
            map.nameText = UiKit.Label(name.transform, "", 16, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            map.nameBox.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-88f, 6f), new Vector2(88f, 38f));
            map.nameBox.gameObject.SetActive(false);
            return map;
        }

        Sign NewSign(string name, float half)
        {
            var ring = UiKit.Box(transform, name, Color.white, UiKit.Circle);
            ring.type = Image.Type.Simple;
            ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = Vector2.one * 0.5f;
            ring.rectTransform.sizeDelta = Vector2.one * half * 2f;
            // (It only notices the pointer; the click goes on to the map.)
            return new Sign { at = ring.rectTransform, ring = ring, face = StrangerHud.Round(ring.transform, 3f), over = ring.gameObject.AddComponent<PointerOver>() };
        }

        // ---------- Places ----------

        float Half => Wide * 0.5f - Rim;

        /// Where a place on the island is on the map, from its middle. What is further out lies at the rim.
        public Vector2 Spot(Vector3 p) => Vector2.ClampMagnitude(new Vector2(p.x, p.z) / reach * Half, Half);

        /// The place a spot on the map stands for.
        public Vector3 PlaceAt(Vector2 spot) => new Vector3(spot.x, 0f, spot.y) / Half * reach;

        public bool HomeShowing => Open && home.at.gameObject.activeSelf;
        public bool Showing(int i) => Open && i < others.Count && others[i].at.gameObject.activeSelf;
        public Vector2 HomeSpot => home.at.anchoredPosition;
        public Vector2 SpotOf(int i) => others[i].at.anchoredPosition;

        /// Where a tribe is: its raft while that sails, then its village. Null: it isn't on the island.
        static Vector3? Where(StrangerTribe t) => t.Standing switch
        {
            Standing.AtSea => null,
            Standing.Left => null,
            Standing.JoinedYou => null,
            Standing.Sailing => t.raft != null ? t.raft.position : t.landing,
            _ => t.at,
        };

        // ---------- The picture ----------

        void Draw()
        {
            reach = 0f;
            for (int i = 0; i < 90; i++)
            {
                float a = i * Mathf.PI / 45f;
                reach = Mathf.Max(reach, Island.CoastAt(Mathf.Cos(a) * 100f, Mathf.Sin(a) * 100f));
            }
            reach *= SeaRound;
            var px = new Color[Dots * Dots];
            for (int j = 0; j < Dots; j++)
            {
                float west = 0f;
                for (int i = 0; i < Dots; i++)
                {
                    float x = ((i + 0.5f) / Dots * 2f - 1f) * reach, z = ((j + 0.5f) / Dots * 2f - 1f) * reach;
                    float y = Island.Height(x, z), deep = Island.WaterY(x, z) - y;
                    Color c;
                    if (deep > 0f) c = Color.Lerp(Shallow, Deep, deep / 5f);
                    else
                    {
                        // The light comes from the west, so hills can be seen.
                        c = Island.GroundColor(x, z);
                        float light = 1.18f * Mathf.Clamp(1f + (i > 0 ? y - west : 0f) * 0.16f, 0.72f, 1.3f);
                        c = new Color(c.r * light, c.g * light, c.b * light);
                    }
                    c.a = 1f;
                    px[j * Dots + i] = c;
                    west = y;
                }
            }
            made = new Texture2D(Dots, Dots, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            made.SetPixels(px);
            made.Apply();
            island.sprite = Sprite.Create(made, new Rect(0, 0, Dots, Dots), Vector2.one * 0.5f, 100f);
        }

        void OnDestroy()
        {
            if (made == null) return;
            if (island != null && island.sprite != null) Spork.Cell.CellAssets.Kill(island.sprite);
            Spork.Cell.CellAssets.Kill(made);
        }

        public void Step(float dt)
        {
            if (!Open || game.home == null) return;
            if (made == null) Draw();
            clock += dt;
            home.ring.color = game.home.Colour;
            home.at.anchoredPosition = Spot(game.home.at);
            string under = Grow(home, dt) ? "Your village" : "";
            look.anchorMin = look.anchorMax = Vector2.one * 0.5f;
            look.anchoredPosition = Spot(game.view.focus);
            look.localRotation = Quaternion.Euler(0f, 0f, -game.view.yaw);
            look.sizeDelta = new Vector2(34f, 34f);

            var tribes = game.strangers.tribes;
            while (others.Count < tribes.Count) others.Add(NewSign("tribe " + others.Count, 14f));
            for (int i = 0; i < others.Count; i++)
            {
                var s = others[i];
                var at = i < tribes.Count ? Where(tribes[i]) : null;
                if (s.at.gameObject.activeSelf != at.HasValue) s.at.gameObject.SetActive(at.HasValue);
                if (!at.HasValue) continue;
                var t = tribes[i];
                s.face.sprite = t.face;
                s.face.enabled = t.face != null;
                s.ring.color = t.Angry || t.Raiding ? Color.Lerp(t.Colour, Alarm, 0.5f + 0.5f * Mathf.Sin(clock * 6f)) : t.Colour;
                s.at.anchoredPosition = Spot(at.Value);
                if (Grow(s, dt)) under = t.Name;
            }
            if (nameBox.gameObject.activeSelf != (under != "")) nameBox.gameObject.SetActive(under != "");
            if (nameText.text != under) nameText.text = under;
        }

        /// A sign gets bigger while the pointer is on it. True: it is.
        static bool Grow(Sign s, float dt)
        {
            float to = s.over.over ? 1.3f : 1f;
            s.at.localScale = Vector3.one * Mathf.MoveTowards(s.at.localScale.x, to, dt * 3f);
            return s.over.over;
        }

        // ---------- Clicking ----------

        /// The view goes to this spot on the map, or close up to the village whose sign it is on. True if it was a sign.
        public bool Go(Vector2 spot, bool snap = true)
        {
            if (made == null) return false;
            wents++;
            var to = PlaceAt(Vector2.ClampMagnitude(spot, Half));
            float near = Near;
            if (snap && (spot - HomeSpot).magnitude < near) { near = (spot - HomeSpot).magnitude; to = game.home.at; }
            for (int i = 0; snap && i < others.Count; i++)
                if (Showing(i) && (spot - SpotOf(i)).magnitude < near && Where(game.strangers.tribes[i]) is Vector3 at)
                {
                    near = (spot - SpotOf(i)).magnitude;
                    to = at;
                }
            bool sign = snap && near < Near;
            game.view.LookAt(to, sign ? TribeCamera.VillageDistance : 0f);
            return sign;
        }

        bool Go(PointerEventData e, bool snap) =>
            e.button == PointerEventData.InputButton.Left && RectTransformUtility.ScreenPointToLocalPointInRectangle(picture, e.position, e.pressEventCamera, out var spot) && Go(spot, snap);

        public void OnPointerDown(PointerEventData e) => held = Go(e, true);
        public void OnDrag(PointerEventData e) { if (!held) Go(e, false); }
    }
}
