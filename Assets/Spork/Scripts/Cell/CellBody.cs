using System.Collections.Generic;
using UnityEngine;

namespace Spork.Cell
{
    /// Marks a part model with the placed part it shows.
    public class PartHit : MonoBehaviour
    {
        public int uid;
    }

    /// The visible cell: a see-through membrane with a nucleus inside, and the parts of its design around the rim.
    public class CellBody : MonoBehaviour
    {
        public const float Width = 0.95f, Length = 1.15f, Height = 0.58f;

        public CellDesign design;
        /// 0 when still, 1 at full speed. Drives tail and hair animation.
        public float swim;
        /// When on (the editor's cell), every part gets colliders made from its own meshes, so it can be clicked exactly.
        public bool hitboxes;

        Transform shell, form;
        Renderer membrane, nucleus;
        readonly List<(PlacedPart placed, PartVisual visual)> parts = new List<(PlacedPart, PartVisual)>();
        int highlightUid;
        /// Each part's resting spot on the body, so the wiggle can move it with the membrane.
        readonly Dictionary<Transform, (Vector3 pos, Quaternion rot)> rest = new Dictionary<Transform, (Vector3, Quaternion)>();
        float wigglePhase;
        /// How far the body sways side to side at full swimming speed, in degrees, and how much it squashes and stretches.
        public const float WiggleSway = 7f, WiggleStretch = 0.045f, WiggleSpeed = 14f;
        /// The jolt when the cell is hit: how long it lasts, how far it shakes (degrees), squashes, and pops up bigger.
        public const float HitTime = 0.55f, HitSway = 24f, HitStretch = 0.2f, HitPop = 0.16f;
        public float hitAt = -99f;
        /// Makes the body jump and shake now (on the clock Animate is given).
        public void Jolt(float now)
        {
            hitAt = now;
            Gameplay.Finish.Splash(transform.position, Radius * transform.lossyScale.x);
        }
        /// How strong the hit shake is at time t: 1 just after a hit, fading to 0.
        public float HitShake(float t)
        {
            float k = (t - hitAt) / HitTime;
            return k >= 0f && k < 1f ? (1f - k) * (1f - k) : 0f;
        }
        /// Off holds the body steady even while it swims (used during the swim-up).
        public bool wiggle = true;
        /// How strongly this body wiggles (1 = normal). Big cells use less.
        public float wiggleAmount = 1f;
        /// The flagellum's beat, in radians: it runs slowly at rest and a little faster when swimming.
        /// Each full turn is one wag, and strokes counts the wags so far (the player's swim sound plays on each one).
        public float beat;
        public int strokes;
        public const float BeatRest = 3f, BeatSwim = 3.5f;

        /// Moves the beat on by dt seconds at the current swimming speed.
        public void Beat(float dt)
        {
            beat += dt * (BeatRest + BeatSwim * Mathf.Clamp01(swim));
            strokes = Mathf.FloorToInt(beat / (2f * Mathf.PI));
        }
        readonly List<(PartDef def, Transform part, Vector3 tip)> mouths = new List<(PartDef, Transform, Vector3)>();

        /// The farthest-out point of a part's model as it is really drawn, in the part's own space (its +Z points away
        /// from the cell), and how far the model reaches to each side near that end. Measured once for each kind of part.
        static (Vector3 tip, float half) ShapeOf(string id, Transform part)
        {
            if (shapes.TryGetValue(id, out var known)) return known;
            var points = new List<Vector3>();
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>())
                foreach (var v in mf.sharedMesh.vertices) points.Add(part.InverseTransformPoint(mf.transform.TransformPoint(v)));
            float far = 0.2f, y = 0f, half = 0.05f;
            foreach (var q in points) if (q.z > far) { far = q.z; y = q.y; }
            foreach (var q in points) if (q.z > far * 0.5f) half = Mathf.Max(half, Mathf.Abs(q.x));
            return shapes[id] = (new Vector3(0f, y, far), half);
        }
        static readonly Dictionary<string, (Vector3 tip, float half)> shapes = new Dictionary<string, (Vector3, float)>();

        /// Each snapper jaw as it is drawn, flat on the water: a rounded bar from its root to its tip, this thick (radius).
        public IEnumerable<(PartDef def, Vector3 from, Vector3 to, Vector3 tip, float radius)> Jaws()
        {
            foreach (var (def, part, tip) in mouths)
            {
                if (part == null || def.id != "jaw") continue;
                float r = Mathf.Min(ShapeOf(def.id, part).half, tip.z * 0.5f);
                Vector3 a = part.position, b = part.TransformPoint(new Vector3(0f, tip.y, tip.z - r));
                a.y = b.y = 0f;
                yield return (def, a, b, part.TransformPoint(tip), r * part.lossyScale.x);
            }
        }

        /// The model of a placed part, or null.
        public Transform PartModel(int uid)
        {
            foreach (var (placed, visual) in parts)
                if (placed.uid == uid && visual != null) return visual.transform;
            return null;
        }

        readonly List<(Transform part, Vector3 tip)> spikes = new List<(Transform, Vector3)>();

        /// Where the point of each spike is in the world right now.
        public IEnumerable<Vector3> SpikeTips()
        {
            foreach (var (part, tip) in spikes)
                if (part != null) yield return part.TransformPoint(tip);
        }

        /// True if a point (a biter's mouth tip, grown by pad) touches one of this cell's spikes, from base to point.
        public bool SpikeAt(Vector3 world, float pad)
        {
            world.y = 0f;
            foreach (var (part, tip) in spikes)
            {
                if (part == null) continue;
                var a = part.position;
                var b = part.TransformPoint(tip);
                a.y = b.y = 0f;
                var ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(world - a, ab) / ab.sqrMagnitude) : 0f;
                float thick = 0.14f * part.lossyScale.x;
                if ((a + ab * t - world).magnitude < thick + pad) return true;
            }
            return false;
        }

        /// Each mouth and where its tip is in the world right now. Grows with the part and the cell.
        /// Plays a bite or gulp on the mouth of this kind closest to a world point (the one that touched something).
        public void MouthAct(PartDef def, Vector3 near)
        {
            PartVisual best = null;
            float bestD = float.MaxValue;
            foreach (var (placed, visual) in parts)
            {
                if (visual == null || placed.id != def.id) continue;
                float d = (visual.transform.position - near).sqrMagnitude;
                if (d < bestD) { bestD = d; best = visual; }
            }
            if (best != null) best.Act(Time.time);
        }

        public Tips MouthTips() => new Tips(this);

        /// The mouths one after the other. (Every cell goes through them many times in a frame, so this makes no garbage.)
        public struct Tips : IEnumerable<(PartDef def, Vector3 tip, float reach)>, IEnumerator<(PartDef def, Vector3 tip, float reach)>
        {
            readonly CellBody body;
            int next;
            public (PartDef def, Vector3 tip, float reach) Current { get; private set; }

            public Tips(CellBody b) { body = b; next = 0; Current = default; }

            public bool MoveNext()
            {
                while (next < body.mouths.Count)
                {
                    var (def, part, tip) = body.mouths[next++];
                    if (part == null) continue;
                    Current = (def, part.TransformPoint(tip), 0.22f * part.lossyScale.x);
                    return true;
                }
                return false;
            }

            public Tips GetEnumerator() => new Tips(body);
            IEnumerator<(PartDef def, Vector3 tip, float reach)> IEnumerable<(PartDef def, Vector3 tip, float reach)>.GetEnumerator() => new Tips(body);
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => new Tips(body);
            object System.Collections.IEnumerator.Current => Current;
            public void Reset() => next = 0;
            public void Dispose() { }
        }

        float arms = -1f;
        bool jaw;
        /// Has it anything that bites or pricks, and a snapper jaw?
        public bool Armed => mouths.Count > 0 || spikes.Count > 0;
        public bool HasJaw { get { FindArms(); return jaw; } }

        /// No mouth or spike of this cell ever gets farther from its middle than this (in the world, however it wiggles).
        public float ArmReach { get { FindArms(); return arms * transform.lossyScale.x; } }

        /// How far out the whole cell goes, more or less: its body, its mouths and its spikes.
        public float Outside => Mathf.Max(ArmReach, (W + L) * transform.lossyScale.x);

        void FindArms()
        {
            if (arms >= 0f) return;
            arms = 0f;
            jaw = false;
            void Arm(Transform part, Vector3 tip)
            {
                if (part == null) return;
                // (Half a unit for how thick it is, and half as much again for the wiggle and the jump when it is hit.)
                float far = (rest.TryGetValue(part, out var r) ? r.pos : part.localPosition).magnitude + (tip.magnitude + 0.5f) * part.localScale.x;
                arms = Mathf.Max(arms, far * 1.5f);
            }
            foreach (var (def, part, tip) in mouths) { Arm(part, tip); jaw |= def.id == "jaw"; }
            foreach (var (part, tip) in spikes) Arm(part, tip);
        }

        /// Counts how often it was built, to see that it is a new body.
        public int builds;

        static readonly int Facet = Shader.PropertyToID("_Facet"), Shine = Shader.PropertyToID("_Shine");
        // The membrane's mesh comes from the design's body type and skin (see CellShape).
        public BodyType Type => design != null ? design.bodyType : BodyType.Normal;
        BodyTexture Skin => design != null ? design.bodyTexture : BodyTexture.Normal;
        /// How sharply the skin's facets show in the jelly.
        float FacetShown => Skin switch { BodyTexture.Smooth => 0f, BodyTexture.Normal => 0.16f, BodyTexture.Polygon => 0.7f, _ => 0.92f };
        static Mesh Ball => Spork.Creature.Sculpt.Cached("organelleRound", s => s.Ball(Vector3.zero, 1f, Spork.Creature.Sculpt.Ink.Skin(), 20, 13));
        /// A bean with pale folds across it, and a cluster of little beads.
        static Mesh Bean => Spork.Creature.Sculpt.Cached("organelleBean", s => s.Tube(new[] { new Vector3(-0.25f, 0f, -0.62f), new Vector3(0.2f, 0f, -0.35f), new Vector3(0.38f, 0f, 0f), new Vector3(0.2f, 0f, 0.35f), new Vector3(-0.25f, 0f, 0.62f) },
            new[] { 0.42f, 0.56f, 0.6f, 0.56f, 0.42f }, (k, o) => Spork.Creature.Sculpt.Ink.Skin(0f, 0f, 0f, Mathf.Repeat(k * 6f, 1f) < 0.35f ? 1.6f : 0.85f), 14, 6));
        static Mesh Beads => Spork.Creature.Sculpt.Cached("organelleBeads", s =>
        {
            foreach (var (x, y, z, r) in new[] { (0f, 0.1f, 0f, 0.5f), (0.55f, 0f, 0.2f, 0.36f), (-0.5f, 0f, 0.35f, 0.38f), (0.15f, 0f, -0.6f, 0.36f), (-0.45f, 0.1f, -0.4f, 0.3f), (0.2f, 0f, 0.65f, 0.3f) })
                s.Ball(new Vector3(x, y, z), r, Spork.Creature.Sculpt.Ink.Skin(), 12, 8);
        });

        public void Build(CellDesign d)
        {
            design = d;
            builds++;
            arms = -1f;
            for (int i = transform.childCount - 1; i >= 0; i--) CellAssets.Kill(transform.GetChild(i).gameObject);
            parts.Clear();
            rest.Clear();
            wigglePhase = Random.value * 10f;
            mouths.Clear();
            spikes.Clear();

            shell = new GameObject("shell").transform;
            shell.SetParent(transform, false);
            // The membrane and insides are stretched by the spine length and body width.
            form = new GameObject("form").transform;
            form.SetParent(shell, false);

            var mem = new GameObject("membrane");
            mem.transform.SetParent(form, false);
            mem.AddComponent<MeshFilter>().sharedMesh = CellShape.Membrane(Type, Skin);
            membrane = mem.AddComponent<MeshRenderer>();
            membrane.sharedMaterial = CellAssets.body;
            membrane.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            nucleus = Organelle("nucleus", new Vector3(0.12f, 0f, -0.18f), new Vector3(0.36f, 0.3f, 0.36f), CellAssets.nucleus, Ball);
            Color orange = new Color(1f, 0.55f, 0.32f), gold = new Color(1f, 0.76f, 0.36f), green = new Color(0.5f, 0.86f, 0.42f), pink = new Color(1f, 0.5f, 0.62f);
            var specks = new[]
            {
                (new Vector3(-0.35f, 0.02f, 0.28f), new Vector3(0.16f, 0.1f, 0.24f), orange, Bean),
                (new Vector3(-0.3f, -0.05f, -0.42f), new Vector3(0.12f, 0.08f, 0.18f), gold, Bean),
                (new Vector3(0.38f, 0.04f, 0.35f), new Vector3(0.13f, 0.09f, 0.13f), green, Beads),
                (new Vector3(0.05f, 0.08f, 0.5f), new Vector3(0.08f, 0.07f, 0.08f), pink, Ball),
                (new Vector3(-0.48f, 0f, -0.06f), new Vector3(0.09f, 0.07f, 0.09f), pink, Beads),
                (new Vector3(0.5f, 0f, -0.36f), new Vector3(0.1f, 0.07f, 0.15f), orange, Bean),
                (new Vector3(0.02f, 0f, -0.68f), new Vector3(0.1f, 0.07f, 0.1f), green, Beads),
                (new Vector3(-0.1f, 0.05f, 0.14f), new Vector3(0.06f, 0.05f, 0.06f), gold, Ball),
            };
            foreach (var (pos, scale, col, mesh) in specks)
            {
                var r = Organelle("organelle", pos, scale, Sea.Skin, mesh);
                CellAssets.Tint(r, col);
                // Seen through the jelly: soft, not shiny.
                var look = new MaterialPropertyBlock();
                r.GetPropertyBlock(look);
                look.SetFloat(Shine, 0.12f);
                r.SetPropertyBlock(look);
            }

            foreach (var p in d.parts) AddPartVisual(p);
            // Meat eaters frown, and all of a cell's eyes blink together.
            float frown = CellStats.From(d).diet == Diet.Carnivore ? 1f : 0f;
            foreach (var (_, visual) in parts)
                if (visual != null && visual.eye != null) { PartFactory.LookUp(visual); visual.eye.frown = frown; visual.eye.phase = wigglePhase; visual.eye.Animate(0f, null); }
            ApplyShape();
            ApplyColor();
        }

        float LengthScale => design != null ? Mathf.Clamp(design.length, CellDesign.MinLength, CellDesign.MaxLength) : 1f;
        float WidthScale => design != null ? Mathf.Clamp(design.width, CellDesign.MinWidth, CellDesign.MaxWidth) : 1f;
        float HeightScale => Mathf.Lerp(1f, WidthScale, 0.5f);

        /// Half-width, half-length and half-height of this cell's body.
        public float W => CellShape.Half(Type).x * WidthScale;
        public float L => CellShape.Half(Type).z * LengthScale;
        public float H => CellShape.Half(Type).y * HeightScale;
        /// Half the spine length of this body type before the length slider.
        public float BaseL => CellShape.Half(Type).z;

        /// Stretches the body to the design's spine length and width, and moves every part to the new rim.
        public void ApplyShape()
        {
            if (form != null) form.localScale = new Vector3(WidthScale, HeightScale, LengthScale);
            foreach (var (placed, visual) in parts)
            {
                if (visual == null) continue;
                Place(visual.transform, PartCatalog.Get(placed.id), placed.angle, placed.scale, placed.spot);
            }
        }

        Renderer Organelle(string name, Vector3 pos, Vector3 scale, Material mat, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(form, false);
            var (p, s) = CellShape.Inside(Type, pos, scale);
            go.transform.localPosition = p;
            go.transform.localScale = s;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        void AddPartVisual(PlacedPart p)
        {
            var def = PartCatalog.Get(p.id);
            if (def == null) return;
            bool left = Mathf.DeltaAngle(0f, p.angle) < 0f;
            var go = PartFactory.Build(def, transform, left, LidColor);
            Place(go.transform, def, p.angle, p.scale, p.spot);
            var visual = go.GetComponent<PartVisual>();
            if (visual != null) visual.mirrored = Mathf.DeltaAngle(0f, p.angle) < -7f && Mathf.DeltaAngle(0f, p.angle) > -173f;
            parts.Add((p, visual));
            if (def.group == PartGroup.Mouth) mouths.Add((def, go.transform, ShapeOf(def.id, go.transform).tip));
            if (def.spike > 0f) spikes.Add((go.transform, ShapeOf(def.id, go.transform).tip));
            if (hitboxes)
            {
                // The colliders sit on the part's own pieces, so they move, bend and resize with it.
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                go.AddComponent<PartHit>().uid = p.uid;
            }
        }

        /// An eye's lids are the body's colour, a little deeper so they show against the see-through body.
        Color LidColor => Color.Lerp(design.bodyColor, Color.black, 0.12f);

        public void ApplyColor()
        {
            if (design == null || membrane == null) return;
            var c = design.bodyColor;
            CellAssets.Tint(membrane, new Color(c.r, c.g, c.b, 0.6f));
            var look = new MaterialPropertyBlock();
            membrane.GetPropertyBlock(look);
            look.SetFloat(Facet, FacetShown);
            membrane.SetPropertyBlock(look);
            foreach (var (_, visual) in parts) PartFactory.ColorLids(visual, LidColor);
            var n = Color.Lerp(c, new Color(0.15f, 0.12f, 0.3f), 0.55f);
            n.a = 1f;
            CellAssets.Tint(nucleus, n);
        }

        /// The point on the rim at an angle (0 = front, 90 = right) and the outward direction there, in cell space.
        public Vector3 RimPoint(float angleDeg, out Vector3 normal)
        {
            var p = CellShape.Rim(Type, angleDeg, WidthScale, LengthScale, out normal);
            return p - normal * 0.06f;
        }

        /// How far out a spot (in cell space) is, compared with the body's edge in its direction: 1 is on the edge.
        /// The eye spot (see Place) for a point in cell space: how far out it is from the middle toward the edge.
        public float SpotAt(Vector3 local)
        {
            float f;
            if (Type == BodyType.UShaped)
            {
                CellShape.UNearest(local, WidthScale, LengthScale, out float inside);
                f = 1f - (inside - 0.06f) / Mathf.Max(0.01f, CellShape.TubeHalfWidth(Type) * WidthScale);
            }
            else if (CellShape.IsTube(Type))
            {
                var rim = CellShape.Rim(Type, Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, WidthScale, LengthScale, out _);
                // (Parts sit 0.06 in from the very edge, see RimPoint.)
                float inset = rim.magnitude - new Vector2(local.x, local.z).magnitude - 0.06f;
                f = 1f - inset / Mathf.Max(0.01f, CellShape.TubeHalfWidth(Type) * WidthScale);
            }
            else f = EdgeRatio(local);
            return Mathf.Clamp(f, MinSpot, MaxSpot);
        }

        public float EdgeRatio(Vector3 local)
        {
            if (Type == BodyType.UShaped)
            {
                // On a U: 0 along the middle of the tube, 1 on its edge, 2 one tube-width outside (the gap included).
                CellShape.UNearest(local, WidthScale, LengthScale, out float inside);
                return Mathf.Max(0f, 1f - inside / Mathf.Max(0.01f, CellShape.TubeHalfWidth(Type) * WidthScale));
            }
            float d = new Vector2(local.x, local.z).magnitude;
            if (d < 1e-4f) return 0f;
            var rim = CellShape.Rim(Type, Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, WidthScale, LengthScale, out _);
            return d / Mathf.Max(1e-4f, rim.magnitude);
        }

        /// Where round the edge a point in cell space is, as a part's angle (0 = front, 90 = right). On a U, the
        /// nearest place on its edge, so parts can go inside the gap between its arms too.
        public float AngleAt(Vector3 local)
        {
            if (Type == BodyType.UShaped) return CellShape.UNearest(local, WidthScale, LengthScale, out _);
            return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        }

        /// Eyes go anywhere on the top or down the sides to the edge, but never underneath:
        /// spot is how far out from the middle (MinSpot high on top, MaxSpot on the side), 0 for the usual spot.
        public const float MinSpot = 0.3f, MaxSpot = 0.97f, DefaultSpot = 0.55f;

        public void Place(Transform part, PartDef def, float angle, float scale, float spot = 0f)
        {
            if (def == null) return;
            var p = RimPoint(angle, out var n);
            var rot = Quaternion.LookRotation(n, Vector3.up);
            if (def.onTop)
            {
                float f = spot > 0f ? Mathf.Clamp(spot, MinSpot, MaxSpot) : DefaultSpot;
                // Height on the dome: the usual spot is 0.78 of the way up; at the edge it is just above the middle.
                float up = H * 0.78f * Mathf.Sqrt(1f - f * f) / Mathf.Sqrt(1f - DefaultSpot * DefaultSpot);
                var flat = CellShape.IsTube(Type) ? p - n * (CellShape.TubeHalfWidth(Type) * WidthScale * (1f - f)) : p * f;
                p = new Vector3(flat.x, up, flat.z);
                // Tipped up 42 degrees at the usual spot, looking more outward the nearer the edge it is.
                float tilt = f >= DefaultSpot ? Mathf.Lerp(-42f, -10f, Mathf.InverseLerp(DefaultSpot, MaxSpot, f)) : Mathf.Lerp(-42f, -62f, Mathf.InverseLerp(DefaultSpot, MinSpot, f));
                rot = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(tilt, 0f, 0f);
            }
            part.localPosition = p;
            part.localRotation = rot;
            part.localScale = Vector3.one * scale;
            rest[part] = (p, rot);
            arms = -1f;
        }

        public void SetHighlight(int uid) => highlightUid = uid;

        void Update()
        {
            Beat(Time.deltaTime);
            Animate(Time.time);
        }

        /// The swimming wiggle at time t: the body's side-to-side sway and its squash and stretch (x narrower, z longer).
        /// Both grow with swimming speed and are zero when the cell is still.
        public (Quaternion sway, Vector3 stretch) Wiggle(float t)
        {
            float s = wiggle ? Mathf.Clamp01(swim) * wiggleAmount : 0f;
            float swayDeg = 0f, st = 0f;
            if (s >= 0.01f)
            {
                float k = (t + wigglePhase) * WiggleSpeed;
                st = Mathf.Sin(k * 2f) * WiggleStretch * s;
                swayDeg = Mathf.Sin(k) * WiggleSway * s;
            }
            // Just hit: a jump (the body pops up bigger, then settles) and a hard, fast shake that dies away.
            float pop = 1f, h = HitShake(t);
            if (h > 0f)
            {
                float k = (t - hitAt) / HitTime;
                swayDeg += Mathf.Sin(k * Mathf.PI * 7f) * HitSway * h;
                st += Mathf.Sin(k * Mathf.PI * 5f) * HitStretch * h;
                pop = 1f + HitPop * Mathf.Sin(Mathf.Min(1f, k * 3f) * Mathf.PI) * h;
            }
            if (swayDeg == 0f && st == 0f && pop == 1f) return (Quaternion.identity, Vector3.one);
            return (Quaternion.Euler(0f, swayDeg, 0f), new Vector3(1f - st, 1f + (pop - 1f) * 1.5f, 1f + st) * pop);
        }

        public void Animate(float t)
        {
            var (sway, stretch) = Wiggle(t);
            if (shell != null)
            {
                float w = Mathf.Sin(t * 2.1f) * 0.03f;
                shell.localRotation = sway;
                shell.localScale = Vector3.Scale(new Vector3(1f + w, 1f - w * 0.5f, 1f - w), stretch);
            }
            foreach (var (placed, visual) in parts)
            {
                if (visual == null) continue;
                // Parts ride along with the wiggling membrane.
                if (rest.TryGetValue(visual.transform, out var r))
                {
                    visual.transform.localPosition = sway * Vector3.Scale(r.pos, stretch);
                    visual.transform.localRotation = sway * r.rot;
                }
                visual.Animate(t, swim, beat);
                float pulse = placed.uid == highlightUid ? 1f + (Mathf.Sin(t * 10f) * 0.5f + 0.5f) * 0.15f : 1f;
                visual.transform.localScale = Vector3.one * placed.scale * pulse;
            }
        }

        /// True if a world point is inside this body, grown by pad (world units) all round. Height is ignored.
        public bool Contains(Vector3 world, float pad)
        {
            float unit = Mathf.Max(0.01f, transform.lossyScale.x);
            var l = transform.InverseTransformPoint(world);
            float a = W + pad / unit, b = L + pad / unit;
            return l.x / a * (l.x / a) + l.z / b * (l.z / b) < 1f;
        }

        /// How far this body's edge is from its middle in a world direction (world units, flat on the water).
        public float EdgeToward(Vector3 direction)
        {
            var l = transform.InverseTransformDirection(direction);
            var flat = new Vector2(l.x, l.z);
            if (flat.sqrMagnitude < 1e-8f) return Mathf.Min(W, L) * transform.lossyScale.x;
            flat.Normalize();
            return transform.lossyScale.x / Mathf.Sqrt(flat.x / W * (flat.x / W) + flat.y / L * (flat.y / L));
        }

        /// The placed part whose shape the ray hits first, or null.
        public PlacedPart PartUnder(Ray ray)
        {
            if (!hitboxes || design == null) return null;
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                var tag = h.collider.GetComponentInParent<PartHit>();
                if (tag == null || tag.transform.parent != transform) continue;
                var p = design.Find(tag.uid);
                if (p != null) return p;
            }
            return null;
        }

        /// Swim radius used for eating and bumping.
        public float Radius => (W + L) * 0.5f * 1.07f;
    }
}
