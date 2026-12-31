using System.Collections.Generic;
using Spork.CreatureStage;
using Spork.ModernWarStage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The map of the whole sea (M): every island where it lies (north is up), and a round sign in its owner's colour for each city.
    /// A light wedge shows where you are looking. A click takes the view there.
    public class SeaMap : MonoBehaviour, IPointerDownHandler
    {
        /// How big it is, and how much of the sea it shows from the middle.
        const float High = 760f, Wide = 1080f, Shows = 835f;
        /// A click this near to a sign means that city.
        const float Near = 24f;
        const float Dots = High * 0.5f / Shows;

        class Sign { public Image edge, face, shape; public int owner; public PretendWorld.City city; public RectTransform at; public PointerOver over; }

        public Canvas canvas;
        public bool IsOpen => canvas != null && canvas.enabled;
        readonly List<Sign> signs = new List<Sign>();
        RectTransform sea, look, nameBox;
        Text nameText;
        ModernWarGame game;
        static readonly Vector2 Mid = Vector2.one * 0.5f;
        static readonly Dictionary<int, Sprite> pictures = new Dictionary<int, Sprite>();

        /// The islands' pictures, while each can be the one in use. (Yours is in use again afterwards.)
        public static void Draw(SeaPlan plan)
        {
            for (int i = 0; i < plan.maps.Length; i++) { plan.Use(i); WarMap.Draw(plan.maps[i]); if (i > 0) Island.Give(plan.maps[i], LandKind.Usual, Color.white); }
            plan.Use(0);
        }

        /// A civilization's sign as a small white picture.
        public static Sprite Shape(int i)
        {
            if (pictures.TryGetValue(i, out var s) && s != null) return s;
            const int n = 64;
            var px = new Color32[n * n];
            var parts = CivFlags.Sign(i);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int hit = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var p = new Vector2((x + 0.25f + 0.5f * (k & 1)) / n - 0.5f, (y + 0.25f + 0.5f * (k >> 1)) / n - 0.5f) * 1.3f;
                        foreach (var part in parts)
                        {
                            bool left = false, right = false;
                            for (int e = 0; e < part.Length; e++) { Vector2 a = part[e], b = part[(e + 1) % part.Length]; if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) > 0f) left = true; else right = true; }
                            if (left != right) { hit++; break; }
                        }
                    }
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 4));
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, n, n), Mid);
            s.hideFlags = HideFlags.HideAndDontSave;
            return pictures[i] = s;
        }

        static Image Plain(Transform parent, string name, Color c, Sprite s, Vector2 at, float half, bool touch = false)
        {
            var i = UiKit.Box(parent, name, c, s);
            i.type = Image.Type.Simple;
            i.raycastTarget = touch;
            i.rectTransform.Place(Mid, Mid, at - Vector2.one * half, at + Vector2.one * half);
            return i;
        }

        public void Build(ModernWarGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 20);
            UiKit.Box(canvas.transform, "Dim", new Color(0.05f, 0.03f, 0.06f, 0.55f)).rectTransform.Fill(-800f);
            var frame = UiKit.Box(canvas.transform, "Sea", new Color(0.12f, 0.35f, 0.46f, 0.98f), UiKit.Round);
            sea = frame.rectTransform;
            sea.Place(Mid, Mid, new Vector2(-Wide * 0.5f, -High * 0.5f), new Vector2(Wide * 0.5f, High * 0.5f));
            var plan = g.world.plan;
            for (int i = 0; i < plan.maps.Length; i++) Plain(sea, "Island " + i, Color.white, WarMap.Picture(plan.maps[i]), Spot(plan.at[i]), Island.Extent * Dots);
            look = Plain(sea, "look", new Color(1f, 1f, 1f, 0.75f), Pictures.Wedge, Vector2.zero, 24f).rectTransform;
            look.pivot = new Vector2(0.5f, 0f);
            Lay();
            var name = UiKit.Box(sea, "name", UiKit.Panel, UiKit.Round);
            name.raycastTarget = false;
            nameBox = name.rectTransform;
            nameText = UiKit.Label(name.transform, "", 17, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            nameBox.gameObject.SetActive(false);
            UiKit.Label(sea, "The sea", 32, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform.Place(Vector2.up, Vector2.one, new Vector2(24f, -70f), new Vector2(0f, -16f));
            UiKit.Label(sea, "Click where you want to go.     <b>M</b>  close", 18, UiKit.Ink, TextAnchor.LowerLeft).rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(24f, 16f), new Vector2(0f, 46f));
            canvas.enabled = false;
        }

        static readonly Color Edge = new Color(0.06f, 0.03f, 0.06f, 0.95f), AtWar = new Color(0.95f, 0.25f, 0.18f);

        /// The signs of all cities, and a small light one for each free place.
        void Lay()
        {
            foreach (var s in signs) Cell.CellAssets.Kill(s.at.gameObject);
            signs.Clear();
            foreach (var c in game.pretend.cities)
            {
                var at = Spot(c.at);
                bool small = c.empty;
                float half = small ? 7f : c.owner == 0 ? 17f : 14f;
                var edge = Plain(sea, c.name, small ? new Color(1f, 1f, 1f, 0.75f) : Edge, UiKit.Circle, at, half, true);
                var face = Plain(edge.transform, "in", FaceOf(c), UiKit.Circle, Vector2.zero, half - 2f);
                var shape = small ? null : Plain(face.transform, "sign", CivFlags.SignOn(game.pretend.ColourOf(c.owner)), Shape(c.owner), Vector2.zero, half * 0.68f);
                signs.Add(new Sign { city = c, edge = edge, face = face, shape = shape, owner = c.owner, at = edge.rectTransform, over = edge.gameObject.AddComponent<PointerOver>() });
            }
            if (nameBox != null) nameBox.SetAsLastSibling();
        }

        /// Where a place in the sea is on the map, from its middle; and the other way round.
        public static Vector2 Spot(Vector3 p) => new Vector2(p.x, p.z) * Dots;
        public static Vector3 PlaceAt(Vector2 spot) => new Vector3(spot.x, 0f, spot.y) / Dots;

        Color FaceOf(PretendWorld.City c) => c.empty && !c.lookout ? new Color(0.2f, 0.42f, 0.36f) : game.pretend.ColourOf(c.owner);

        public void Open()
        {
            // (Somebody has founded a new city.)
            if (signs.Exists(s => s.shape == null != s.city.empty)) Lay();
            foreach (var s in signs)
            {
                s.face.color = FaceOf(s.city);
                // (Whoever is at war with you has a red edge.)
                if (s.shape != null) s.edge.color = game.civs.War(s.city.owner) ? AtWar : Edge;
                if (s.shape == null || s.owner == s.city.owner) continue;
                // (Somebody else has it now.)
                s.owner = s.city.owner;
                (s.shape.sprite, s.shape.color) = (Shape(s.owner), CivFlags.SignOn(game.pretend.ColourOf(s.owner)));
            }
            canvas.enabled = true;
            Step();
        }
        public void Close() { canvas.enabled = false; nameBox.gameObject.SetActive(false); }

        public void Step()
        {
            if (!IsOpen) return;
            var spot = Spot(game.view.focus);
            look.Place(Mid, Mid, spot + new Vector2(-24f, 0f), spot + new Vector2(24f, 48f));
            look.localRotation = Quaternion.Euler(0f, 0f, -game.view.yaw);
            Sign on = signs.Find(s => s.over.over);
            nameBox.gameObject.SetActive(on != null);
            if (on == null) return;
            var c = on.city;
            nameText.text = c.empty ? c.name : c.owner == 0 ? c.called + (c.index == 0 ? "" : "  (yours)") : $"{c.called}, city of the {game.pretend.peoples[c.owner]}  ({(game.civs.War(c.owner) ? "at war with you" : Civ.Moods[game.civs.Of(c.owner).Face].ToLower())})";
            float half = Mathf.Max(120f, nameText.preferredWidth * 0.5f + 16f);
            var at = Spot(on.city.at);
            nameBox.Place(Mid, Mid, at + new Vector2(-half, 20f), at + new Vector2(half, 52f));
        }

        /// The view goes to this spot on the map, or to the city whose sign is there.
        public void Go(Vector2 spot)
        {
            Sign best = null;
            foreach (var s in signs) if ((Spot(s.city.at) - spot).magnitude < Near && (best == null || (Spot(s.city.at) - spot).magnitude < (Spot(best.city.at) - spot).magnitude)) best = s;
            game.view.LookAt(best != null ? best.city.at : PlaceAt(spot), best != null ? SeaCamera.CityDistance : Mathf.Min(game.view.wantDistance, 260f));
            Close();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && RectTransformUtility.ScreenPointToLocalPointInRectangle(sea, e.position, e.pressEventCamera, out var spot)
                && Mathf.Abs(spot.x) < Wide * 0.5f && Mathf.Abs(spot.y) < High * 0.5f) Go(spot);
        }
    }
}
