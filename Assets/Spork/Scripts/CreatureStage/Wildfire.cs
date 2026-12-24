using System.Collections.Generic;
using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// A fire that breaks out by a tree and spreads through the grass. Landing on a flame from a jump stamps it out; standing in
    /// one hurts. Left alone it burns itself out. It leaves black ground, where the grass grows again after a while.
    public class Wildfire
    {
        public class Flame
        {
            public Vector3 at;
            public float age, size, smoke, turn;
            public Transform fire, crown;
        }

        /// How long one flame burns, how long until it catches the next tuft, how far apart they are and how far it all gets.
        public const float Burns = 19f, Spread = 1.7f, Room = 2.1f, Wide = 15f;
        public const int Most = 10, All = 26;
        /// A jump puts out the flames this near; one this near hurts (beside the creature's own size), so much, this often.
        public const float Stamp = 1.9f, Near = 0.65f, Harm = 0.04f, HarmEvery = 0.6f, Scares = 9f;
        public const int StampDna = 3, OutDna = 20;
        /// How far away it starts.
        public const float Least = 26f, Far = 52f;

        readonly LandEvents events;
        public readonly List<Flame> flames = new List<Flame>();
        readonly List<Vector3> burnt = new List<Vector3>();
        Vector3 start;
        float clock, nextSpread, nextHarm, nextScare, bigSmoke;
        bool inAir, warned;
        public int lit, stamped;

        public Wildfire(LandEvents e) => events = e;

        public Vector3 Start => start;
        public string Goal => "Jump on the flames to stamp them out  (" + flames.Count + " left)";
        public Vector3? Where => Nearest(out var at) ? at : (Vector3?)null;

        public bool Nearest(out Vector3 at)
        {
            var p = events.game.player.transform.position;
            at = default;
            float best = float.MaxValue;
            foreach (var f in flames) { float d = (f.at - p).sqrMagnitude; if (d < best) { best = d; at = f.at; } }
            return best < float.MaxValue;
        }

        /// It starts by a tree not too near and not too far, rather ahead than behind. False: there is no good place.
        public bool Begin()
        {
            Clear();
            var game = events.game;
            var p = game.player.transform.position;
            float best = 0f;
            foreach (var o in game.island.obstacles)
            {
                if (!o.tree) continue;
                var off = new Vector3(o.at.x - p.x, 0f, o.at.y - p.z);
                float d = off.magnitude;
                if (d < Least || d > Far || !Catches(o.at.x, o.at.y, out _)) continue;
                float good = events.R(0.2f, 1f) + (Vector3.Dot(off / d, game.cam.Flat) > 0.35f ? 1f : 0f);
                if (good > best) { best = good; start = new Vector3(o.at.x, o.foot, o.at.y); }
            }
            if (best <= 0f) return false;
            clock = 0f;
            lit = stamped = 0;
            warned = false;
            inAir = !game.player.grounded;
            nextSpread = 1.2f;
            nextHarm = nextScare = bigSmoke = 0f;
            Light(start + new Vector3(0.9f, 0f, 0.3f));
            game.hud.Toast("Smoke! A fire has broken out by the trees. Jump on the flames to stamp them out, but don't stand in them.", 10f, true);
            return true;
        }

        /// Does the grass burn there?
        bool Catches(float x, float z, out Vector3 at) => events.Free(x, z, 0f, out at) && LandLook.BakedGrass(x, z) > 0.45f;

        void Light(Vector3 at)
        {
            at.y = Island.Height(at.x, at.z);
            var f = new Flame { at = at, size = events.R(0.85f, 1.35f), smoke = events.R(0f, 0.4f), turn = events.R(0f, 360f) };
            f.fire = Firelight.Flames(events.transform);
            f.fire.position = at;
            // A tree right there burns too, up in its leaves.
            foreach (var o in events.game.island.obstacles)
                if (o.tree && (o.at - new Vector2(at.x, at.z)).magnitude < 1.9f)
                {
                    f.crown = Firelight.Flames(events.transform);
                    f.crown.position = new Vector3(o.at.x, o.crown - 0.5f, o.at.y);
                    f.size = 1.4f;
                    break;
                }
            flames.Add(f);
            burnt.Add(at);
            lit++;
            events.game.look.Scorch(at, 2.9f, 3f);
        }

        /// One moment of it. False: it is over.
        public bool Step(float dt)
        {
            clock += dt;
            var game = events.game;
            var player = game.player;
            var p = player.transform.position;

            nextSpread -= dt;
            if (nextSpread <= 0f)
            {
                nextSpread = Spread * events.R(0.7f, 1.3f);
                if (lit < All && flames.Count > 0 && flames.Count < Most) Catch();
            }

            // The creature comes down from a jump: the flames under it go out.
            bool air = !player.grounded;
            if (inAir && !air) StampOut(p);
            inAir = air;

            for (int i = flames.Count - 1; i >= 0; i--)
            {
                var f = flames[i];
                f.age += dt;
                if (f.age >= Burns) { Out(f); flames.RemoveAt(i); continue; }
                float k = Mathf.Clamp01(f.age / 1.6f) * Mathf.Clamp01((Burns - f.age) / 4f);
                Firelight.Flicker(f.fire, clock + f.turn, f.size * k);
                if (f.crown != null) Firelight.Flicker(f.crown, clock * 0.9f + f.turn, 2.1f * k);
                f.smoke -= dt;
                if (f.smoke > 0f) continue;
                f.smoke = 0.55f;
                var puffs = game.look.puffs;
                puffs.Add(f.at + Vector3.up * (f.crown != null ? 4.5f : 1.8f) + new Vector3(puffs.R(-0.5f, 0.5f), 0f, puffs.R(-0.5f, 0.5f)), Vector3.up * puffs.R(2f, 3.2f) + LandLook.Wind * 2.4f, puffs.R(3f, 4.4f), 0.5f, 2.8f, new Color(0.16f, 0.14f, 0.16f, 0.6f), -4.5f);
                if (puffs.R(0f, 1f) < 0.6f) puffs.Add(f.at + Vector3.up * 1.3f, new Vector3(puffs.R(-1f, 1f), puffs.R(2f, 4f), puffs.R(-1f, 1f)) + LandLook.Wind, puffs.R(0.8f, 1.5f), 0.05f, 0.02f, new Color(1f, 0.6f, 0.2f, 1f), 0f, 1f);
            }
            if (flames.Count == 0)
            {
                if (stamped >= 4) { game.GetDna(OutDna, "fire put out"); game.hud.Toast("You put the fire out! The grass will grow again.", 6f); game.sounds.Friend(); }
                else game.hud.Toast("The fire has burnt itself out. The grass will grow again.", 5f);
                return false;
            }

            // One great pillar of smoke, to be seen from far off, and its light all round.
            var mid = Vector3.zero;
            foreach (var f in flames) mid += f.at / flames.Count;
            bigSmoke -= dt;
            if (bigSmoke <= 0f)
            {
                bigSmoke = 0.4f;
                var puffs = game.look.puffs;
                puffs.Add(mid + Vector3.up * 6f, Vector3.up * puffs.R(4.5f, 6f) + LandLook.Wind * 5f, puffs.R(8f, 10f), 1.8f, 8f, new Color(0.15f, 0.13f, 0.16f, 0.8f), -8.5f);
            }
            events.Shine(mid + Vector3.up * 2f, 30f, Mathf.Lerp(0.5f, 2.3f, game.day.Night) * Mathf.Clamp01(flames.Count / 4f) * (1f + 0.1f * Mathf.Sin(clock * 9f)));

            nextScare -= dt;
            if (nextScare <= 0f) { nextScare = 0.8f; foreach (var f in flames) game.wild.Scare(f.at, Scares); }

            nextHarm -= dt;
            if (nextHarm <= 0f && player.grounded)
                foreach (var f in flames)
                {
                    if (f.age < 0.8f || new Vector2(p.x - f.at.x, p.z - f.at.z).magnitude > Near * f.size + player.Radius * 0.7f) continue;
                    nextHarm = HarmEvery;
                    if (events.Hurt(Harm) && !warned) { warned = true; game.hud.Toast("Hot! Jump, and come down on the flames.", 4f, true); }
                    break;
                }
            return true;
        }

        /// It catches the next tuft, mostly the way the wind blows.
        void Catch()
        {
            for (int tries = 0; tries < 24; tries++)
            {
                var from = flames[events.dice.Next(flames.Count)];
                if (from.age < 1f) continue;
                float a = Mathf.Atan2(LandLook.Wind.z, LandLook.Wind.x) + events.R(-1f, 1f) * events.R(0.4f, 3.14f), d = events.R(Room, Room * 1.9f);
                float x = from.at.x + Mathf.Cos(a) * d, z = from.at.z + Mathf.Sin(a) * d;
                if (!Catches(x, z, out var at) || new Vector2(x - start.x, z - start.z).magnitude > Wide) continue;
                if (burnt.Exists(b => new Vector2(b.x - x, b.z - z).magnitude < Room)) continue;
                Light(at);
                return;
            }
        }

        void StampOut(Vector3 p)
        {
            int n = 0;
            for (int i = flames.Count - 1; i >= 0; i--)
            {
                var f = flames[i];
                if (new Vector2(p.x - f.at.x, p.z - f.at.z).magnitude > Stamp + events.game.player.Radius) continue;
                Out(f);
                flames.RemoveAt(i);
                n++;
            }
            if (n == 0) return;
            stamped += n;
            nextHarm = HarmEvery;
            events.Hiss();
            events.game.GetDna(StampDna * n, n > 1 ? n + " flames out" : "flame out");
        }

        void Out(Flame f)
        {
            if (f.fire != null) CellAssets.Kill(f.fire.gameObject);
            if (f.crown != null) CellAssets.Kill(f.crown.gameObject);
            var puffs = events.game.look.puffs;
            for (int i = 0; i < 4; i++) puffs.Add(f.at + new Vector3(puffs.R(-0.6f, 0.6f), 0.4f, puffs.R(-0.6f, 0.6f)), Vector3.up * puffs.R(0.8f, 1.8f) + LandLook.Wind * 0.5f, puffs.R(1.2f, 2.2f), 0.4f, 1.3f, new Color(0.55f, 0.52f, 0.55f, 0.5f));
        }

        public void Clear()
        {
            foreach (var f in flames)
            {
                if (f.fire != null) CellAssets.Kill(f.fire.gameObject);
                if (f.crown != null) CellAssets.Kill(f.crown.gameObject);
            }
            flames.Clear();
            burnt.Clear();
        }
    }
}
