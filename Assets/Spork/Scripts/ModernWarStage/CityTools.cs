using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.ModernWarStage
{
    /// What the mouse does in your city: pulling a street, putting up a building, or taking something away. What would happen is
    /// shown where the pointer is, green if it can be done and red if not.
    public class CityTools
    {
        public enum Tool { None, Street, Build, Take }
        public Tool tool { get; private set; }
        public CityKind kind { get; private set; }

        /// What it would cost (or what would come back), and why it can't be done (null: it can).
        public int price { get; private set; }
        public string wrong { get; private set; }
        /// A street is being pulled.
        public bool Pulling { get; private set; }

        readonly ModernWarGame game;
        City City => game.Here;
        Transform ghost;
        Mesh shape;
        bool owned;
        MaterialPropertyBlock block;
        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        static readonly Color Good = new Color(0.72f, 1.15f, 0.72f), Bad = new Color(1.35f, 0.42f, 0.36f), Picked = new Color(1.45f, 0.6f, 0.5f);

        Vector3 pressed, last = Vector3.one * 9999f;
        bool onLand;
        Streets.Street pull;
        (Vector3 at, float yaw) spot;
        City.Building over;
        int overStreet = -1;

        public CityTools(ModernWarGame g) => game = g;

        public void Pick(Tool t, CityKind k = CityKind.Home)
        {
            Cancel();
            if (City.owner != 0) return;
            (tool, kind) = (t, k);
        }

        /// Nothing in the hand any more.
        public void Cancel()
        {
            Drop();
            Unmark();
            tool = Tool.None;
            Pulling = false;
            pull = null;
            wrong = null;
            price = 0;
        }

        void Drop()
        {
            if (ghost != null) CellAssets.Kill(ghost.gameObject);
            if (owned && shape != null) CellAssets.Kill(shape);
            ghost = null;
            shape = null;
            last = Vector3.one * 9999f;
        }

        void Show(Mesh m, bool mine)
        {
            if (owned && shape != null && shape != m) CellAssets.Kill(shape);
            (shape, owned) = (m, mine);
            if (ghost == null)
            {
                ghost = new GameObject("would be").transform;
                ghost.gameObject.AddComponent<MeshFilter>();
                var r = ghost.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = Sea.Look("Works");
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            ghost.GetComponent<MeshFilter>().sharedMesh = m;
        }

        void Paint(Renderer r, Color? c)
        {
            block ??= new MaterialPropertyBlock();
            if (c.HasValue) { block.SetColor(Tint, c.Value); r.SetPropertyBlock(block); }
            else r.SetPropertyBlock(null);
        }

        void Unmark()
        {
            if (over != null && over.body != null && over.growth != null) Paint(over.body.GetComponent<Renderer>(), null);
            over = null;
            overStreet = -1;
        }

        /// The pointer is here now (null: over the sky or a button). ray: from the camera through it.
        public void Point(Vector3? hit, Ray ray)
        {
            onLand = hit.HasValue && City.isle == game.world.At(hit.Value.x, hit.Value.z);
            if (ghost != null) ghost.gameObject.SetActive(onLand && tool != Tool.Take || Pulling);
            if (tool == Tool.None || !hit.HasValue) { if (tool == Tool.Take) Unmark(); return; }
            var p = hit.Value;
            switch (tool)
            {
                case Tool.Street: Street(p); break;
                case Tool.Build: Build(p); break;
                case Tool.Take: Take(p, ray); break;
            }
        }

        /// What you have designed for the kind you are building (null: the usual one).
        HouseDesign Design => game.data.modern.House(kind)?.Chosen;

        string Afford() => game.Shells < price ? $"You need {price - Mathf.FloorToInt(game.Shells)} more shells." : null;

        void Street(Vector3 p)
        {
            if ((p - last).sqrMagnitude < 0.02f) { if (pull != null) { wrong = City.Wrong(pull) ?? Afford(); Paint(ghost.GetComponent<Renderer>(), wrong == null ? Good : Bad); } return; }
            last = p;
            var w = new Works();
            if (!Pulling)
            {
                // Only where it would begin.
                pull = null;
                price = 0;
                var near = City.streets.Nearest(p);
                bool can = near.far < Streets.Catch;
                wrong = can ? null : "Begin in the square or on a street.";
                var at = can && near.far > 0f ? near.on : p;
                w.Of(Craft.Kind.Stone, new Color(0.7f, 0.63f, 0.54f)).Round(Vector3.up * 0.2f, 18, (0f, Streets.Half), (0.12f, Streets.Half * 0.92f));
                Show(w.Build("begin"), true);
                ghost.position = City.streets.On(at);
                Paint(ghost.GetComponent<Renderer>(), can ? Good : Bad);
                return;
            }
            pull = City.streets.Pull(pressed, p);
            if (pull == null) { price = 0; wrong = "Pull it a little further."; ghost.gameObject.SetActive(false); return; }
            price = CityMoney.Street(Streets.Long(pull));
            wrong = City.Wrong(pull) ?? Afford();
            // (A little higher than it will lie, so that it is seen on another street.)
            City.streets.Draw(w, pull, 4, true);
            Show(w.Build("pull"), true);
            ghost.gameObject.SetActive(true);
            ghost.position = City.at + Vector3.up * 0.08f;
            Paint(ghost.GetComponent<Renderer>(), wrong == null ? Good : Bad);
        }

        void Build(Vector3 p)
        {
            price = Design?.Numbers().price ?? CityBuildings.Of(kind).price;
            string why;
            (spot.at, spot.yaw, why) = City.Snap(kind, p);
            wrong = why ?? Afford();
            int next = City.NextLook(kind);
            if (ghost == null || shape == null || shape.name != "ghost " + next) Show(Ghost(next), true);
            ghost.SetPositionAndRotation(new Vector3(spot.at.x, City.Base(kind, spot.at), spot.at.z), Quaternion.Euler(0f, spot.yaw, 0f));
            Paint(ghost.GetComponent<Renderer>(), wrong == null ? Good : Bad);
        }

        Mesh Ghost(int next) => (Design is HouseDesign d ? CityBuildings.Model(d, next) : CityBuildings.Model(kind, next, City.colours)).Build("ghost " + next);

        void Take(Vector3 p, Ray ray)
        {
            // What the pointer is on: a building standing in the way of the ray, or the street under it.
            City.Building best = null;
            float least = float.MaxValue;
            foreach (var b in City.buildings)
                for (float up = 0f; up < b.Info.high; up += b.Info.radius * 0.8f)
                {
                    var m = b.at + Vector3.up * up;
                    float along = Vector3.Dot(m - ray.origin, ray.direction);
                    if (along > 0f && along < least && (ray.GetPoint(along) - m).magnitude < b.Info.radius * 0.85f) (best, least) = (b, along);
                }
            if (best != over) { Unmark(); over = best; if (best?.growth != null) Paint(best.body.GetComponent<Renderer>(), Picked); }
            overStreet = -1;
            price = 0;
            wrong = null;
            if (over != null)
            {
                price = Mathf.FloorToInt(over.Price * CityMoney.Back);
                if (over.kind == CityKind.Hall) wrong = "The city hall stays. It is the heart of the city.";
                return;
            }
            var near = City.streets.Nearest(p);
            if (near.street < 0 || near.far > Streets.Half + 0.4f) return;
            overStreet = near.street;
            price = Mathf.FloorToInt(CityMoney.Street(Streets.Long(City.streets.all[overStreet])) * CityMoney.Back);
            wrong = City.Needed(overStreet);
        }

        /// What would be done, in a few words.
        public string Words()
        {
            switch (tool)
            {
                case Tool.Street:
                    if (!Pulling) return wrong != null && onLand ? wrong : "Press in the square or on a street, and pull a new street out of it.";
                    return wrong ?? $"This costs {price} shells. Let go to build it.";
                case Tool.Build:
                    if (!onLand) return CityBuildings.Of(kind).does;
                    return wrong ?? $"{CityBuildings.Of(kind).name}: {price} shells. Click to build it here.";
                case Tool.Take:
                    if (over != null) return wrong ?? (price > 0 ? $"Click to take away the {over.Info.name.ToLowerInvariant()}. {price} shells come back." : $"Click to take away the {over.Info.name.ToLowerInvariant()}.");
                    if (overStreet >= 0) return wrong ?? $"Click to take away this street. {price} shells come back.";
                    return "Click a building or a street to take it away. Half the shells come back.";
                default: return "";
            }
        }

        public void Press()
        {
            if (!onLand) return;
            if (tool == Tool.Street && wrong == null && !Pulling) { Pulling = true; pressed = last; last = Vector3.one * 9999f; }
            else if (tool == Tool.Build && wrong == null)
            {
                game.Shells -= price;
                game.Placed(City.Put(kind, spot.at, spot.yaw, City.NextLook(kind), 0f, Design));
                // (The next one, if there can be one.)
                if (City.Count(kind) >= CityBuildings.Of(kind).most) Cancel();
            }
            else if (tool == Tool.Take && wrong == null && (over != null || overStreet >= 0))
            {
                game.Shells += price;
                if (over != null) { var b = over; Unmark(); City.Remove(b); game.Gone(b.at, b.Info.radius); }
                else { var way = City.streets.all[overStreet].way; City.Tear(overStreet); overStreet = -1; game.Gone(way[way.Length / 2], 2f); }
            }
        }

        public void Release()
        {
            if (!Pulling) return;
            Pulling = false;
            last = Vector3.one * 9999f;
            // (Why not has been said all the while.)
            if (pull == null || wrong != null) { pull = null; return; }
            game.Shells -= price;
            City.Lay(pull);
            game.Laid(pull);
            pull = null;
        }
    }
}
