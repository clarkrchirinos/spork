using System.Collections.Generic;
using Spork.Menu;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// What happens on the island by itself now and then while the creature walks about: rocks fall from the sky (StarFall), or
    /// a fire breaks out by the trees (Wildfire). Both are told in good time, and neither can beat the creature: they hurt, but
    /// always leave it a little health. Nothing of it is saved.
    public class LandEvents : MonoBehaviour
    {
        public enum Kind { None, Stars, Fire }

        /// The first one comes this long after the start (seconds of walking about), the others this long after each other.
        public const float FirstLeast = 100f, FirstMost = 150f, GapLeast = 190f, GapMost = 290f;
        /// They never leave the creature with less health than this.
        public const float LeastHealth = 0.15f;
        /// Nothing happens this close to the creature's own nest, or this close to others'.
        public const float FromHome = 16f, FromNests = 9f;

        /// Whether they come by themselves (the game sets this; in the checks they only come when asked for).
        public bool on;
        public CreatureStageGame game;
        public StarFall stars;
        public Wildfire fire;
        public Kind Now { get; private set; }
        /// How long until the next one, and which it will be.
        public float wait;
        public Kind next;
        /// How many there have been.
        public int count;
        public System.Random dice;
        public float clock;

        AudioSource flat, crackle;
        AudioClip boom, rocks, hiss;
        float glow;

        public float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);

        public void Init(CreatureStageGame g, int seed)
        {
            game = g;
            dice = new System.Random(seed);
            wait = R(FirstLeast, FirstMost);
            next = dice.Next(2) == 0 ? Kind.Stars : Kind.Fire;
            stars = new StarFall(this);
            fire = new Wildfire(this);
            // (The sounds picked for the war stage and the campfire.)
            AudioSource Source() { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0f; return s; }
            flat = Source();
            crackle = Source();
            crackle.loop = true;
            crackle.volume = 0f;
            crackle.clip = Resources.Load<AudioClip>(TribeSounds.FireName);
            boom = Resources.Load<AudioClip>("Sounds/War/Boom");
            rocks = Resources.Load<AudioClip>("Sounds/War/Rocks");
            hiss = Resources.Load<AudioClip>("Sounds/War/Fizz");
        }

        // ---------- Coming and going ----------

        public bool Begin(Kind k)
        {
            Stop();
            if (k == Kind.Stars) stars.Begin();
            else if (k == Kind.Fire) { if (!fire.Begin()) return false; }
            else return false;
            Now = k;
            count++;
            return true;
        }

        /// All of it is over at once (the editor opens, the creature was beaten, or the ending begins).
        public void Stop()
        {
            if (Now == Kind.None) return;
            Over();
            stars.Clear();
            fire.Clear();
            crackle.Stop();
            Dark();
        }

        void Over()
        {
            next = Now == Kind.Stars ? Kind.Fire : Kind.Stars;
            // (Not strictly one and then the other.)
            if (dice.Next(4) == 0) next = Now;
            Now = Kind.None;
            wait = R(GapLeast, GapMost);
        }

        public void Step(float dt)
        {
            clock += dt;
            glow = 0f;
            if (Now == Kind.None)
            {
                stars.Tidy(dt);
                if (!on) return;
                wait -= dt;
                // It waits for a quiet moment.
                if (wait > 0f || game.mating.Active || game.social.Active || game.fighting != null) return;
                if (!Begin(next)) wait = 12f;
                return;
            }
            bool goes = Now == Kind.Stars ? stars.Step(dt) : fire.Step(dt);
            if (Now == Kind.Fire && goes) Crackle(fire.Nearest(out var at) ? at : (Vector3?)null, dt);
            if (glow <= 0f) Dark();
            if (goes) return;
            crackle.Stop();
            Dark();
            Over();
        }

        // ---------- What there is to do ----------

        public string Goal => Now == Kind.Stars ? stars.Goal : Now == Kind.Fire ? fire.Goal : null;
        public Vector3? Where => Now == Kind.Stars ? stars.Where : Now == Kind.Fire ? fire.Where : null;
        /// Is it something to look out for just now?
        public bool Danger => Now == Kind.Stars ? stars.Falling : Now == Kind.Fire;

        // ---------- What they share ----------

        /// It hurts, but never more than the creature can take.
        public bool Hurt(float much)
        {
            float can = game.player.health - LeastHealth;
            if (can <= 0.005f || game.player.health <= 0f) return false;
            game.HurtPlayer(Mathf.Min(much, can / Spork.Menu.GameSettings.Hurts));
            return true;
        }

        /// Dry, open, not too steep ground, away from nests, trees and rocks, this far from a place.
        public bool Spot(Vector3 round, float near, float far, out Vector3 at, float room = 1.6f)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(near, far);
                if (Free(round.x + Mathf.Cos(a) * d, round.z + Mathf.Sin(a) * d, room, out at)) return true;
            }
            at = round;
            return false;
        }

        public bool Free(float x, float z, float room, out Vector3 at)
        {
            at = new Vector3(x, 0f, z);
            if (Island.Out(x, z) > 0.88f) return false;
            at.y = Island.Height(x, z);
            if (at.y < Island.WaterY(x, z) + 0.5f || Island.Normal(x, z).y < 0.8f) return false;
            if ((new Vector2(x, z) - Island.NestSpot).magnitude < FromHome) return false;
            foreach (var n in game.wild.nests) if (new Vector2(n.at.x - x, n.at.z - z).magnitude < FromNests) return false;
            return room <= 0f || !game.island.InObstacle(at, room, out _);
        }

        /// Everything near is lit by it: where, how far, and how bright.
        public void Shine(Vector3 at, float reach, float bright)
        {
            if (bright <= glow) return;
            glow = bright;
            Firelight.Shine(at, reach, Firelight.Colour.linear * bright);
            lit = true;
        }
        bool lit;
        void Dark() { if (lit) Firelight.Dark(); lit = false; }

        /// How well something there can be heard.
        float Hear(Vector3 at, float far) => Mathf.Pow(Mathf.InverseLerp(far, 7f, Vector3.Distance(game.player.transform.position, at)), 1.5f);

        void Play(AudioClip c, float volume, float pitch)
        {
            if (c == null || volume < 0.01f) return;
            flat.pitch = pitch;
            flat.PlayOneShot(c, volume * GameSettings.Effects);
        }

        public void Boom(Vector3 at) { float k = Hear(at, 80f); Play(boom, 0.3f * k, R(0.92f, 1.08f)); Play(rocks, 0.2f * Hear(at, 30f), 1f); }
        public void Hiss() => Play(hiss, 0.25f, R(0.95f, 1.05f));

        void Crackle(Vector3? at, float dt)
        {
            if (crackle.clip == null) return;
            float want = at.HasValue ? 0.35f * Hear(at.Value, 34f) * GameSettings.Effects : 0f;
            crackle.volume = Mathf.MoveTowards(crackle.volume, want, dt * 0.6f);
            if (Application.isPlaying && crackle.volume > 0.005f && !crackle.isPlaying) crackle.Play();
            else if (crackle.volume <= 0.005f && crackle.isPlaying) crackle.Stop();
        }

        public Transform Piece(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void OnDestroy() { stars?.Clear(); fire?.Clear(); Dark(); }
    }
}
