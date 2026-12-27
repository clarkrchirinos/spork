using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Choosing vehicles (a click, a box, or a double click for all of the same design) and sending them (a click with the right
    /// button: there, or at what is there). Chosen ones have a ring round them, and over everybody who was hurt is its strength.
    public class VehicleOrders : MonoBehaviour
    {
        public readonly List<Vehicle> picked = new List<Vehicle>();
        /// The box that is being pulled, in dots of the screen; and what the pointer is on.
        public Rect? box { get; private set; }
        public Target hover { get; private set; }
        /// How often somebody was sent (for the lessons).
        public int sent;

        const float DragGap = 8f, DoubleTime = 0.35f, MarkTime = 0.75f;
        public static readonly Color Go = new Color(1.25f, 0.95f, 0.3f), Fight = new Color(1.4f, 0.35f, 0.25f), Fine = new Color(0.45f, 1f, 0.6f), Theirs = new Color(1.2f, 0.4f, 0.3f);

        ModernWarGame game;
        Vector2 pressedAt;
        bool pressed;
        Vehicle last;
        float lastClick = -9f, clock, markAge = 9f;
        Transform mark;
        Vector3 markAt;
        readonly List<Transform> rings = new List<Transform>(), bars = new List<Transform>();

        public static VehicleOrders Make(ModernWarGame g)
        {
            var o = new GameObject("Vehicle orders").AddComponent<VehicleOrders>();
            o.game = g;
            return o;
        }

        float Dots => game.cam.pixelHeight / 900f;

        // ---------- What is under the pointer ----------

        /// The vehicle, tower or hall of theirs a ray meets first. yours: only your vehicles; otherwise only theirs.
        public Target Under(Ray ray, bool yours)
        {
            float ground = game.world.Under(ray, out var hit) ? (hit - ray.origin).magnitude : 3000f, least = float.MaxValue;
            Target best = null;
            foreach (var t in game.fleet.Targets())
            {
                if (!t.Stands || t.side == 0 != yours || yours && !(t is Vehicle) || t is Vehicle && (t.calm || t.helps) || t.helps) continue;
                float step = t is Fort ? 2f : 9f;
                for (float up = 0.9f; up < t.High; up += step)
                {
                    var m = t.At + Vector3.up * up;
                    float along = Vector3.Dot(m - ray.origin, ray.direction), r = Mathf.Max(t.Room * 1.35f, along * 0.017f);
                    if (along <= 0f || along > ground + r + 2f) continue;
                    float off = (ray.GetPoint(along) - m).magnitude;
                    if (off < r && along + off < least) (least, best) = (along + off, t);
                }
            }
            return best;
        }

        // ---------- The mouse ----------

        /// The pointer is here. over: on a button.
        public void Point(Ray ray, bool over) => hover = over || pressed ? null : Under(ray, true) ?? (picked.Count > 0 ? Under(ray, false) : null);

        public void Press(Vector2 at) => (pressed, pressedAt) = (true, at);

        public void Drag(Vector2 at)
        {
            if (!pressed) return;
            if (box.HasValue || (at - pressedAt).magnitude > DragGap * Dots) box = Rect.MinMaxRect(Mathf.Min(at.x, pressedAt.x), Mathf.Min(at.y, pressedAt.y), Mathf.Max(at.x, pressedAt.x), Mathf.Max(at.y, pressedAt.y));
        }

        public void Release(Vector2 at, bool add)
        {
            if (!pressed) return;
            Drag(at);
            if (box.HasValue) Box(box.Value, add); else Click(game.cam.ScreenPointToRay(at), add);
            LetGo();
        }

        public void LetGo() => (pressed, box) = (false, null);

        public void Click(Ray ray, bool add = false)
        {
            var v = Under(ray, true) as Vehicle;
            if (v == null && !add && game.yard != null && game.yard.Button != null && !game.data.modern.ended && game.yard.Under(ray)) { game.hud.card.Close(); game.yard.Act(); return; }
            // (A click on somebody else's city tells about it.)
            if (v == null && !add)
            {
                var town = Under(ray, false) is Fort f ? game.towns.Of(f) : game.world.Under(ray, out var hit) ? CityAt(hit) : null;
                if (town != null && town.Owner > 0) game.hud.card.Open(town); else game.hud.card.Close();
            }
            bool twice = v != null && v == last && clock - lastClick <= DoubleTime;
            (last, lastClick) = (v, clock);
            if (add) { if (v != null && !picked.Remove(v)) picked.Add(v); return; }
            picked.Clear();
            if (v == null) return;
            if (!twice) { picked.Add(v); return; }
            string same = JsonUtility.ToJson(v.design);
            foreach (var o in game.fleet.yours) if (InView(o) && JsonUtility.ToJson(o.design) == same) picked.Add(o);
        }

        bool InView(Vehicle v) { var p = game.cam.WorldToViewportPoint(v.Middle); return p.z > 0f && p.x >= 0f && p.x <= 1f && p.y >= 0f && p.y <= 1f; }

        public void Box(Rect r, bool add = false)
        {
            if (!add) picked.Clear();
            foreach (var v in game.fleet.yours) { var p = game.cam.WorldToScreenPoint(v.Middle); if (p.z > 0f && r.Contains((Vector2)p) && !picked.Contains(v)) picked.Add(v); }
        }

        /// The right button was clicked. False: nobody is chosen, so nothing happened.
        public bool Right(Ray ray)
        {
            if (picked.Count == 0) return false;
            var foe = Under(ray, false);
            bool land = game.world.Under(ray, out var hit);
            // (A city there is peace with is visited. Its houses belong to it, too.)
            var town = foe is Fort f ? game.towns.Of(f) : foe == null && land ? CityAt(hit) : null;
            if (town != null && town.Owner > 0 && !game.civs.War(town.Owner))
            {
                if (game.civs.Come(picked, town)) { Mark(town.At, false); return true; }
                Attack(game.towns.HallOf(town));
                return true;
            }
            if (foe != null) { Attack(foe); return true; }
            if (!land) return true;
            if (game.civs.FreeAt(hit) is PretendWorld.City free) { game.civs.Settle(picked, free); Mark(free.at, false); return true; }
            SendTo(hit);
            return true;
        }

        /// The city whose houses are there; null: none.
        public Town CityAt(Vector3 p) => game.towns.all.Find(t => new Vector2(t.At.x - p.x, t.At.z - p.z).magnitude < (t.place.rings == 1 ? 20f : 31f));

        public void Attack(Target t)
        {
            game.civs.Forget(picked);
            game.fleet.Attack(picked, t);
            if (picked.Exists(v => v.cross != null && v.aboard == null)) Over();
            Mark(t.At, true);
        }

        public void SendTo(Vector3 to)
        {
            game.civs.Forget(picked);
            float off = game.fleet.Send(picked, to);
            if (picked.Exists(v => v.cross != null && v.aboard == null)) Over();
            else if (off > 12f) game.hud.events.Add("They can't get up there. They go as near as they can. Legs, tracks or a spring climb better.", 8f);
            // (For those who go over the sea the mark is where they are going in the end.)
            Mark(picked[0].cross?.goal ?? picked[0].goal, false);
        }

        void Over() => game.hud.events.Add(game.fleet.Stranded ? "That is over the sea. They drive to the beach and wait there. A boat with a <b>deck</b> would fetch them by itself: build one in the harbor." : "That is over the sea. They drive to the beach, and a boat with a deck fetches them.", 9f);

        public void Stop() { game.civs.Forget(picked); game.fleet.Stop(picked); }
        public void Mend() { if (picked.Count > 0) { game.civs.Forget(picked); game.fleet.Home(picked); Mark(picked[0].goal, false); } }

        void Mark(Vector3 at, bool fight)
        {
            sent++;
            (markAt, markAge) = (at, 0f);
            if (mark == null) mark = Ring("goal");
            CellAssets.Tint(mark.GetComponent<Renderer>(), fight ? Fight : Go);
            game.look.puffs.Burst(at, 0.4f, 7, 1.4f, 0.6f, 0.25f, LandLook.Dust(at, 0.4f));
        }

        // ---------- Groups ----------

        /// Control and a number: the chosen ones are this group from now on.
        public void Keep(int number) { foreach (var v in game.fleet.yours) if (v.group == number) v.group = 0; foreach (var v in picked) v.group = number; game.autoSave.Soon(); }
        /// The number alone chooses them; pressed again it looks at them.
        public void Call(int number)
        {
            var who = game.fleet.yours.FindAll(v => v.group == number);
            if (who.Count == 0) return;
            if (who.Count == picked.Count && who.TrueForAll(picked.Contains)) { game.view.LookAt(who.Aggregate(Vector3.zero, (a, v) => a + v.at) / who.Count, Mathf.Min(game.view.wantDistance, 60f)); return; }
            picked.Clear();
            picked.AddRange(who);
        }

        public void Forget(Vehicle v) { picked.Remove(v); if (hover == v) hover = null; if (last == v) last = null; }

        /// What can be done now, in a few words.
        public string Words()
        {
            if (picked.Count == 0) return hover is Vehicle v ? v.design.name : "";
            if (hover is Fort calm && calm.calm) return $"{game.towns.Of(calm)?.Name}. Right click: a boat with a deck trades, horns and baskets make friends.";
            if (hover != null && hover.side != 0) return hover is Fort f ? f.tower ? "Right click to attack the tower." : "Right click to attack the city hall." : "Right click to attack it.";
            int boats = picked.FindAll(v => v.Boat).Count, air = picked.FindAll(v => v.Air).Count, land = picked.Count - boats - air;
            var parts = new List<string>();
            if (air > 0) parts.Add(air + " aircraft");
            if (boats > 0) parts.Add(boats + (boats > 1 ? " boats" : " boat"));
            if (land > 0) parts.Add(land + (land > 1 ? " vehicles" : " vehicle"));
            string many = picked.Count == 1 ? picked[0].design.name : parts.Count < 3 ? string.Join(" and ", parts) : $"{parts[0]}, {parts[1]} and {parts[2]}";
            if (picked.Count == 1 && game.civs.Of(picked[0]) is Civs.Errand busy) return $"{many} {game.civs.Words(busy)}.";
            return $"{many}: right click where to go, or on what to attack.";
        }

        // ---------- Rings and bars ----------

        static Mesh RingMesh => MeshKit.CachedMesh("vehicle ring", () =>
        {
            const int n = 48;
            var v = new Vector3[n * 2];
            var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                (v[i * 2], v[i * 2 + 1]) = (d * 0.92f, d);
                int p = i * 2, q = (i + 1) % n * 2;
                t.AddRange(new[] { p, q, p + 1, q, q + 1, p + 1 });
            }
            var m = new Mesh { vertices = v, triangles = t.ToArray() };
            m.RecalculateNormals();
            return m;
        });
        static Mesh Card => MeshKit.CachedMesh("strength card", () => { var m = new Mesh { vertices = new[] { new Vector3(0f, -0.5f), new Vector3(0f, 0.5f), new Vector3(1f, 0.5f), new Vector3(1f, -0.5f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; m.RecalculateNormals(); return m; });

        Transform Piece(string what, Mesh m, Transform under)
        {
            var go = new GameObject(what);
            go.transform.SetParent(under, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.glow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        Transform Ring(string what) { var t = Piece(what, RingMesh, transform); CellAssets.Tint(t.GetComponent<Renderer>(), Go); return t; }

        static void Lay(Transform ring, Vector3 at, Quaternion turn, float size) { ring.SetPositionAndRotation(at + turn * Vector3.up * 0.14f, turn); ring.localScale = Vector3.one * size; }

        public void Step(float dt)
        {
            clock += dt;
            picked.RemoveAll(v => !v.Alive);
            while (rings.Count < picked.Count) rings.Add(Ring("ring"));
            for (int i = 0; i < rings.Count; i++)
            {
                bool on = i < picked.Count && picked[i].aboard == null;
                if (rings[i].gameObject.activeSelf != on) rings[i].gameObject.SetActive(on);
                if (on) Lay(rings[i], picked[i].at, picked[i].Land || picked[i].down ? picked[i].body.transform.rotation : Quaternion.identity, (picked[i].Boat ? 7f : picked[i].Air ? 4f : 2.75f) + 0.04f * Mathf.Sin(clock * 4f));
            }
            if (mark != null)
            {
                markAge += dt;
                bool show = markAge < MarkTime;
                if (mark.gameObject.activeSelf != show) mark.gameObject.SetActive(show);
                if (show) { float k = 1f - markAge / MarkTime; Lay(mark, markAt, Quaternion.identity, Mathf.Lerp(0.4f, 3.2f, k * k)); }
            }
            Bars();
        }

        /// Its strength over everybody chosen, pointed at, or hurt.
        void Bars()
        {
            int n = 0;
            var turn = game.cam.transform.rotation;
            foreach (var t in game.fleet.Targets())
            {
                if (!t.Stands || t.strength > t.most * 0.995f && t != hover && !(t is Vehicle v && picked.Contains(v))) continue;
                var at = t.At + Vector3.up * t.High;
                float far = (at - game.cam.transform.position).magnitude;
                if (far > 420f) continue;
                if (n == bars.Count)
                {
                    var b = new GameObject("strength").transform;
                    b.SetParent(transform, false);
                    CellAssets.Tint(Piece("well", Card, b).GetComponent<Renderer>(), new Color(0.07f, 0.04f, 0.05f));
                    Piece("left", Card, b);
                    bars.Add(b);
                }
                var bar = bars[n++];
                bar.gameObject.SetActive(true);
                bar.SetPositionAndRotation(at, turn);
                float s = Mathf.Max(1f, far * 0.019f), wide = t is Fort || t is Vehicle { Boat: true } ? 3f : 2f;
                bar.localScale = Vector3.one * s;
                Transform well = bar.GetChild(0), left = bar.GetChild(1);
                (well.localPosition, well.localScale) = (new Vector3(-wide * 0.5f - 0.04f, 0f, 0.02f), new Vector3(wide + 0.08f, 0.26f, 1f));
                float k = Mathf.Clamp01(t.strength / t.most);
                (left.localPosition, left.localScale) = (new Vector3(-wide * 0.5f, 0f, 0f), new Vector3(wide * k, 0.18f, 1f));
                CellAssets.Tint(left.GetComponent<Renderer>(), t.Team == 0 ? Color.Lerp(new Color(1f, 0.55f, 0.2f), Fine, Mathf.InverseLerp(0.25f, 0.6f, k)) : Theirs);
            }
            for (int i = n; i < bars.Count; i++) if (bars[i].gameObject.activeSelf) bars[i].gameObject.SetActive(false);
        }
    }
}
