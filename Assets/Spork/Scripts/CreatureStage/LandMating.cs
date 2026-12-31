using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// The player's home nest on the beach, and mating there (E): a creature like the player's walks in with hearts
    /// spinning over its head, lays an egg in the nest and walks off; the camera moves in on the egg and the creature
    /// editor opens. Walk! hatches the new creature out of the egg. This is the only way back into the editor.
    public class LandMating : MonoBehaviour
    {
        public enum Phase { None, Approach, Leaving, Hatching }

        public const float ApproachSpeed = 4f, ComeFrom = 26f, GiveUpTime = 25f;
        /// After the egg: the camera's move in, the pink wash and the editor opening.
        public const float ZoomTime = 2.6f, FadeFrom = 2.1f, EditorAt = 2.9f, EggView = 2.2f;
        /// How close to the nest counts as "at your nest".
        public const float NestRadius = 4.5f;
        /// Walk this far from the nest and the mate gives up and goes.
        public const float LeaveNest = 25f;
        /// The golden marker over the nest is gone when the camera is this close to it, and full size from this far.
        public const float MarkerHide = 3f, MarkerClear = 7f;
        public const int Hearts = 5;
        public const float HeartSpin = 140f;
        public static readonly Color Wash = new Color(1f, 0.9f, 0.96f);
        public static readonly Color EggColor = new Color(1f, 0.95f, 0.8f), SpeckColor = new Color(0.85f, 0.7f, 0.5f);
        public static readonly Color FloorColor = new Color(0.4f, 0.27f, 0.15f), StickDark = new Color(0.3f, 0.2f, 0.11f), StickLight = new Color(0.55f, 0.4f, 0.24f);
        public static readonly Color HeartColor = new Color(1f, 0.42f, 0.62f), Gold = new Color(1f, 0.82f, 0.3f);

        public Phase phase;
        public Transform mate, egg, nest, marker, floor;
        public CreatureBody mateBody;
        public readonly List<Transform> hearts = new List<Transform>();
        public float clock;
        CreatureStageGame game;
        Vector3 camFrom;
        Vector3 mateVelocity;

        public bool Active => phase != Phase.None;
        public static Vector3 NestAt => new Vector3(Island.NestSpot.x, Island.Height(Island.NestSpot.x, Island.NestSpot.y), Island.NestSpot.y);

        public void Init(CreatureStageGame g)
        {
            game = g;
            for (int c = transform.childCount - 1; c >= 0; c--) CellAssets.Kill(transform.GetChild(c).gameObject);
            phase = Phase.None;
            nest = g.wild.NestModel(NestAt, g.design != null ? g.design.bodyColor : Color.white, 99);
            nest.name = "home nest";
            nest.SetParent(transform, true);
            // A floor of brown sticks laid across each other inside the ring, and a golden marker bobbing over it.
            floor = Made("nest floor", MeshKit.Cached("nestFloor", b => MeshKit.Sphere(b, Matrix4x4.identity, 28, 5)), FloorColor, TribeStage.Craft.Kind.Reeds);
            floor.position = NestAt + Vector3.up * 0.04f;
            floor.localScale = new Vector3(2.05f, 0.12f, 2.05f);
            var stick = MeshKit.Cached("floorStick", b => TribeStage.StrangerHuts.Tube(b, 6, 7, k => new Vector3(0.05f * Mathf.Sin(k * 5f), 0.02f * Mathf.Sin(k * 3f), k - 0.5f), k => Mathf.Lerp(0.05f, 0.032f, k)));
            var sr = new System.Random(11);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)sr.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)sr.NextDouble()) * 1.4f;
                var s = Made("stick", stick, Color.Lerp(StickDark, StickLight, (float)sr.NextDouble()), TribeStage.Craft.Kind.Wood);
                s.position = NestAt + new Vector3(Mathf.Cos(a) * d, 0.1f + i * 0.004f, Mathf.Sin(a) * d);
                s.rotation = Quaternion.Euler((float)sr.NextDouble() * 8f - 4f, (float)sr.NextDouble() * 180f, 0f);
                float len = 1.2f + (float)sr.NextDouble() * 1.1f;
                s.localScale = new Vector3(1f, 1f, len);
            }
            marker = Piece(transform, "nest marker", MeshKit.Cached("nestMarker", b =>
            {
                MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(90f, 0f, 0f), Vector3.one), 4, 0.35f, 0.6f);
                MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(-90f, 0f, 0f), Vector3.one), 4, 0.35f, 0.3f);
            }), Gold, null);
        }

        Transform Made(string name, Mesh mesh, Color c, TribeStage.Craft.Kind of)
        {
            TribeStage.Craft.Piece(transform, name, mesh, c, of);
            return transform.GetChild(transform.childCount - 1);
        }

        static Transform Piece(Transform parent, string name, Mesh mesh, Color c, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : CellAssets.part;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CellAssets.Tint(r, c);
            return go.transform;
        }

        public bool AtNest(Vector3 p) => new Vector2(p.x - Island.NestSpot.x, p.z - Island.NestSpot.y).magnitude < NestRadius + game.player.Radius;

        /// E at the nest: a mate comes. Returns whether one is on its way.
        public bool Call()
        {
            if (Active) return false;
            if (!AtNest(game.player.transform.position)) return false;
            SpawnMate();
            phase = Phase.Approach;
            clock = 0f;
            game.hud.Toast("A mate heard your call! It's coming to your nest.", 4f);
            return true;
        }

        void SpawnMate()
        {
            var player = game.player;
            var go = new GameObject("Mate");
            go.transform.SetParent(transform, false);
            mate = go.transform;
            mateBody = go.AddComponent<CreatureBody>();
            mateBody.Build(player.design.Clone());
            mateBody.groundAt = q => Island.Height(q.x, q.z);
            mate.localScale = Vector3.one * player.size;
            // From up the beach (inland, the way the nest faces).
            var from = NestAt + new Vector3(Mathf.Sin(0.6f), 0f, Mathf.Cos(0.6f)) * ComeFrom;
            from.y = Island.Height(from.x, from.z);
            mate.position = from;
            mate.rotation = Quaternion.LookRotation(NestAt - from);
            mateVelocity = Vector3.zero;
            hearts.Clear();
            var heartMesh = SmoothHeart();
            for (int i = 0; i < Hearts; i++) hearts.Add(Piece(mate, "heart", heartMesh, HeartColor, null));
        }

        static Mesh smoothHeart;

        /// A soft, puffy heart with smooth shading: the heart outline, filled in with rings that bulge out front and back.
        public static Mesh SmoothHeart()
        {
            if (smoothHeart != null) return smoothHeart;
            const int around = 48, rings = 6;
            const float depth = 0.12f, scale = 0.017f;
            var outline = new Vector2[around];
            for (int i = 0; i < around; i++)
            {
                float t = i * Mathf.PI * 2f / around;
                float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                outline[i] = new Vector2(x, y + 2f) * scale;
            }
            var verts = new List<Vector3>();
            var tris = new List<int>();
            // Ring 0 is the rim (shared by both sides), then rings shrink in toward a middle point on each side.
            for (int i = 0; i < around; i++) verts.Add(outline[i]);
            foreach (float side in new[] { 1f, -1f })
            {
                int prev = 0;
                for (int r = 1; r < rings; r++)
                {
                    float k = 1f - r / (float)rings;
                    float z = side * depth * Mathf.Sqrt(1f - k * k);
                    int start = verts.Count;
                    for (int i = 0; i < around; i++) verts.Add(new Vector3(outline[i].x * k, outline[i].y * k, z));
                    for (int i = 0; i < around; i++)
                    {
                        int j = (i + 1) % around;
                        int a = prev + i, b = prev + j, c = start + i, d = start + j;
                        if (side > 0f) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                        else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    }
                    prev = start;
                }
                int mid = verts.Count;
                verts.Add(new Vector3(0f, 0f, side * depth));
                for (int i = 0; i < around; i++)
                {
                    int j = (i + 1) % around;
                    if (side > 0f) { tris.Add(prev + i); tris.Add(prev + j); tris.Add(mid); }
                    else { tris.Add(prev + i); tris.Add(mid); tris.Add(prev + j); }
                }
            }
            smoothHeart = new Mesh { name = "smooth heart" };
            smoothHeart.SetVertices(verts);
            smoothHeart.SetTriangles(tris, 0);
            smoothHeart.RecalculateNormals();
            smoothHeart.RecalculateBounds();
            return smoothHeart;
        }

        public float TouchDistance => game.player.Radius + (mateBody != null ? mateBody.Radius * mate.localScale.x * 0.6f : 0.5f) + 0.3f;

        public void Step(float dt)
        {
            if (game == null) return;
            if (marker != null)
            {
                marker.position = NestAt + Vector3.up * (3.2f + Mathf.Sin(Time.time * 2f) * 0.25f);
                // Right by the camera it would fill the screen: it shrinks away there.
                float near = game.cam != null ? Vector3.Distance(game.cam.transform.position, marker.position) : MarkerClear;
                marker.localScale = Vector3.one * Mathf.Clamp01((near - MarkerHide) / (MarkerClear - MarkerHide));
                marker.rotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
            }
            if (phase == Phase.None || phase == Phase.Hatching) return;
            // While something else is open (the species maker), a mate on its way waits.
            if (phase == Phase.Approach && game.mode != CreatureStageGame.Mode.Walking) return;
            clock += dt;
            if (phase == Phase.Approach) Approach(dt);
            else if (phase == Phase.Leaving) Leave(dt);
            if (mateBody != null)
            {
                mateBody.Tick(dt, new Vector3(mateVelocity.x, 0f, mateVelocity.z).magnitude / Mathf.Max(0.1f, mate.localScale.x));
                mateBody.Animate(clock);
            }
            SpinHearts();
        }

        void SpinHearts()
        {
            if (mate == null || mateBody == null) return;
            var cam = game.cam != null ? game.cam.Cam : null;
            float ring = Mathf.Max(0.35f, mateBody.Radius * 0.6f);
            var head = new Vector3(0f, mateBody.Height + 0.45f, mateBody.HeadZ * 0.5f);
            for (int i = 0; i < hearts.Count; i++)
            {
                float a = (clock * HeartSpin + i * 360f / hearts.Count) * Mathf.Deg2Rad;
                hearts[i].localPosition = head + new Vector3(Mathf.Cos(a) * ring, Mathf.Sin(clock * 3f + i) * 0.08f, Mathf.Sin(a) * ring);
                if (cam != null) hearts[i].rotation = Quaternion.LookRotation(hearts[i].position - cam.transform.position);
            }
        }

        void Walk(Vector3 to, float speed, float dt)
        {
            var d = to - mate.position; d.y = 0f;
            var dir = d.sqrMagnitude > 1e-4f ? d.normalized : mate.forward;
            float s = mate.localScale.x;
            mateVelocity = Vector3.Lerp(mateVelocity, dir * speed * s, 1f - Mathf.Exp(-4f * dt));
            var pos = game.island.Move(mate.position, mate.position + mateVelocity * dt, mateBody.Radius * s * 0.5f, false);
            pos.y = Island.Height(pos.x, pos.z);
            mate.position = pos;
            if (mateVelocity.sqrMagnitude > 0.05f) mate.rotation = Quaternion.Slerp(mate.rotation, Quaternion.LookRotation(new Vector3(mateVelocity.x, 0f, mateVelocity.z)), 1f - Mathf.Exp(-5f * dt));
            mateBody.walk = Mathf.Clamp01(mateVelocity.magnitude / Mathf.Max(0.1f, speed * s));
        }

        void Approach(float dt)
        {
            var player = game.player;
            var away = player.transform.position - NestAt; away.y = 0f;
            if (away.magnitude > LeaveNest)
            {
                Cancel();
                game.hud.Toast("You left your nest, so your mate went away. Come back and press E to call again.", 5f);
                return;
            }
            if ((player.transform.position - mate.position).magnitude <= TouchDistance) { LayEgg(); return; }
            // Stuck behind something for too long: it comes straight over.
            if (clock > GiveUpTime)
            {
                var near = player.transform.position + player.transform.forward * (TouchDistance * 0.9f);
                near.y = Island.Height(near.x, near.z);
                mate.position = near;
                LayEgg();
                return;
            }
            Walk(player.transform.position, ApproachSpeed, dt);
        }

        /// They met: the egg is laid in the nest, the mate walks off, the camera moves in on the egg.
        void LayEgg()
        {
            var player = game.player;
            egg = MakeEgg(NestAt + Vector3.up * 0.32f * player.size, player.size).transform;
            foreach (var h in hearts) if (h != null) CellAssets.Kill(h.gameObject);
            hearts.Clear();
            phase = Phase.Leaving;
            clock = 0f;
            game.mode = CreatureStageGame.Mode.Transition;
            player.velocity = Vector3.zero;
            player.body.walk = 0f;
            game.hud.SetHint(null);
            game.cam.follow = false;
            camFrom = game.cam.Cam != null ? game.cam.Cam.transform.position : Vector3.zero;
        }

        GameObject MakeEgg(Vector3 at, float size)
        {
            var go = new GameObject("Egg");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var shell = MeshKit.Cached("landEgg", b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.36f, 0.5f, 0.36f)), 12, 8));
            var speck = MeshKit.Cached("landEggSpeck", b => MeshKit.Sphere(b, Matrix4x4.identity, 5, 3));
            var s = Piece(go.transform, "shell", shell, EggColor, null);
            var rnd = new System.Random(7);
            for (int i = 0; i < 9; i++)
            {
                var dir = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 1.4f - 0.5f, (float)rnd.NextDouble() * 2f - 1f).normalized;
                var sp = Piece(go.transform, "speck", speck, SpeckColor, null);
                sp.localPosition = Vector3.Scale(dir, new Vector3(0.36f, 0.5f, 0.36f)) * 0.98f;
                sp.localScale = Vector3.one * 0.045f;
            }
            go.transform.localScale = Vector3.one * size * 1.3f;
            return go;
        }

        void Leave(float dt)
        {
            if (mate != null) Walk(NestAt + (mate.position - NestAt).normalized * (ComeFrom + 10f), ApproachSpeed * 1.3f, dt);
            var cam = game.cam.Cam;
            if (cam != null && egg != null)
            {
                float k = Mathf.Clamp01(clock / ZoomTime);
                k = k * k * (3f - 2f * k);
                var from = camFrom - egg.position;
                var close = egg.position + from.normalized * EggView * game.player.size + Vector3.up * 0.6f;
                cam.transform.position = Vector3.Lerp(camFrom, close, k);
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(egg.position - cam.transform.position), 1f - Mathf.Exp(-6f * dt));
            }
            game.hud.SetFade(Wash, Mathf.InverseLerp(FadeFrom, EditorAt, clock));
            if (clock < EditorAt) return;
            RemoveMate();
            game.hud.SetFade(Wash, 0f);
            phase = Phase.Hatching;
            clock = 0f;
            game.OpenEditor(false);
        }

        /// Walk! in the editor: the new creature hatches out of the egg.
        public void Hatch()
        {
            if (phase != Phase.Hatching) return;
            var player = game.player;
            var at = egg != null ? egg.position : NestAt;
            if (egg != null) CellAssets.Kill(egg.gameObject);
            egg = null;
            at.y = Island.Height(at.x, at.z);
            player.transform.position = at;
            player.velocity = Vector3.zero;
            player.Heal();
            game.cam.Snap();
            phase = Phase.None;
            game.hud.Toast("Your new creature hatched from the egg!", 4f);
        }

        void RemoveMate()
        {
            if (mate != null) CellAssets.Kill(mate.gameObject);
            mate = null;
            mateBody = null;
            hearts.Clear();
        }

        /// Something else took over (the player was beaten): everything is cleared away.
        public void Cancel()
        {
            RemoveMate();
            if (egg != null) CellAssets.Kill(egg.gameObject);
            egg = null;
            if (game != null && game.cam != null) game.cam.follow = true;
            if (game != null && game.hud != null) game.hud.SetFade(Wash, 0f);
            phase = Phase.None;
            clock = 0f;
        }
    }
}
