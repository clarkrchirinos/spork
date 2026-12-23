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
        public Transform gun, muzzle;
        Transform handle, front, hammer, rod;
        WarStageGame game;
        readonly Transform[] arms = new Transform[2];
        CreatureLeg[] feet;
        Vector3 middle;
        float size, clock, near;
        Vector3 swing;
        Quaternion was = Quaternion.identity;
        Renderer glow;

        /// Where the two hands are now and where they should be (right, left), for the checks.
        public (Vector3 hand, Vector3 place) Hold(int i)
        {
            var place = i == 0 ? handle.position : LeftPlace;
            if (grip == Grip.Shoulder) return (place, place);
            return (grip == Grip.Arms ? arms[i].Find("hand").position : body.LegJoints(feet[i].uid).foot, place);
        }

        static void Part(Transform parent, string name, Color c, System.Action<MeshKit.Builder> build, Material mat = null) => Village.Piece(parent, name, MeshKit.Cached("first gun " + name, build), mat != null ? mat : CellAssets.part, c);
        static Transform Group(Transform parent, string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; return t; }

        public void Init(WarStageGame g)
        {
            game = g;
            MakeGun(g.Colour);
            MakeLimbs(g.data.war.chief);
            foreach (var r in GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }

        /// Wood, iron and a glowing stone, tied together with bands in the tribe's colour. It points along z; its handle is at 0.
        void MakeGun(Color colour)
        {
            gun = Group(transform, "gun", Vector3.zero);
            Color wood = new Color(0.5f, 0.31f, 0.18f), iron = new Color(0.3f, 0.31f, 0.36f), bone = new Color(0.96f, 0.9f, 0.77f);
            Part(gun, "stock", wood, b =>
            {
                StrangerHuts.Tube(b, 24, 12, t => new Vector3(0f, 0.035f + 0.012f * Mathf.Sin(t * 3.1f), Mathf.Lerp(-0.1f, 0.27f, t)), t => Mathf.Lerp(0.034f, 0.026f, t) * Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.04f, 0.96f, t)) * 3f)));
                StrangerHuts.Tube(b, 16, 12, t => new Vector3(0f, Mathf.Lerp(0.03f, -0.13f, t), Mathf.Lerp(-0.035f, -0.095f, t * t)), t => (0.027f + 0.012f * t * t) * Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 0.97f, t)) * 3f)));
            });
            // (Wider at its mouth, and a dark hole in it.)
            Part(gun, "barrel", iron, b => StrangerHuts.Tube(b, 26, 16, t => new Vector3(0f, 0.075f, Mathf.Lerp(-0.03f, 0.43f, t)), t => t < 0.02f ? 0.012f : 0.027f + 0.006f * Mathf.Exp(-t * 9f) + 0.017f * Mathf.Pow(t, 9f)));
            Part(gun, "hole", new Color(0.02f, 0.02f, 0.02f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.075f, 0.43f), Vector3.zero, new Vector3(0.031f, 0.031f, 0.006f)), 16, 8), CellAssets.glow);
            Part(gun, "bands", colour, b =>
            {
                foreach (float z in new[] { 0.1f, 0.235f })
                    for (int i = 0; i < 3; i++) StrangerHuts.Bent(b, 20, 0.0085f, t => new Vector3(Mathf.Cos(t * StrangerHuts.Whole) * 0.036f, 0.058f + Mathf.Sin(t * StrangerHuts.Whole) * 0.053f, z + i * 0.014f));
            });
            Part(gun, "teeth", bone, b =>
            {
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.1f, 0.395f), new Vector3(-102f, 0f, 0f), Vector3.one), 8, 0.009f, 0.036f, 0.003f);
                foreach (float s in new[] { -1f, 1f }) MeshKit.Cone(b, MeshKit.TRS(new Vector3(s * 0.017f, 0.1f, 0.0f), new Vector3(-90f, s * 8f, 0f), Vector3.one), 8, 0.009f, 0.03f, 0.004f);
            });
            // The glowing stone in its side, which lights the powder.
            var stone = Group(gun, "ember", new Vector3(0.033f, 0.07f, 0.03f));
            Part(stone, "ember stone", new Color(2.2f, 0.8f, 0.16f), b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.012f, 0.017f, 0.021f)), 12, 8), CellAssets.glow);
            glow = stone.GetComponentInChildren<Renderer>();
            Part(gun, "setting", new Color(1f, 0.74f, 0.24f), b => StrangerHuts.Bent(b, 18, 0.006f, t => new Vector3(0.032f, 0.07f + Mathf.Sin(t * StrangerHuts.Whole) * 0.021f, 0.03f + Mathf.Cos(t * StrangerHuts.Whole) * 0.026f)));
            // (To the side, so that one sees along the top.)
            hammer = Group(gun, "hammer", new Vector3(0.036f, 0.066f, -0.03f));
            Part(hammer, "rock", new Color(0.55f, 0.52f, 0.58f), b =>
            {
                StrangerHuts.Stick(b, Vector3.zero, new Vector3(0f, 0.034f, -0.018f), 0.009f, 0.008f);
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.038f, -0.01f), Vector3.zero, new Vector3(0.013f, 0.012f, 0.019f)), 9, 6, 0.12f, 3);
            });
            // The stick that pushes the powder down when reloading.
            rod = Group(gun, "rod", Vector3.zero);
            Part(rod, "stick", bone, b => { StrangerHuts.Stick(b, Vector3.zero, Vector3.forward * 0.3f, 0.007f, 0.007f); MeshKit.Sphere(b, MeshKit.TRS(Vector3.forward * 0.3f, Vector3.zero, Vector3.one * 0.016f), 9, 6); });
            handle = Group(gun, "handle", new Vector3(0.02f, -0.055f, -0.06f));
            front = Group(gun, "front", new Vector3(-0.022f, 0.02f, 0.19f));
            muzzle = Group(gun, "muzzle", new Vector3(0f, 0.075f, 0.46f));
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
                keep.AddRange(arms);
                middle = t.InverseTransformPoint((arms[0].position + arms[1].position) * 0.5f);
                size = 0.56f / Mathf.Max(0.05f, Vector3.Distance(arms[0].position, arms[0].Find("hand").position));
            }
            else if (pairs.Count >= 2)
            {
                grip = Grip.FrontFeet;
                feet = new[] { pairs[0], d.FindLeg(pairs[0].pairUid) };
                foreach (var l in feet) keep.AddRange(body.LegModels(l.uid));
                middle = t.InverseTransformPoint((body.LegJoints(feet[0].uid).hip + body.LegJoints(feet[1].uid).hip) * 0.5f);
                size = 0.72f / Mathf.Max(0.05f, feet[0].Reach);
                body.holds = l =>
                {
                    int i = l.uid == feet[0].uid ? 0 : l.uid == feet[1].uid ? 1 : -1;
                    if (i < 0) return null;
                    // (The sole lies against the gun.)
                    return (i == 0 ? handle.position : LeftPlace, transform.rotation * (i == 0 ? Quaternion.Euler(-20f, 0f, 62f) : Quaternion.Euler(-10f, 0f, -58f)));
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

        /// Loading: the front hand leaves the gun, takes powder from below, and pushes it down the barrel.
        float LeftAway
        {
            get
            {
                float t = game.shooting.reload / Shooting.ReloadTime;
                return game.shooting.Reloading ? Mathf.SmoothStep(0f, 1f, t / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.82f) / 0.18f)) : 0f;
            }
        }

        Vector3 LeftPlace
        {
            get
            {
                float t = game.shooting.reload / Shooting.ReloadTime;
                var by = gun.TransformPoint(new Vector3(-0.05f, 0.05f, 0.5f - 0.07f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f))));
                return Vector3.Lerp(front.position, by, LeftAway);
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

            float kick = Mathf.Exp(-s.since * 11f), run = p.Running ? 1f : 0f, away = LeftAway;
            runs = Mathf.MoveTowards(runs, run, dt * 5f);
            float sway = Mathf.Clamp01(p.Speed / p.TopSpeed) * (1f - 0.85f * p.aimed);
            var at = Vector3.Lerp(new Vector3(0.17f, -0.2f, 0.5f), new Vector3(0f, -0.137f, 0.46f), Mathf.SmoothStep(0f, 1f, p.aimed));
            at += new Vector3(Mathf.Cos(p.Bob) * 0.012f, -Mathf.Abs(Mathf.Sin(p.Bob)) * 0.014f, 0f) * sway;
            at += Vector3.up * (0.004f * Mathf.Sin(clock * 1.7f) * (1f - p.aimed)) + new Vector3(0f, 0.012f, -0.075f) * kick;
            at += new Vector3(-0.03f, -0.05f, -0.03f) * runs + new Vector3(0.0f, -0.05f, -0.04f) * away + new Vector3(0f, -0.06f, -0.14f) * near;
            if (!p.grounded) at.y -= Mathf.Clamp(p.vy, -5f, 5f) * 0.006f;
            gun.localPosition = at;
            gun.localRotation = Quaternion.Euler(-swing.x - 11f * kick + 16f * runs - 16f * away - 55f * near, -swing.y - 22f * runs + 10f * away, -swing.y * 1.5f + 6f * runs + 14f * away);
            hammer.localRotation = Quaternion.Euler(s.since < 0.12f ? 38f : Mathf.Lerp(38f, 0f, (s.since - 0.12f) / 0.15f), 0f, 0f);
            rod.gameObject.SetActive(away > 0.6f);
            if (rod.gameObject.activeSelf) { rod.position = LeftPlace; rod.rotation = Quaternion.LookRotation(muzzle.position - gun.forward * 0.3f - rod.position, gun.up); rod.position += rod.forward * -0.12f; }
            PowderHut.Paint(glow, new Color(2.2f, 0.8f, 0.16f) * (0.75f + 0.12f * Mathf.Sin(clock * 3f) + 1.2f * kick));

            var bt = body.transform;
            // Its shoulders are under the lens, whatever its shape.
            bt.localRotation = Quaternion.identity;
            bt.localPosition = new Vector3(0.05f, grip == Grip.Arms ? -0.36f : -0.44f, -0.02f) - middle * size;
            body.Animate(0f);
            if (grip == Grip.Arms) for (int i = 0; i < 2; i++) Reach(i);
        }

        float runs;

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
        public void Flash(Vector3 to)
        {
            var puffs = game.look.puffs;
            Vector3 at = muzzle.position, way = (to - at).normalized;
            puffs.Add(at + way * 0.05f, way * 0.8f, 0.07f, 0.2f, 0.09f, new Color(1f, 0.86f, 0.45f, 1f), 0f, 1f);
            for (int i = 0; i < 5; i++) puffs.Add(at, way * puffs.R(3f, 7f) + new Vector3(puffs.R(-1f, 1f), puffs.R(-0.6f, 1.2f), puffs.R(-1f, 1f)), puffs.R(0.1f, 0.25f), 0.022f, 0.006f, new Color(1f, 0.7f, 0.25f, 1f), 3f, 1f);
            for (int i = 0; i < 4; i++) puffs.Add(at + way * (0.1f + 0.12f * i), way * puffs.R(0.5f, 1.3f) + Vector3.up * puffs.R(0.2f, 0.5f), puffs.R(0.5f, 0.9f), 0.05f, puffs.R(0.2f, 0.34f), new Color(0.72f, 0.7f, 0.74f, 0.26f));
            float far = Mathf.Min((to - at).magnitude, 30f);
            for (float t = 1.5f; t < far; t += 1.6f) puffs.Add(at + way * t, way * 14f, 0.06f, 0.03f, 0.012f, new Color(1f, 0.85f, 0.5f, 0.8f), 0f, 1f);
        }
    }
}
