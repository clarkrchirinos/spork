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
        public void Jolt(float now) => hitAt = now;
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

        /// The farthest-out point of a part's model, in the part's own space (its +Z points away from the cell).
        static Vector3 TipOf(Transform part)
        {
            float far = 0.2f, y = 0f;
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>())
            {
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    var q = part.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (q.z > far) { far = q.z; y = q.y; }
                }
            }
            return new Vector3(0f, y, far);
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

        public IEnumerable<(PartDef def, Vector3 tip, float reach)> MouthTips()
        {
            foreach (var (def, part, tip) in mouths)
                if (part != null) yield return (def, part.TransformPoint(tip), 0.22f * part.lossyScale.x);
        }

        static Mesh ballMesh;
        // Smooth, rounded meshes for the membrane and everything inside it (the parts stay low-poly).
        // Between the old faceted look and fully smooth: more, smaller facets, still flat-shaded.
        // The membrane's mesh comes from the design's body type and skin (see CellShape).
        public BodyType Type => design != null ? design.bodyType : BodyType.Normal;
        BodyTexture Skin => design != null ? design.bodyTexture : BodyTexture.Normal;
        static Mesh Ball => ballMesh != null ? ballMesh : ballMesh = MeshKit.Cached("organelleRound", b => MeshKit.Sphere(b, Matrix4x4.identity, 14, 8, 0.03f, 3));

        public void Build(CellDesign d)
        {
            design = d;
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

            nucleus = Organelle("nucleus", new Vector3(0.12f, 0f, -0.18f), new Vector3(0.36f, 0.3f, 0.36f), CellAssets.nucleus);
            var specks = new[]
            {
                (new Vector3(-0.35f, 0.02f, 0.28f), new Vector3(0.16f, 0.1f, 0.24f), new Color(1f, 0.62f, 0.42f)),
                (new Vector3(-0.3f, -0.05f, -0.42f), new Vector3(0.12f, 0.08f, 0.18f), new Color(1f, 0.78f, 0.45f)),
                (new Vector3(0.38f, 0.04f, 0.35f), new Vector3(0.1f, 0.09f, 0.1f), new Color(0.62f, 0.9f, 0.5f)),
                (new Vector3(0.05f, 0.08f, 0.5f), new Vector3(0.08f, 0.07f, 0.08f), new Color(0.62f, 0.9f, 0.5f)),
            };
            foreach (var (pos, scale, col) in specks)
            {
                var r = Organelle("organelle", pos, scale, CellAssets.part);
                CellAssets.Tint(r, col);
            }

            foreach (var p in d.parts) AddPartVisual(p);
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

        Renderer Organelle(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(form, false);
            var (p, s) = CellShape.Inside(Type, pos, scale);
            go.transform.localPosition = p;
            go.transform.localScale = s;
            go.AddComponent<MeshFilter>().sharedMesh = Ball;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        void AddPartVisual(PlacedPart p)
        {
            var def = PartCatalog.Get(p.id);
            if (def == null) return;
            var go = PartFactory.Build(def, transform);
            Place(go.transform, def, p.angle, p.scale, p.spot);
            var visual = go.GetComponent<PartVisual>();
            if (visual != null) visual.mirrored = Mathf.DeltaAngle(0f, p.angle) < -7f && Mathf.DeltaAngle(0f, p.angle) > -173f;
            parts.Add((p, visual));
            if (def.group == PartGroup.Mouth) mouths.Add((def, go.transform, TipOf(go.transform)));
            if (def.spike > 0f) spikes.Add((go.transform, TipOf(go.transform)));
            if (hitboxes)
            {
                // The colliders sit on the part's own pieces, so they move, bend and resize with it.
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                go.AddComponent<PartHit>().uid = p.uid;
            }
        }

        public void ApplyColor()
        {
            if (design == null || membrane == null) return;
            var c = design.bodyColor;
            CellAssets.Tint(membrane, new Color(c.r, c.g, c.b, 0.6f));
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
