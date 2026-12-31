using System.Collections.Generic;
using Spork.Cell;
using Spork.Fish;
using UnityEngine;

namespace Spork.Creature
{
    /// The 3D body of a land creature. The skin is the fish's lofted spine (head at +Z); the parts are stuck on it, and the
    /// legs hang under it. The object itself sits on the ground: the torso is lifted so the feet stand on y = 0.
    /// Walking moves each foot in steps (a two-bone leg bends its knee to reach the foot); with no legs it slithers.
    public class CreatureBody : MonoBehaviour
    {
        public CreatureDesign design;
        /// 0 = standing, 1 = walking at full speed.
        public float walk;
        /// The walking cycle's phase (one whole step of every leg per 2 pi). Advanced by Tick.
        public float stride;
        /// In the air: the legs tuck up a little and stop stepping.
        public bool airborne;
        /// Where the ground is under a world point (its height). Null = flat ground at the creature's own height.
        public System.Func<Vector3, float> groundAt;

        public Transform Torso { get; private set; }
        public FishBody Skin { get; private set; }
        /// How high the torso is lifted off the ground so the feet stand on it.
        public float Lift { get; private set; }
        /// The length of one step, front to back.
        public float StepLength { get; private set; }
        /// How many whole steps each foot has taken (for footstep sounds).
        public int steps;

        // Only for drawing. Foot placement must never feed movement, collisions or step sounds.
        public static event System.Action<CreatureBody, Vector3> FootDown;
        Vector3 lastPosition, stepDirection;
        float effort, lastYaw, lag, settle, ease;
        bool walkingPose, wasInAir;

        public const float StepHeight = 0.12f, AirTuck = 0.25f;

        /// The one material the whole creature is drawn with.
        public Material SkinMaterial { get; private set; }
        /// Its eyes: they blink, and look at lookAt (a point in the world) if there is one.
        public readonly List<CreatureEye> eyes = new List<CreatureEye>();
        public Vector3? lookAt;
        /// A happy little bounce (the editor starts one when a part goes on): 1 just started, 0 done.
        public float bounce;
        /// It leans this way (degrees: nose down, round, tipping to its left) while its feet stay where they are.
        public Vector3 lean;
        /// How far its front half bends down (degrees; below 0 up). Only for a creature with legs. The first time this isn't 0 its
        /// skin, and what it wears by then, get meshes of their own that can bend.
        public float nod;
        /// A foot that isn't stood on but holds something: where it is and how it is turned, in the world (null: it stands).
        public System.Func<CreatureLeg, (Vector3 at, Quaternion turn)?> holds;

        class Leg
        {
            public CreatureLeg d;
            public Transform hipBall, thigh, kneeBall, shin, foot;
            public Vector3 hip;
            public float phase;
            public Vector3 footNow, anchor, previous;
            public bool planted, tracking;
            public float previousPhase;
        }

        readonly List<(Transform t, FishPartVisual v, CreaturePart p, Vector3 pos, Quaternion rot)> parts = new List<(Transform, FishPartVisual, CreaturePart, Vector3, Quaternion)>();
        readonly List<Leg> legs = new List<Leg>();
        float partSize = 1f, bobNow;
        /// How big parts are drawn on this body (bigger bodies get bigger parts).
        public float PartSize => partSize;

        public float HeadZ => Skin.HeadZ;
        public float TailZ => Skin.TailZ;
        public float Length => Mathf.Max(Skin.Extent.size.z, Skin.Extent.size.y);
        public float Radius => Mathf.Max(Skin.Length * 0.42f, Mathf.Max(Skin.MaxWidth, Skin.MaxHeight));
        /// The top of the creature above the ground.
        public float Height => Lift + Mathf.Max(Skin.MaxHeight, Skin.Extent.max.y);
        public bool Slithers => legs.Count == 0;
        public int LegCount => legs.Count;

        public void Build(CreatureDesign d)
        {
            design = d;
            for (int i = transform.childCount - 1; i >= 0; i--) CellAssets.Kill(transform.GetChild(i).gameObject);
            parts.Clear();
            bending = null;
            nodded = 0f;
            legs.Clear();
            wasInAir = walkingPose = false;
            effort = lag = settle = ease = 0f;
            eyes.Clear();
            SkinMaterial = CreatureSkins.Of(d);
            Torso = new GameObject("torso").transform;
            Torso.SetParent(transform, false);
            var skinGo = new GameObject("spine");
            skinGo.transform.SetParent(Torso, false);
            Skin = skinGo.AddComponent<FishBody>();
            Skin.wiggle = false;
            Skin.landSkin = SkinMaterial;
            Skin.Build(d.Spine());
            partSize = Mathf.Lerp(0.85f, 1.25f, Mathf.InverseLerp(0.25f, 0.8f, Skin.MaxHeight));
            // (The feet first: how high it stands says how far down its arms can hang.)
            PlantFeet();
            foreach (var p in d.parts) AddPart(p);
            foreach (var l in d.legs) AddLeg(l);
            float reach = 0f;
            foreach (var l in legs) reach += l.d.Reach;
            StepLength = legs.Count == 0 ? 0f : Mathf.Clamp(reach / legs.Count * 0.55f, 0.15f, 0.8f);
            // A walking gait: left and right of a pair step in turn, and each pair behind is half a step later.
            int pairs = 0;
            var order = new List<Leg>(legs);
            order.Sort((a, b) => b.d.along.CompareTo(a.d.along));
            var pairOf = new Dictionary<int, int>();
            foreach (var l in order)
            {
                if (l.d.Left) continue;
                pairOf[l.d.uid] = pairs;
                if (l.d.pairUid != 0) pairOf[l.d.pairUid] = pairs;
                pairs++;
            }
            foreach (var l in legs)
            {
                int k = pairOf.TryGetValue(l.d.uid, out var n) ? n : 0;
                l.phase = (k * 0.5f + (l.d.Left ? 0.5f : 0f)) * 2f * Mathf.PI;
            }
            // Meat eaters have a frown.
            float frown = CreatureStats.From(d).diet == Diet.Carnivore ? 1f : 0f;
            // Both eyes blink together.
            foreach (var e in eyes) { e.frown = frown; e.phase = eyes[0].phase; }
            Animate(0f);
        }

        /// The lowest and highest the body can stand: the belly just off the ground, and no higher than the legs reach.
        public (float min, float max) LiftRange()
        {
            float min = -Skin.Extent.min.y - Skin.MaxHeight * 0.08f, max = 99f;
            foreach (var d in design.legs)
            {
                var hip = Surface(d.along, d.around, out _);
                min = Mathf.Max(min, -hip.y + CreatureDesign.MinBone * 2f);
                if (d.planted) max = Mathf.Min(max, -hip.y + CreatureDesign.MaxBone * 1.8f);
            }
            return (min, Mathf.Max(min, max));
        }

        /// Sets how high the body stands (design.lift), and moves every planted foot to the ground under it, keeping
        /// each knee's bend. With no legs the creature lies on its belly.
        void PlantFeet()
        {
            var d = design;
            if (d.legs.Count == 0) { Lift = -Skin.Extent.min.y - Skin.MaxHeight * 0.02f; return; }
            if (d.lift <= 0f)
            {
                // Worked out from the legs as they are: the lowest foot on the ground.
                float low = 0f;
                foreach (var l in d.legs) low = Mathf.Min(low, Surface(l.along, l.around, out _).y + l.foot.y);
                d.lift = -low;
            }
            var (min, max) = LiftRange();
            d.lift = Mathf.Clamp(d.lift, min, max);
            foreach (var l in d.legs)
            {
                if (!l.planted) { l.Clamp(); continue; }
                float hipY = Surface(l.along, l.around, out _).y;
                var foot = new Vector3(l.foot.x, -(d.lift + hipY), l.foot.z);
                // Keep the knee bent the same way: its offset from the middle of the leg stays.
                var bend = l.knee - l.foot * 0.5f;
                for (int k = 0; k < 6; k++)
                {
                    l.knee = foot * 0.5f + bend;
                    l.foot = foot;
                    l.Clamp();
                    // A long leg can't keep a deep bend (the bones would be too long): straighten it until the foot reaches.
                    if (Mathf.Abs(l.foot.y - foot.y) < 0.002f) break;
                    bend *= 0.5f;
                }
            }
            Lift = d.lift;
        }

        /// Puts the design's colours on without building the body again.
        public void ApplyColor()
        {
            if (Skin == null) return;
            var old = SkinMaterial;
            SkinMaterial = CreatureSkins.Of(design);
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial == old) r.sharedMaterial = SkinMaterial;
            Skin.landSkin = SkinMaterial;
        }

        /// A point on the skin, in the torso's space: along runs from the tip of the tail (0) to the tip of the nose (1), around
        /// is degrees round the body (0 top, 90 right, 180 belly). Also gives the outward direction there. Follows a bent spine.
        public Vector3 Surface(float along, float around, out Vector3 normal)
        {
            var p = Straight(along, around, out normal);
            normal = Skin.Turn(p.z) * normal;
            return Skin.Bend(p);
        }

        /// The same on the body before it is bent.
        Vector3 Straight(float along, float around, out Vector3 normal)
        {
            float z = Mathf.Lerp(Skin.TailZ, Skin.HeadZ, Mathf.Clamp01(along));
            var r = Skin.RadiiAt(z);
            float a = around * Mathf.Deg2Rad;
            float y = Mathf.Cos(a) * r.y;
            if (y < 0f) y *= 0.88f;
            var p = new Vector3(Mathf.Sin(a) * r.x, y, z);
            // The outward direction: the slope of the skin there (works on the rounded nose and tail too).
            const float h = 0.01f;
            normal = new Vector3(Skin.Depth(p + Vector3.right * h) - Skin.Depth(p - Vector3.right * h),
                Skin.Depth(p + Vector3.up * h) - Skin.Depth(p - Vector3.up * h),
                Skin.Depth(p + Vector3.forward * h) - Skin.Depth(p - Vector3.forward * h));
            if (normal.sqrMagnitude < 1e-10f) normal = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            normal.Normalize();
            // Right at the nose and the tail's tip the skin comes to a point: things there face straight on along the spine.
            float nose = Mathf.InverseLerp(0.965f, 1f, along), rump = Mathf.InverseLerp(0.035f, 0f, along);
            if (nose > 0f) normal = Vector3.Slerp(normal, new Vector3(0f, 0.06f, 1f).normalized, nose);
            if (rump > 0f) normal = Vector3.Slerp(normal, new Vector3(0f, 0.3f, -1f).normalized, rump);
            return p;
        }

        /// How far inside the skin a point is (below 0 inside, 0 on the skin, above 0 outside), in the torso's space.
        public float Inside(Vector3 p) => Skin.Depth(Skin.Straighten(p));

        /// Which bit of the skin a point is nearest to, as along and around (see Surface).
        public (float along, float around) SkinAt(Vector3 p)
        {
            var s = Skin.Straighten(p);
            return (Mathf.Clamp01(Mathf.InverseLerp(Skin.TailZ, Skin.HeadZ, s.z)), Mathf.Atan2(s.x, s.y) * Mathf.Rad2Deg);
        }

        /// Where a part sits and which way it faces, in the torso's space: on the skin, pointing out (+Z), with +Y toward
        /// the head (or up, on the nose and tail tips).
        public (Vector3 pos, Quaternion rot) Mount(CreaturePart p)
        {
            var pos = Straight(p.along, p.around, out var n);
            var up = Vector3.ProjectOnPlane(Vector3.forward, n);
            if (up.sqrMagnitude < 0.04f) up = Vector3.ProjectOnPlane(Vector3.up, n);
            var turn = Skin.Turn(pos.z);
            return (Skin.Bend(pos) - turn * n * 0.02f, turn * Quaternion.LookRotation(n, up));
        }

        void AddPart(CreaturePart p)
        {
            var def = CreaturePartCatalog.Get(p.id);
            if (def == null) return;
            var (pos, rot) = Mount(p);
            bool left = Mathf.DeltaAngle(0f, p.around) < -1f;
            var go = CreaturePartFactory.Build(def, Torso, left, SkinMaterial, def.grab && p.Shaped ? OffTheGround(p) : null);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * p.scale * partSize;
            go.AddComponent<FishPartHit>().uid = p.uid;
            if (go.TryGetComponent<CreatureEye>(out var eye)) eyes.Add(eye);
            parts.Add((go.transform, go.GetComponent<FishPartVisual>(), p, pos, rot));
        }

        /// An arm as it can be here: its elbow and hand no lower than the ground the creature stands on.
        public CreaturePart OffTheGround(CreaturePart p)
        {
            var (pos, rot) = Mount(p);
            float size = p.scale * partSize;
            Vector3 Up(Vector3 v, float least)
            {
                float y = (pos + rot * Mirror(v, p.Left) * size).y + Lift - least * size;
                return y >= 0f ? v : v + ArmSpace(rot, p, Vector3.up * -y);
            }
            var a = new CreaturePart { id = p.id, along = p.along, around = p.around, scale = p.scale, uid = p.uid };
            a.Shape(Up(p.Elbow, 0.06f), Up(p.Hand, 0.1f), p.Thickness);
            return a;
        }

        /// A move in the torso's space, in an arm's own space (as if it were a right-hand arm).
        public Vector3 ArmSpace(CreaturePart p, Vector3 by) => ArmSpace(Mount(p).rot, p, by);
        Vector3 ArmSpace(Quaternion rot, CreaturePart p, Vector3 by) => Mirror(Quaternion.Inverse(rot) * by / (p.scale * partSize), p.Left);

        /// Where an arm's shoulder, elbow and palm are now, in world space (for the editor's handles and the checks).
        public (Vector3 shoulder, Vector3 elbow, Vector3 hand) ArmJoints(int uid)
        {
            foreach (var e in parts)
            {
                if (e.p.uid != uid || e.t == null) continue;
                var swing = e.t.Find("swing");
                if (swing == null) break;
                var elbow = swing.Find("elbow");
                var hand = swing.Find("hand");
                return (swing.position, elbow != null ? elbow.position : swing.TransformPoint(Mirror(CreaturePart.PlainElbow, e.p.Left)), hand.TransformPoint(new Vector3(0f, 0.05f, 0f)));
            }
            return (Vector3.zero, Vector3.zero, Vector3.zero);
        }

        Transform Segment(string name, Transform parent, Mesh mesh, int uid)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = SkinMaterial;
            go.AddComponent<FishPartHit>().uid = uid;
            return go.transform;
        }

        void AddLeg(CreatureLeg d)
        {
            var l = new Leg { d = d };
            l.hip = Surface(d.along, d.around, out _);
            var root = new GameObject("leg " + d.uid).transform;
            root.SetParent(Torso, false);
            // Unit-long limbs along +Z, stretched to length each frame.
            float r = 0.075f * d.thickness * partSize;
            l.hipBall = Segment("hip", root, CreaturePartFactory.Hip, d.uid);
            l.hipBall.localScale = Vector3.one * r * CreaturePartFactory.HipSize;
            l.thigh = Segment("thigh", root, CreaturePartFactory.Thigh, d.uid);
            l.thigh.localScale = new Vector3(r * CreaturePartFactory.ThighSize, r * CreaturePartFactory.ThighSize, 1f);
            l.kneeBall = Segment("knee", root, CreaturePartFactory.Joint, d.uid);
            l.kneeBall.localScale = Vector3.one * r * CreaturePartFactory.KneeSize;
            l.shin = Segment("shin", root, CreaturePartFactory.Shin, d.uid);
            l.shin.localScale = new Vector3(r * CreaturePartFactory.ShinSize, r * CreaturePartFactory.ShinSize, 1f);
            var foot = CreaturePartFactory.Foot(d.footId, root, SkinMaterial, Mathf.Lerp(0.85f, 1.3f, Mathf.InverseLerp(0.6f, 1.8f, d.thickness)) * partSize);
            foot.AddComponent<FishPartHit>().uid = d.uid;
            l.foot = foot.transform;
            l.footNow = RestFoot(l);
            legs.Add(l);
        }

        static Vector3 Mirror(Vector3 v, bool left) => left ? new Vector3(-v.x, v.y, v.z) : v;

        /// Where the foot rests when standing, in the torso's space.
        Vector3 RestFoot(Leg l) => l.hip + Mirror(l.d.foot, l.d.Left);

        /// Where a leg's hip, knee and foot are now, in world space (for the editor's handles and the checks).
        public (Vector3 hip, Vector3 knee, Vector3 foot) LegJoints(int uid)
        {
            foreach (var l in legs)
                if (l.d.uid == uid)
                    return (Torso.TransformPoint(Nod(l.hip).at), l.kneeBall.position, l.foot.position);
            return (Vector3.zero, Vector3.zero, Vector3.zero);
        }

        /// The pieces of a leg.
        public IEnumerable<Transform> LegModels(int uid)
        {
            foreach (var l in legs) if (l.d.uid == uid) { yield return l.thigh; yield return l.kneeBall; yield return l.shin; yield return l.foot; }
        }

        /// The world position of a resting foot on the ground (for the checks).
        public Vector3 FootWorld(int uid)
        {
            foreach (var l in legs) if (l.d.uid == uid) return l.foot.position;
            return transform.position;
        }

        public Transform PartModel(int uid)
        {
            foreach (var e in parts) if (e.p.uid == uid) return e.t;
            foreach (var l in legs) if (l.d.uid == uid) return l.foot;
            return null;
        }

        public FishPartVisual MouthVisual
        {
            get
            {
                foreach (var e in parts) if (CreaturePartCatalog.Get(e.p.id).group == CreaturePartGroup.Mouth) return e.v;
                return null;
            }
        }

        /// Just in front of the mouth, wherever it is on the body (the nose tip if there's no mouth).
        public Vector3 MouthPoint
        {
            get
            {
                foreach (var e in parts)
                    if (CreaturePartCatalog.Get(e.p.id).group == CreaturePartGroup.Mouth)
                        return Torso.TransformPoint(Nod(e.pos).at + Nod(e.pos).turn * e.rot * Vector3.forward * 0.12f);
                return Torso.TransformPoint(Skin.Bend(new Vector3(0f, 0f, Skin.HeadZ + 0.1f)));
            }
        }

        /// Arms: 0 hanging down, 1 reaching up and forward (to pick fruit).
        public float armReach;
        public const float ArmSwing = 150f;

        /// Where the hand of the first arm is now (for the checks and the picked fruit).
        public Vector3 HandPoint
        {
            get
            {
                foreach (var e in parts)
                    if (CreaturePartCatalog.Get(e.p.id).grab && e.t != null)
                    {
                        var hand = e.t.Find("swing/hand");
                        if (hand != null) return hand.position;
                    }
                return MouthPoint;
            }
        }

        /// Dancing to a song with others: moveTime is the beat then, and dance the one of the Dances it does.
        public const int Together = 4;
        public int dance;
        /// It goes somewhere while it dances (round the fire): the backslide needn't hop back to where it began then.
        public bool carried;
        Dances.Pose step;
        /// A social move being acted out (0 none, 1 Sing, 2 Dance, 3 Pose), and how long since it started.
        public int move;
        public float moveTime;
        float lastSingAct = -9f;

        public void Tick(float dt, float speed)
        {
            if (move != 0 && move != Together) moveTime += dt;
            if (legs.Count == 0)
            {
                // Slithering: the fish's swimming wave runs down the body.
                Skin.wiggle = true;
                Skin.swim = walk;
                Skin.Tick(dt * (0.4f + walk));
                return;
            }
            Skin.wiggle = false;
            if (groundAt != null)
            {
                // Follow the actual path, even when backing up or turning in place.
                var delta = transform.position - lastPosition;
                delta.y = 0f;
                float yaw = transform.eulerAngles.y;
                ease = 1f - Mathf.Exp(-18f * dt);
                float turn = walkingPose ? Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw), -18f, 18f) : 0f;
                lag = Mathf.Clamp((lag - turn) * Mathf.Exp(-7f * dt), -24f, 24f);
                stepDirection = walkingPose && delta.sqrMagnitude > 1e-8f ? delta.normalized : transform.forward;
                effort = Mathf.Lerp(effort, walk, ease);
                // A brief compression on touchdown, then the weight returns to the hips.
                settle = wasInAir && !airborne ? 1f : settle * Mathf.Exp(-14f * dt);
                wasInAir = airborne;
                lastPosition = transform.position;
                lastYaw = yaw;
                walkingPose = true;
            }
            else walkingPose = false;
            if (airborne || StepLength <= 0f) return;
            int before = Mathf.FloorToInt(stride / Mathf.PI);
            // One full cycle moves the body two step lengths forward... each foot is planted for half of it.
            stride += dt * (walk > 0.01f ? Mathf.Max(0.6f, speed) / (StepLength * 2f) * 2f * Mathf.PI : 0f);
            steps += Mathf.FloorToInt(stride / Mathf.PI) - before;
        }

        /// Sing: head up and the mouth opening again and again. Dance: hopping and swaying. Pose: rearing up and holding it.
        void ActMove(float t)
        {
            if (move != Together && Torso.localScale != Vector3.one) Torso.localScale = Vector3.one;
            if (move == 0) { Torso.localRotation = Quaternion.Euler(lean); return; }
            float k = Mathf.Clamp01(moveTime * 4f);
            switch (move)
            {
                case 1:
                    Torso.localRotation = Quaternion.Euler(-14f * k, 0f, 0f);
                    if (t - lastSingAct > 0.45f) { lastSingAct = t; MouthVisual?.Act(t); }
                    break;
                case 2:
                    Torso.localPosition += Vector3.up * Mathf.Abs(Mathf.Sin(moveTime * 9f)) * 0.12f * Mathf.Max(0.5f, Skin.MaxHeight * 2f) * k;
                    Torso.localRotation = Quaternion.Euler(0f, Mathf.Sin(moveTime * 6f) * 22f * k, Mathf.Sin(moveTime * 6f) * 12f * k);
                    break;
                case Together:
                    var (at, turn, scale) = DancePose();
                    Torso.localPosition = at;
                    Torso.localRotation = turn;
                    Torso.localScale = scale;
                    break;
                default:
                    Torso.localRotation = Quaternion.Euler(-26f * k, 0f, 0f);
                    break;
            }
        }

        /// Where its torso is in its dance now. However it turns and tips, its lowest part stays on the ground (unless it jumps).
        public (Vector3 at, Quaternion turn, Vector3 scale) DancePose()
        {
            step = Dances.At(dance, moveTime);
            if (carried && dance == Dances.Backslide) step.shift = Dances.At(dance, 0f).shift;
            float high = Mathf.Max(0.5f, Lift + Skin.MaxHeight);
            var turn = Quaternion.Euler(0f, step.turn.y, 0f) * Quaternion.Euler(step.turn.x, 0f, step.turn.z);
            float low = 0f, wide = Skin.MaxWidth * 0.8f, foot = legs.Count > 0 ? -Lift : -Skin.MaxHeight * 0.5f;
            void Reach(float x, float y, float z) => low = Mathf.Min(low, (turn * Vector3.Scale(new Vector3(x, y, z), step.size)).y);
            foreach (float x in new[] { -wide, wide })
                foreach (float z in new[] { Skin.TailZ * 0.6f, Skin.HeadZ * 0.6f }) { Reach(x, foot, z); Reach(x * 0.5f, Skin.Extent.max.y, z * 0.7f); }
            Reach(0f, 0f, Skin.TailZ);
            Reach(0f, 0f, Skin.HeadZ);
            var shift = step.shift;
            shift.y = shift.y * high - low + (foot + Lift);
            return (shift, turn, step.size);
        }

        /// The way from the middle of its eyes to lookAt: one gaze for all of them.
        Vector3? Gaze()
        {
            if (!lookAt.HasValue) return null;
            var middle = Vector3.zero;
            int n = 0;
            foreach (var e in eyes) if (e != null) { middle += e.frame.position; n++; }
            return n > 0 ? lookAt.Value - middle / n : (Vector3?)null;
        }

        public void Animate(float t)
        {
            if (Skin == null) return;
            float bob = legs.Count > 0 && !airborne ? Mathf.Abs(Mathf.Sin(stride)) * 0.025f * walk : 0f;
            if (walkingPose && !airborne && move == 0)
                bob = Mathf.Min(0.045f, Lift * 0.08f) * (Mathf.Pow(Mathf.Sin(stride - 0.18f), 2f) * effort - settle);
            bobNow = bob;
            Torso.localPosition = new Vector3(0f, Lift + bob + (airborne ? AirTuck * 0.3f : 0f), 0f);
            ActMove(t);
            // Breathing, and the happy bounce: a gentle squash and stretch.
            float puff = Mathf.Sin(t * 1.9f) * 0.008f + Mathf.Sin((1f - bounce) * 3f * Mathf.PI) * 0.07f * bounce;
            if (legs.Count > 0) Skin.transform.localScale = new Vector3(1f + puff, 1f + puff * Skin.MaxHeight / Mathf.Max(Skin.MaxHeight, Mathf.Max(Skin.Extent.max.y, -Skin.Extent.min.y)), 1f);
            bool nods = legs.Count > 0 && (nod != 0f || nodded != 0f);
            if (nods)
            {
                foreach (var e in parts)
                {
                    if (e.t == null) continue;
                    var (at, turn) = Nod(e.pos);
                    e.t.SetLocalPositionAndRotation(at, turn * e.rot);
                }
                BendSkin();
            }
            var gaze = Gaze();
            foreach (var e in eyes) if (e != null) e.Animate(t, gaze);
            if (legs.Count == 0) Skin.Animate(t);
            foreach (var e in parts)
            {
                if (e.t == null) continue;
                if (legs.Count == 0)
                {
                    var (x, yaw) = Skin.Wave(Mathf.Lerp(Skin.TailZ, Skin.HeadZ, e.p.along));
                    e.t.localPosition = e.pos + new Vector3(x, 0f, 0f);
                    e.t.localRotation = Quaternion.Euler(0f, yaw, 0f) * e.rot;
                }
                if (e.v != null)
                {
                    e.v.Animate(t, walkingPose ? effort : walk, stride);
                    // The tail fan and crest catch up with the turn a little after the spine.
                    if (walkingPose && (e.p.id == "plume" || e.p.id == "crest"))
                    {
                        for (int i = 0; i < e.v.joints.Count; i++)
                        {
                            var feather = e.v.joints[i];
                            float swing = lag * (e.p.id == "crest" ? 0.35f : 0.52f + i * 0.1f);
                            feather.localRotation *= Quaternion.Euler(0f, swing, -4f * settle);
                        }
                    }
                }
                if (CreaturePartCatalog.Get(e.p.id).grab)
                {
                    var swing = e.t.Find("swing");
                    bool left = Mathf.DeltaAngle(0f, e.p.around) < -1f;
                    // Swinging forward with the walk, or reaching up.
                    float sway = Mathf.Sin(stride + (left ? Mathf.PI : 0f)) * 20f * (walkingPose ? effort : walk) * (1f - armReach);
                    float reach = move == Together ? (left ? step.leftArm : step.rightArm) : armReach;
                    if (swing != null) swing.localRotation = Quaternion.Euler(0f, 0f, (left ? 1f : -1f) * (ArmSwing * reach + sway));
                }
            }
            foreach (var l in legs) PoseLeg(l);
        }

        void PoseLeg(Leg l)
        {
            if (holds != null && holds(l.d) is (Vector3 at, Quaternion turn))
            {
                l.tracking = l.planted = false;
                var hand = Torso.InverseTransformPoint(at);
                Bend(l, hand, Quaternion.Inverse(Torso.rotation) * turn);
                return;
            }
            var rest = RestFoot(l);
            // Planted feet stay on the ground while the torso bobs.
            Vector3 target = rest - new Vector3(0f, bobNow, 0f);
            if (walkingPose && l.d.planted && groundAt != null && !airborne && move == 0 && (walk > 0.01f || l.tracking))
            {
                Plant(l, rest);
                return;
            }
            l.tracking = l.planted = false;
            if (airborne)
            {
                // Tucked: the foot pulled up toward the hip.
                target = Vector3.Lerp(rest, l.hip, AirTuck);
                target.z += StepLength * 0.2f;
            }
            else if (walk > 0.01f)
            {
                // A step: planted and sliding back for half the cycle, lifted and swinging forward for the other half.
                float ph = Mathf.Repeat(stride + l.phase, 2f * Mathf.PI) / (2f * Mathf.PI);
                float half = StepLength * 0.5f * walk;
                if (ph < 0.5f) target.z += Mathf.Lerp(half, -half, ph / 0.5f);
                else
                {
                    float k = (ph - 0.5f) / 0.5f;
                    target.z += Mathf.Lerp(-half, half, Mathf.SmoothStep(0f, 1f, k));
                    target.y += Mathf.Sin(k * Mathf.PI) * StepHeight * Mathf.Clamp01(walk * 1.5f);
                }
            }
            if (move == Together)
            {
                float high = Mathf.Max(0.5f, Lift + Skin.MaxHeight);
                target.y += (l.d.Left ? step.leftLift : step.rightLift) * high;
                target.z += (l.d.Left ? step.leftOut : step.rightOut) * high * 0.6f;
            }
            // Follow the ground under the foot. (Not in a dance: the feet may be anywhere then.)
            if (groundAt != null && !airborne && move != Together)
            {
                var w = Torso.TransformPoint(target);
                float g = groundAt(w);
                float drop = g - transform.position.y;
                target.y += drop / Mathf.Max(0.01f, Torso.lossyScale.y);
            }
            // (Leaning over, its feet stay behind.)
            if (move == 0 && lean != Vector3.zero) target = Quaternion.Inverse(Torso.localRotation) * target;
            Bend(l, target, Quaternion.identity);
        }

        // Keep the support foot in world space. During recovery, swing from the last contact
        // to the next foothold. The root and the authored gait timing stay untouched.
        void Plant(Leg l, Vector3 rest)
        {
            float phase = Mathf.Repeat((stride + l.phase) / (2f * Mathf.PI), 1f);
            float scale = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.z));
            float reach = StepLength * scale;
            Vector3 center = transform.TransformPoint(rest + Vector3.up * Lift);
            if ((center - l.previous).sqrMagnitude > (reach + scale * 0.35f) * (reach + scale * 0.35f))
                l.tracking = l.planted = false; // A cut, a teleport, or the body was out of view.
            bool contact = false;
            float lift = 0f;
            Vector3 foot;
            if (walk <= 0.01f)
            {
                foot = l.tracking ? Vector3.Lerp(l.previous, center, ease) : center;
                l.tracking = effort > 0.015f;
                l.planted = false;
            }
            else
            {
                var half = stepDirection * (0.5f * reach * Mathf.Clamp01(walk * 2f));
                if (phase < 0.5f)
                {
                    if (!l.planted || phase < l.previousPhase)
                    {
                        l.anchor = center + half * (1f - 4f * phase);
                        contact = true;
                    }
                    foot = l.anchor;
                    l.planted = true;
                }
                else
                {
                    if (!l.tracking) l.anchor = center - half;
                    float u = phase * 2f - 1f;
                    foot = Vector3.Lerp(l.anchor, center + half, Mathf.SmoothStep(0f, 1f, u));
                    lift = Mathf.Sin(u * Mathf.PI) * StepHeight * scale * Mathf.Clamp01(walk * 1.5f);
                    l.planted = false;
                }
                l.tracking = true;
            }
            foot.y = groundAt(foot) + lift;
            if (contact) FootDown?.Invoke(this, foot);
            l.previous = foot;
            l.previousPhase = phase;
            Bend(l, Torso.InverseTransformPoint(foot), Quaternion.identity);
        }

        void Bend(Leg l, Vector3 target, Quaternion turn)
        {
            l.footNow = target;
            var hip = Nod(l.hip).at;
            var knee = SolveKnee(hip, target, l.d.Upper, l.d.Lower, hip + Mirror(l.d.knee, l.d.Left));
            Place(l.thigh, hip, knee);
            Place(l.shin, knee, target + turn * Vector3.up * 0.07f);
            l.hipBall.localPosition = hip;
            l.kneeBall.localPosition = knee;
            l.foot.SetLocalPositionAndRotation(target, turn);
        }

        const float NodFrom = 0.4f, NodTo = 0.74f;
        float nodded;
        List<(Mesh mesh, Vector3[] at, Vector3[] normals, Vector3[] now, Vector3[] turned)> bending;

        /// Where a point of its body goes when it nods, and how it is turned there. (Its spine curves in an arc.)
        (Vector3 at, Quaternion turn) Nod(Vector3 p)
        {
            float from = Mathf.Lerp(Skin.TailZ, Skin.HeadZ, NodFrom), to = Mathf.Lerp(Skin.TailZ, Skin.HeadZ, NodTo);
            if (Mathf.Abs(nod) < 0.01f || legs.Count == 0 || p.z <= from) return (p, Quaternion.identity);
            float per = nod * Mathf.Deg2Rad / (to - from), a = Mathf.Min(p.z - from, to - from) * per, past = Mathf.Max(0f, p.z - to);
            float middle = Skin.Bend(new Vector3(0f, 0f, from)).y;
            var turn = Quaternion.Euler(a * Mathf.Rad2Deg, 0f, 0f);
            return (new Vector3(p.x, middle - (1f - Mathf.Cos(a)) / per, from + Mathf.Sin(a) / per) + turn * new Vector3(0f, p.y - middle, past), turn);
        }

        void BendSkin()
        {
            if (nodded == nod) return;
            nodded = nod;
            if (bending == null)
            {
                bending = new List<(Mesh, Vector3[], Vector3[], Vector3[], Vector3[])>();
                foreach (var f in Torso.GetComponentsInChildren<MeshFilter>())
                {
                    if (f.sharedMesh == null || OnPartOrLeg(f.transform)) continue;
                    f.sharedMesh = Instantiate(f.sharedMesh);
                    var v = f.sharedMesh.vertices;
                    bending.Add((f.sharedMesh, v, f.sharedMesh.normals, new Vector3[v.Length], new Vector3[v.Length]));
                }
            }
            // (The same as Nod, worked out once for every point: there are thousands.)
            float from = Mathf.Lerp(Skin.TailZ, Skin.HeadZ, NodFrom), most = Mathf.Lerp(Skin.TailZ, Skin.HeadZ, NodTo) - from;
            float middle = Skin.Bend(new Vector3(0f, 0f, from)).y, per = nod * Mathf.Deg2Rad / most;
            bool flat = Mathf.Abs(nod) < 0.01f;
            foreach (var (mesh, at, normals, now, turned) in bending)
            {
                if (mesh == null) continue;
                for (int i = 0; i < at.Length; i++)
                {
                    Vector3 p = at[i], n = normals[i];
                    float z = p.z - from;
                    if (!flat && z > 0f)
                    {
                        float past = z > most ? z - most : 0f, a = (z - past) * per, sin = (float)System.Math.Sin(a), cos = (float)System.Math.Cos(a), y = p.y - middle;
                        p.y = middle - (1f - cos) / per + cos * y - sin * past;
                        p.z = from + sin / per + sin * y + cos * past;
                        (n.y, n.z) = (cos * n.y - sin * n.z, sin * n.y + cos * n.z);
                    }
                    now[i] = p;
                    turned[i] = n;
                }
                mesh.vertices = now;
                mesh.normals = turned;
                mesh.RecalculateBounds();
            }
        }

        bool OnPartOrLeg(Transform t)
        {
            foreach (var e in parts) if (e.t != null && t.IsChildOf(e.t)) return true;
            foreach (var l in legs) if (t.IsChildOf(l.hipBall) || t.IsChildOf(l.thigh) || t.IsChildOf(l.kneeBall) || t.IsChildOf(l.shin) || t.IsChildOf(l.foot)) return true;
            return false;
        }

        static void Place(Transform bone, Vector3 from, Vector3 to)
        {
            var d = to - from;
            float len = d.magnitude;
            bone.localPosition = from;
            if (len > 1e-4f) bone.localRotation = Quaternion.LookRotation(d / len, Mathf.Abs(d.y / len) > 0.95f ? Vector3.forward : Vector3.up);
            var s = bone.localScale;
            bone.localScale = new Vector3(s.x, s.y, len);
        }

        /// Two-bone reach: where the knee goes so the thigh (a) and shin (b) join hip to foot, bending toward the hint.
        public static Vector3 SolveKnee(Vector3 hip, Vector3 foot, float a, float b, Vector3 hint)
        {
            var d = foot - hip;
            float len = d.magnitude;
            if (len < 1e-4f) return hint;
            var dir = d / len;
            // Too far: straight leg toward the foot. Too near: folded.
            len = Mathf.Clamp(len, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f);
            float x = (a * a - b * b + len * len) / (2f * len);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            var bend = Vector3.ProjectOnPlane(hint - hip, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
            return hip + dir * x + bend.normalized * h;
        }
    }
}
