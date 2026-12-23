using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.TribeStage
{
    /// The mouse. Left: picks your members (a click, a box, or a double click for everyone with the same job), and with somebody
    /// picked sends them where you click. Right: turns the view while dragged (see TribeStageGame); a short click lets go of
    /// whoever is picked, or stops placing a building. Picked ones have a ring at their feet.
    public class Orders : MonoBehaviour
    {
        public readonly List<Member> picked = new List<Member>();
        /// The box being dragged, in screen dots (null if none is).
        public Rect? box;
        /// What the pointer is on that whoever is picked could work at (null: nothing).
        public Worksite hover;
        /// The enemy the pointer is on (with somebody picked).
        public Member hoverFoe;
        TribeStageGame game;
        Vector2 pressedAt;
        bool pressed;
        /// The right button went down here, and hasn't moved since.
        Vector2? rightAt;
        Member lastClicked;
        float lastClick = -9f, clock;

        readonly List<Transform> rings = new List<Transform>();
        Transform mark;
        float markAge = 9f;

        /// A press moved this far (on a screen 900 dots high) is a box; two clicks within this time are a double click.
        public const float DragGap = 8f, DoubleTime = 0.35f;
        /// How near to a member a click has to be (900 dots high too), however small it looks.
        public const float ClickReach = 20f;
        /// How far from where you clicked they may go instead, if nobody can stand just there.
        public const float SnapReach = 12f;
        const float MarkTime = 0.7f;
        public static readonly Color RingColor = new Color(1.25f, 0.95f, 0.3f);

        float Dots => game.view.Cam.pixelHeight / 900f;

        public void Init(TribeStageGame g) => game = g;

        // ---------- Picking ----------

        /// The member of yours at a spot on the screen, or null.
        public Member At(Vector2 screen)
        {
            var cam = game.view.Cam;
            Member best = null;
            float bestD = float.MaxValue;
            foreach (var m in game.home.members)
            {
                // (A chief that is getting well is left in peace.)
                if (!m.Fit) continue;
                var p = cam.WorldToScreenPoint(m.Middle);
                if (p.z <= 0f) continue;
                float wide = (cam.WorldToScreenPoint(m.Middle + cam.transform.right * Mathf.Max(m.Radius, m.Height * 0.5f)) - p).magnitude;
                float d = ((Vector2)p - screen).magnitude;
                if (d > Mathf.Max(ClickReach * Dots, wide * 1.15f) || d >= bestD) continue;
                bestD = d;
                best = m;
            }
            return best;
        }

        /// Is the thinking stone at this spot on the screen (with none of yours before it)?
        public bool OnStone(Vector2 screen)
        {
            if (!game.home.stone.Built) return false;
            var ray = game.view.Cam.ScreenPointToRay(screen);
            var site = game.home.stone.site;
            float along = Vector3.Dot(site.middle - ray.origin, ray.direction);
            if (along <= 0f || (ray.GetPoint(along) - site.middle).magnitude > Mathf.Max(site.size, along * 0.02f)) return false;
            return At(screen) == null && (!LandCamera.GroundUnder(ray, out var ground) || (ground - ray.origin).magnitude > along - site.size);
        }

        /// The finished hut for work at this spot on the screen (with none of yours before it), or null.
        public Building HutAt(Vector2 screen)
        {
            var ray = game.view.Cam.ScreenPointToRay(screen);
            float ground = LandCamera.GroundUnder(ray, out var hit) ? (hit - ray.origin).magnitude : 600f, best = float.MaxValue;
            Building found = null;
            foreach (var b in game.home.buildings)
            {
                if (!b.Done || !WorkHuts.Is(b.kind)) continue;
                var middle = b.at + Vector3.up * 1.5f;
                float along = Vector3.Dot(middle - ray.origin, ray.direction), r = Mathf.Max(Buildings.Of(b.kind).radius, along * 0.02f);
                if (along <= 0f || along >= best || along > ground + r || (ray.GetPoint(along) - middle).magnitude > r) continue;
                best = along;
                found = b;
            }
            return found != null && At(screen) == null ? found : null;
        }

        /// Is the fire of your village at this spot on the screen (with none of yours before it)?
        public bool OnFire(Vector2 screen)
        {
            if (!game.home.HasFire) return false;
            var ray = game.view.Cam.ScreenPointToRay(screen);
            var middle = game.home.at + Vector3.up * 0.8f;
            float along = Vector3.Dot(middle - ray.origin, ray.direction);
            if (along <= 0f || (ray.GetPoint(along) - middle).magnitude > Mathf.Max(1.35f, along * 0.02f)) return false;
            // (Somebody behind the fire doesn't count.)
            return !(At(screen) is Member m) || Vector3.Dot(m.Middle - ray.origin, ray.direction) > along;
        }

        /// How often somebody was sent somewhere (the tutorial looks at it).
        public int sent;

        /// Everyone picked goes to this hut and gets its job there. How many went.
        public int SendForJob(Building hut)
        {
            var job = WorkHuts.JobOf(hut.kind);
            string name = job.ToString().ToLowerInvariant();
            var who = picked.FindAll(m => !m.chief && m.grown >= 1f && m.Fit);
            if (picked.Count == 0) { game.hud.Toast("Pick some members first, then click the hut: they become " + name + "s.", 5f); return 0; }
            if (who.Count == 0) { game.hud.Toast(picked.Exists(m => m.chief) ? "A chief has no job. Pick some of the others." : "They are too young for a job.", 4f); return 0; }
            who.RemoveAll(m => m.job == job && !m.becoming.HasValue);
            if (who.Count == 0) { game.hud.Toast(picked.Count == 1 ? "It is a " + name + " already." : "They are " + name + "s already.", 3f); return 0; }
            Vector3 front = hut.model.rotation * Vector3.forward, side = hut.model.rotation * Vector3.right;
            for (int i = 0; i < who.Count; i++)
            {
                // (Side by side in front of the door, and more rows behind them.)
                var door = hut.at + front * (Buildings.Of(hut.kind).radius + 0.9f + i / 4 * 1.5f) + side * ((i % 4 + 1) / 2 * (i % 2 == 0 ? 1.3f : -1.3f));
                who[i].FetchJob(game.finder.Snap(door, 4f, out var spot) ? spot : hut.at, job);
            }
            Mark(OnGround(hut.at + front * (Buildings.Of(hut.kind).radius + 0.9f)));
            game.sounds.Speak(who[0]);
            game.hud.Toast(who.Count == 1 ? "One goes to the hut and becomes a " + name + "." : who.Count + " go to the hut and become " + name + "s.", 4f);
            return who.Count;
        }

        static Vector3 OnGround(Vector3 p) => new Vector3(p.x, Island.Height(p.x, p.z), p.z);

        /// The hut for work the pointer is on (null: none).
        public Building overHut;
        /// Is the pointer on the thinking stone, or on the fire?
        public bool overStone, overFire;

        /// A left click. On a member of yours: picks it (add: with Shift, so the others stay picked, or this one is let go); the
        /// second on the same one in a short time picks everyone in view with its job. On the thinking stone or a village of
        /// strangers: opens its page or card. Anywhere else: whoever is picked goes there, or does the work there.
        public void Click(Vector2 screen, bool add = false)
        {
            if (!add && OnFire(screen)) { lastClicked = null; game.party.Click(); return; }
            var m = At(screen);
            bool twice = m != null && m == lastClicked && clock - lastClick <= DoubleTime;
            lastClicked = m;
            lastClick = clock;
            if (add)
            {
                if (m != null && !picked.Remove(m)) picked.Add(m);
                lastClicked = null;
                return;
            }
            if (m == null)
            {
                var ray = game.view.Cam.ScreenPointToRay(screen);
                // An enemy, or the village of a tribe that is angry already: they go for it.
                if (picked.Count > 0)
                {
                    var foe = game.fights.Under(ray);
                    if (foe != null && foe.Wild) { if (game.fights.Attack(foe) > 0) Mark(foe.Position); return; }
                    var angry = foe != null ? foe.village.tribe : game.strangers.Under(ray);
                    if (angry != null && (foe != null || angry.Angry) && game.fights.Attack(angry, foe) > 0)
                    {
                        Mark(foe != null ? foe.Position : angry.at);
                        return;
                    }
                }
                if (OnStone(screen)) { game.OpenIdeas(); return; }
                if (HutAt(screen) is Building hut) { SendForJob(hut); return; }
                var site = picked.Count > 0 ? WorkAt(screen) : null;
                var tribe = site?.tribe == null ? game.strangers.Under(game.view.Cam.ScreenPointToRay(screen)) : null;
                if (tribe != null) game.hud.strangers.Show(tribe);
                else if (picked.Count > 0) Send(screen);
                return;
            }
            picked.Clear();
            game.sounds.Speak(m);
            if (!twice || m.chief) { picked.Add(m); return; }
            foreach (var o in game.home.members)
                if (!o.chief && o.Fit && o.job == m.job && InView(o)) picked.Add(o);
        }

        bool InView(Member m)
        {
            var v = game.view.Cam.WorldToViewportPoint(m.Middle);
            return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }

        /// Everyone of yours inside a box on the screen.
        public void PickBox(Rect r, bool add = false)
        {
            if (!add) picked.Clear();
            foreach (var m in game.home.members)
            {
                var p = game.view.Cam.WorldToScreenPoint(m.Middle);
                if (p.z > 0f && r.Contains((Vector2)p) && m.Fit && !picked.Contains(m)) picked.Add(m);
            }
            if (picked.Count > 0) game.sounds.Speak(picked[0]);
        }

        public void Drop() => picked.Clear();

        // ---------- Sending ----------

        /// What there is to work at under a spot on the screen, or null.
        public Worksite WorkAt(Vector2 screen) => game.sites.Under(game.view.Cam.ScreenPointToRay(screen));

        /// A short click with the right button: stops placing a building, or lets go of whoever is picked.
        public void RightClick()
        {
            if (game.buildings.placing.HasValue) game.buildings.Cancel();
            else Drop();
        }

        /// To a spot on the ground: everyone picked goes there. On something to work at: they do that. False if nobody can.
        public bool Send(Vector2 screen)
        {
            if (picked.Count == 0) return false;
            var site = WorkAt(screen);
            if (site != null && SendToWork(site)) return true;
            if (LandCamera.GroundUnder(game.view.Cam.ScreenPointToRay(screen), out var at) && SendTo(at)) return true;
            game.hud.Toast("They can't get there on foot.");
            return false;
        }

        /// Everyone picked works at this once (or at others like it close by, where there is room for only one). Young ones only
        /// come along.
        public bool SendToWork(Worksite site)
        {
            int sent = 0;
            var at = site.At;
            // Your word goes before whoever was on its way there by itself.
            if (site.taken != null && !picked.Contains(site.taken)) site.taken.Order(site.taken.Position);
            foreach (var m in picked)
            {
                if (m.grown < 1f) continue;
                var s = site;
                if (!s.Free(m) || !game.sites.Spot(s, m, out var spot)) s = game.sites.Like(site, m, out spot);
                if (s == null) continue;
                m.OrderWork(s, spot);
                sent++;
            }
            if (sent > 0) { this.sent++; Mark(new Vector3(at.x, Island.Height(at.x, at.z), at.z)); game.sounds.Speak(picked[0]); }
            return sent > 0;
        }

        /// Sends everyone picked to a place; they spread out round it.
        public bool SendTo(Vector3 at)
        {
            if (picked.Count == 0 || !game.finder.Snap(at, SnapReach, out at)) return false;
            float gap = 0f;
            foreach (var m in picked) gap = Mathf.Max(gap, m.Radius * 2.3f);
            for (int i = 0; i < picked.Count; i++)
            {
                // Like the seeds of a sunflower: the first in the middle, the others evenly round it.
                float a = i * 2.39996f, r = gap * Mathf.Sqrt(i);
                var spot = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                picked[i].Order(game.finder.Snap(spot, 4f, out spot) ? spot : at);
            }
            Mark(at);
            sent++;
            game.sounds.Speak(picked[0]);
            return true;
        }

        // ---------- The mouse ----------

        public void ReadMouse(Mouse mouse, bool overUi)
        {
            var at = mouse.position.ReadValue();
            hover = null;
            hoverFoe = null;
            ReadRight(mouse.rightButton.wasPressedThisFrame && !overUi, mouse.rightButton.isPressed, at);
            overStone = !overUi && !pressed && !game.buildings.placing.HasValue && OnStone(at);
            overFire = !overUi && !pressed && !overStone && !game.buildings.placing.HasValue && OnFire(at);
            overHut = overUi || pressed || overStone || overFire || game.buildings.placing.HasValue ? null : HutAt(at);
            if (game.buildings.placing.HasValue)
            {
                // Placing a building: a click puts it down.
                LetGo();
                game.buildings.Point(at);
                if (overUi) return;
                if (mouse.leftButton.wasPressedThisFrame) game.buildings.Drop();
                return;
            }
            bool add = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            if (picked.Count > 0 && !overUi && !pressed && (hoverFoe = game.fights.Under(game.view.Cam.ScreenPointToRay(at))) == null) hover = WorkAt(at);
            if (mouse.leftButton.wasPressedThisFrame && !overUi) { pressed = true; pressedAt = at; }
            if (pressed)
            {
                bool dragged = box.HasValue || (at - pressedAt).magnitude > DragGap * Dots;
                box = dragged ? Rect.MinMaxRect(Mathf.Min(at.x, pressedAt.x), Mathf.Min(at.y, pressedAt.y), Mathf.Max(at.x, pressedAt.x), Mathf.Max(at.y, pressedAt.y)) : (Rect?)null;
                if (!mouse.leftButton.isPressed)
                {
                    if (box.HasValue) PickBox(box.Value, add);
                    else Click(at, add);
                    LetGo();
                }
            }
        }

        /// The right button: a click if it comes up again near where it went down (otherwise it was a drag that turned the view).
        public void ReadRight(bool down, bool held, Vector2 at)
        {
            if (down) rightAt = at;
            if (!rightAt.HasValue) return;
            if ((at - rightAt.Value).magnitude > DragGap * Dots) rightAt = null;
            else if (!held) { rightAt = null; RightClick(); }
        }

        /// Forgets a press that was under way (the pause panel opened).
        public void LetGo()
        {
            pressed = false;
            rightAt = null;
            box = null;
        }

        // ---------- Rings ----------

        static Mesh Ring => MeshKit.CachedMesh("pickRing", () =>
        {
            const int n = 36;
            var v = new Vector3[n * 2];
            var up = new Vector3[n * 2];
            var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * 0.86f;
                v[i * 2 + 1] = d;
                up[i * 2] = up[i * 2 + 1] = Vector3.up;
                int a0 = i * 2, b0 = (i + 1) % n * 2;
                (t[i * 6], t[i * 6 + 1], t[i * 6 + 2]) = (a0, b0, a0 + 1);
                (t[i * 6 + 3], t[i * 6 + 4], t[i * 6 + 5]) = (b0, b0 + 1, a0 + 1);
            }
            return new Mesh { vertices = v, normals = up, triangles = t };
        });

        Transform NewRing(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Ring;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.glow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CellAssets.Tint(r, RingColor);
            return go.transform;
        }

        /// The spot last clicked, while its rings still show.
        public Vector3? MarkAt => mark != null && markAge < MarkTime ? markAt : (Vector3?)null;
        Vector3 markAt;
        Transform ripple;

        void Mark(Vector3 at)
        {
            if (mark == null) { mark = NewRing("goal"); ripple = NewRing("ripple"); }
            markAge = 0f;
            markAt = at;
            Lay(mark, at, 2.2f);
            Lay(ripple, at, 0.3f);
            game.look.puffs.Burst(at, 0.3f, 7, 1.3f, 0.6f, 0.2f, LandLook.Dust(at, 0.4f));
        }

        /// Lays a ring on the ground, tilted with it.
        void Lay(Transform ring, Vector3 at, float radius)
        {
            var up = game.finder.OnBridge(at.x, at.z, out _) ? Vector3.up : Island.Normal(at.x, at.z);
            ring.SetPositionAndRotation(at + up * 0.12f, Quaternion.FromToRotation(Vector3.up, up));
            ring.localScale = Vector3.one * radius;
        }

        readonly List<Member> ringOf = new List<Member>();
        readonly List<float> ringAge = new List<float>();

        public void Step(float dt)
        {
            clock += dt;
            while (rings.Count < picked.Count) { rings.Add(NewRing("ring")); ringOf.Add(null); ringAge.Add(0f); }
            for (int i = 0; i < rings.Count; i++)
            {
                bool on = i < picked.Count;
                if (rings[i].gameObject.activeSelf != on) rings[i].gameObject.SetActive(on);
                if (!on) { ringOf[i] = null; continue; }
                // A new one swings in from wide.
                if (ringOf[i] != picked[i]) { ringOf[i] = picked[i]; ringAge[i] = 0f; }
                ringAge[i] += dt;
                float swing = 1f + 0.7f * Mathf.Exp(-9f * ringAge[i]) * Mathf.Cos(ringAge[i] * 13f) + 0.025f * Mathf.Sin(clock * 4f);
                Lay(rings[i], picked[i].Position, (picked[i].Radius * 1.5f + 0.1f) * swing);
            }
            if (mark == null) return;
            markAge += dt;
            bool show = markAge < MarkTime;
            if (mark.gameObject.activeSelf != show) mark.gameObject.SetActive(show);
            if (ripple.gameObject.activeSelf != show) ripple.gameObject.SetActive(show);
            if (!show) return;
            // One ring closes in on the spot while another spreads out from it, getting thinner.
            float k = markAge / MarkTime, o = 1f - (1f - k) * (1f - k);
            mark.localScale = Vector3.one * Mathf.Lerp(2.2f, 0.25f, o);
            ripple.localScale = new Vector3(1f, 1f, 1f) * Mathf.Lerp(0.3f, 2.6f, o);
            CellAssets.Tint(ripple.GetComponent<Renderer>(), Color.Lerp(RingColor, Island.GroundColor(markAt.x, markAt.z), k * k));
        }
    }
}
