using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The gun before your eyes, and the chief's own limbs on it: its arms; without arms its front feet; with neither, the gun is
    /// strapped to its shoulder. The limbs are those of a second body, of which nothing else is drawn.
    public class GunHands : MonoBehaviour
    {
        public enum Grip { Arms, FrontFeet, Shoulder }
        public Grip grip;
        public CreatureBody body;
        public Transform gun;
        /// The gun you built.
        public GunBody model;
        public Transform muzzle => model.muzzle;
        Transform handle => model.handle;
        Transform front => model.front;
        WarStageGame game;
        readonly Transform[] arms = new Transform[2];
        CreatureLeg[] feet;
        Vector3 middle, shoulder;
        float size, clock, near;
        /// How far beside the middle the shoulder of the limb that punches is.
        float aside;
        Light flash;
        /// Your fist, and what it takes the place of while it is out.
        public Transform fist, forearm;
        readonly List<Renderer> open = new List<Renderer>();
        bool clenched;
        Vector3 swing;
        Quaternion was = Quaternion.identity;

        /// Where the two hands are now and where they should be (right, left), for the checks.
        public (Vector3 hand, Vector3 place) Hold(int i)
        {
            var place = i == 0 ? handle.position : LeftPlace;
            if (grip == Grip.Shoulder) return (place, place);
            return (grip == Grip.Arms ? arms[i].Find("hand").position : body.LegJoints(feet[i].uid).foot, place);
        }

        static void Part(Transform parent, string name, Color c, System.Action<MeshKit.Builder> build, Material mat = null) => Village.Piece(parent, name, MeshKit.Cached("first gun " + name, build), mat != null ? mat : CellAssets.part, c);

        public void Init(WarStageGame g)
        {
            game = g;
            model = new GameObject("gun").AddComponent<GunBody>();
            gun = model.transform;
            gun.SetParent(transform, false);
            MakeLimbs(g.data.war.chief);
            // The light of a shot on everything near it.
            flash = new GameObject("flash").AddComponent<Light>();
            flash.type = LightType.Point;
            flash.transform.SetParent(transform, false);
            flash.color = new Color(1f, 0.72f, 0.36f);
            flash.range = 14f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
            SetGun(g.data.war.Gun);
        }

        /// The gun you carry now.
        public void SetGun(GunDesign d)
        {
            model.Build(d);
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void MakeLimbs(CreatureDesign d)
        {
            var go = new GameObject("limbs");
            go.transform.SetParent(transform, false);
            body = go.AddComponent<CreatureBody>();
            body.Build(d);
            foreach (var p in d.parts)
                if (CreaturePartCatalog.Get(p.id)?.grab == true && Mathf.Abs(Mathf.DeltaAngle(0f, p.around)) is > 5f and < 175f)
                {
                    int k = Mathf.DeltaAngle(0f, p.around) > 0f ? 0 : 1;
                    if (arms[k] == null) arms[k] = body.PartModel(p.uid).Find("swing");
                }
            var pairs = d.legs.Where(l => !l.Left && d.FindLeg(l.pairUid) != null).OrderByDescending(l => l.along).ToList();
            var keep = new List<Transform>();
            body.Animate(0f);
            var t = body.transform;
            if (arms[0] != null && arms[1] != null)
            {
                grip = Grip.Arms;
                shoulder = arms[1].localPosition;
                keep.AddRange(arms);
                middle = t.InverseTransformPoint((arms[0].position + arms[1].position) * 0.5f);
                size = 0.56f / Mathf.Max(0.05f, Vector3.Distance(arms[0].position, arms[0].Find("hand").position));
            }
            else if (pairs.Count >= 2)
            {
                grip = Grip.FrontFeet;
                feet = new[] { pairs[0], d.FindLeg(pairs[0].pairUid) };
                foreach (var l in feet) { var parts = body.LegModels(l.uid).ToList(); Trimmings.Wrap(parts[2], game.Colour); keep.AddRange(parts); }
                middle = t.InverseTransformPoint((body.LegJoints(feet[0].uid).hip + body.LegJoints(feet[1].uid).hip) * 0.5f);
                aside = t.InverseTransformPoint(body.LegJoints(feet[1].uid).hip).x - middle.x;
                size = 0.72f / Mathf.Max(0.05f, feet[0].Reach);
                body.holds = l =>
                {
                    int i = l.uid == feet[0].uid ? 0 : l.uid == feet[1].uid ? 1 : -1;
                    if (i < 0) return null;
                    // (The sole lies against the gun.)
                    return (i == 0 ? handle.position : LeftPlace, transform.rotation * (i == 0 ? Quaternion.Euler(-20f, 0f, 62f) : Quaternion.Slerp(Quaternion.Euler(-10f, 0f, -58f), Quaternion.Euler(-78f, 0f, -12f), Strike * 1.4f)));
                };
            }
            else
            {
                grip = Grip.Shoulder;
                Strap(game.Colour);
            }
            size = Mathf.Clamp(size, 0.25f, 1.6f);
            t.localScale = Vector3.one * size;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = keep.Exists(k => r.transform.IsChildOf(k));
            var limb = grip == Grip.Arms ? new List<Transform> { arms[1] } : grip == Grip.FrontFeet ? body.LegModels(feet[1].uid).ToList() : new List<Transform>();
            open.AddRange(limb.SelectMany(l => l.GetComponentsInChildren<Renderer>(true)).Where(r => r.enabled).Distinct());
            var skin = Color.Lerp(d.bodyColor, Color.white, 0.06f);
            fist = Fist.Make(transform, skin);
            forearm = Fist.Arm(transform, skin, game.Colour);
            fist.gameObject.SetActive(false);
            forearm.gameObject.SetActive(false);
        }

        /// A cushion under the gun and straps that hold it on.
        void Strap(Color colour)
        {
            Part(gun, "hide", new Color(0.72f, 0.52f, 0.36f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, -0.1f, 0.03f), Vector3.zero, new Vector3(0.12f, 0.085f, 0.2f)), 20, 10));
            Part(gun, "painted band", colour, b =>
            {
                foreach (float z in new[] { 0.045f, 0.12f, 0.185f })
                    for (int i = 0; i < 3; i++) StrangerHuts.Bent(b, 28, 0.01f, t => new Vector3(Mathf.Cos(t * StrangerHuts.Whole) * (0.05f + 0.085f * Mathf.Clamp01(-Mathf.Sin(t * StrangerHuts.Whole) + 0.4f)), -0.03f + Mathf.Sin(t * StrangerHuts.Whole) * 0.148f, z + i * 0.015f));
            });
        }

        // ---------- Every moment ----------

        /// Loading: the front hand leaves the gun and fills in new powder.
        float LeftAway
        {
            get
            {
                float t = game.shooting.reload / game.shooting.n.reload;
                return game.shooting.Reloading ? Mathf.SmoothStep(0f, 1f, t / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.82f) / 0.18f)) : 0f;
            }
        }

        /// How far that hand is on its way out in a punch, and where it is then: on a straight line before you.
        float Strike => game.punch.Out;
        Vector3 Ahead => transform.TransformPoint(game.punch.Place);

        Vector3 LeftPlace
        {
            get
            {
                float t = game.shooting.reload / game.shooting.n.reload;
                var by = model.powder.position - gun.up * (0.11f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)));
                return Vector3.Lerp(Vector3.Lerp(front.position, by, LeftAway), Ahead, game.punch.Off);
            }
        }

        public void Step(float dt)
        {
            clock += dt;
            var p = game.player;
            var s = game.shooting;
            var cam = game.cam.transform;
            transform.SetPositionAndRotation(cam.position, cam.rotation);

            // The gun follows the view a moment late.
            var turned = Quaternion.Inverse(was) * cam.rotation;
            was = cam.rotation;
            var off = new Vector3(Mathf.DeltaAngle(0f, turned.eulerAngles.x), Mathf.DeltaAngle(0f, turned.eulerAngles.y), 0f);
            swing = Vector3.Lerp(Vector3.ClampMagnitude(swing + off * 0.35f, 7f), Vector3.zero, 1f - Mathf.Exp(-10f * dt));

            // Right before a trunk or a hut it lifts the gun out of the way.
            bool blocked = Shooting.Solid(game, cam.position + cam.forward * 0.75f) || Shooting.Solid(game, cam.position + cam.forward * 0.45f);
            near = Mathf.MoveTowards(near, blocked ? 1f : 0f, dt * 5f);

            // Put away: down and out of sight.
            stowed = Mathf.MoveTowards(stowed, p.gunAway || game.fallen > 0f ? 1f : 0f, dt * 3.5f);
            bool shows = stowed < 1f;
            // (Without the gun you see only the fist, while it is out.)
            bool limbs = shows || game.punch.Busy;
            if (gun.gameObject.activeSelf != shows) gun.gameObject.SetActive(shows);
            if (body.gameObject.activeSelf != limbs) body.gameObject.SetActive(limbs);
            float hits = Strike;

            float kick = Mathf.Exp(-s.since * 11f), run = p.Running ? 1f : 0f, away = LeftAway;
            runs = Mathf.MoveTowards(runs, run, dt * 5f);
            float sway = Mathf.Clamp01(p.Speed / p.TopSpeed) * (1f - 0.85f * p.aimed);
            var at = Vector3.Lerp(new Vector3(0.17f, -0.2f, 0.5f), new Vector3(0f, -model.eye, 0.46f), Mathf.SmoothStep(0f, 1f, p.aimed));
            at += new Vector3(Mathf.Cos(p.Bob) * 0.012f, -Mathf.Abs(Mathf.Sin(p.Bob)) * 0.014f, 0f) * sway;
            at += Vector3.up * (0.004f * Mathf.Sin(clock * 1.7f) * (1f - p.aimed)) + new Vector3(0f, 0.012f, -0.075f) * kick;
            at += new Vector3(-0.03f, -0.05f, -0.03f) * runs + new Vector3(0.0f, -0.05f, -0.04f) * away + new Vector3(0f, -0.06f, -0.14f) * near;
            at += new Vector3(0.05f, -0.55f, -0.12f) * Mathf.SmoothStep(0f, 1f, stowed);
            // A punch: the gun goes aside; without a hand to spare it is the gun itself that is thrust out.
            at += grip == Grip.Shoulder ? new Vector3(-0.1f, 0.03f, 0.4f) * hits : new Vector3(0.09f, -0.05f, -0.1f) * Mathf.Max(0f, hits);
            if (!p.grounded) at.y -= Mathf.Clamp(p.vy, -5f, 5f) * 0.006f;
            gun.localPosition = at;
            gun.localRotation = Quaternion.Euler(-swing.x - 11f * kick + 16f * runs - 16f * away - 55f * near, -swing.y - 22f * runs + 10f * away, -swing.y * 1.5f + 6f * runs + 14f * away);
            float lit = Mathf.Clamp01(1f - s.since / 0.09f);
            flash.enabled = lit > 0f && shows;
            if (flash.enabled) { flash.transform.position = muzzle.position + cam.forward * 0.3f; flash.intensity = 34f * lit; }
            model.hammer.localRotation = Quaternion.Euler(s.since < 0.12f ? 38f : Mathf.Lerp(38f, 0f, (s.since - 0.12f) / 0.15f), 0f, 0f);
            PowderHut.Paint(model.glow, new Color(2.2f, 0.8f, 0.16f) * (0.75f + 0.12f * Mathf.Sin(clock * 3f) + 1.2f * kick));

            var bt = body.transform;
            // Its shoulders are under the lens, whatever its shape.
            bt.localRotation = Quaternion.identity;
            bt.localPosition = new Vector3(0.05f, grip == Grip.Arms ? -0.36f : -0.44f, -0.02f) - middle * size + new Vector3(0f, 0.08f, 0.34f) * Mathf.Max(0f, hits);
            // (It turns that shoulder forward: the leg is right behind the fist.)
            if (grip == Grip.FrontFeet) bt.localPosition -= new Vector3(aside * size + 0.05f, 0f, 0f) * game.punch.Off;
            body.Animate(0f);
            // (The arm that punches comes from right behind the fist.)
            if (grip == Grip.Arms) arms[1].position = Vector3.Lerp(arms[1].parent.TransformPoint(shoulder), transform.TransformPoint(new Vector3(0f, -0.26f, 0.02f)), game.punch.FistOut ? 1f : 0f);
            if (grip == Grip.Arms) for (int i = 0; i < 2; i++) Reach(i);
            Clench();
        }

        /// While you punch, a strong arm with a round fist takes the place of that limb.
        void Clench()
        {
            bool on = game.punch.FistOut && grip != Grip.Shoulder;
            if (on != clenched)
            {
                clenched = on;
                fist.gameObject.SetActive(on);
                forearm.gameObject.SetActive(on);
                foreach (var r in open) if (r != null) r.enabled = !on;
            }
            if (!on) return;
            fist.SetPositionAndRotation(Ahead, transform.rotation);
            var shape = game.punch.Shape;
            fist.localScale = new Vector3(shape.x, shape.x, shape.y);
            // (Straight behind it, from below your eyes.)
            forearm.position = Ahead;
            forearm.localRotation = Quaternion.LookRotation(game.punch.Place - Elbow);
        }

        static readonly Vector3 Elbow = new Vector3(0f, -0.42f, -0.12f);
        float runs, stowed;

        void Reach(int i)
        {
            var arm = arms[i];
            var hand = arm.Find("hand");
            arm.localScale = Vector3.one;
            Vector3 now = hand.position - arm.position, want = (i == 0 ? handle.position : LeftPlace) - arm.position;
            arm.rotation = Quaternion.FromToRotation(now, want) * arm.rotation;
            float k = Mathf.Clamp(want.magnitude / now.magnitude, 0.5f, 2.2f);
            arm.localScale = Vector3.one * k;
            // The hand is as big as the gun needs it, and its fingers go round: the handle, or the barrel from below.
            hand.localScale = Vector3.one * (0.78f / Mathf.Max(0.1f, k * size * body.PartSize));
            hand.rotation = gun.rotation * (i == 0 ? Quaternion.LookRotation(new Vector3(0.1f, 1f, 0.35f), new Vector3(-0.55f, -0.2f, 0.8f)) : Quaternion.LookRotation(new Vector3(0f, 0f, 1f), new Vector3(1f, 0.55f, 0.1f)));
        }

        /// A shot: a flash, a line of light, and grey smoke that drifts off.
        public void Flash(Vector3 to, bool first)
        {
            var puffs = game.look.puffs;
            Vector3 at = muzzle.position, way = (to - at).normalized;
            game.sparks.Trail(at, to, 0.02f);
            if (!first) return;
            game.sparks.Flash(at, way, game.shooting.n.pellets > 1 ? 1.5f : 1f);
            puffs.Add(at + way * 0.05f, way * 0.8f, 0.07f, 0.2f, 0.09f, new Color(1f, 0.86f, 0.45f, 1f), 0f, 1f);
            for (int i = 0; i < 7; i++) puffs.Add(at + way * (0.08f + 0.09f * i), way * puffs.R(0.5f, 1.3f) + Vector3.up * puffs.R(0.2f, 0.5f), puffs.R(0.5f, 0.9f), 0.05f, puffs.R(0.2f, 0.34f), new Color(0.72f, 0.7f, 0.74f, 0.26f));
        }

    }
}
