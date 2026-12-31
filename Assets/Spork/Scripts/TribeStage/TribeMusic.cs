using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Menu;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The tribe stage's music, picked by the user: tunes for the village, and in between them bird calls that have no beat. They take
    /// turns and fade into each other. Everything in the Folder plays: names that begin with "Tune" are tunes, with "Birds" birds. The
    /// fire dance has its own song, and the stories (the first fire and the ending) have no music from here.
    public class TribeMusic : MonoBehaviour
    {
        public const string Folder = "Sounds/Tribe/Music";
        /// How loud they are before the music volume: behind the village, never over it.
        public const float TuneVolume = 0.26f, BirdVolume = 0.24f;
        /// How long a tune's turn is, how long the birds', and how long it is quiet when there is only one of the two (seconds).
        public const float TuneTurn = 110f, BirdTurn = 55f, Quiet = 25f;
        /// The first tune waits a moment, so that you hear the island first.
        public const float Wait = 3f;
        /// How long they take to come and to go, and how soft they are while raiders are about.
        public const float In = 4f, Out = 4f, OutFast = 1f, InDanger = 0.6f;

        /// One piece of music: its own player, so that two can fade into each other.
        public class Piece
        {
            public AudioSource source;
            public bool birds;
            /// How far it is faded in (0 to 1).
            public float now;
            public float Volume => birds ? BirdVolume : TuneVolume;
        }
        public readonly List<Piece> pieces = new List<Piece>();
        /// The order they play in (null: a while without music).
        public readonly List<Piece> turns = new List<Piece>();
        /// Whose turn it is, and how long still.
        public int turn;
        public float left;
        /// The piece that should be heard now, or null.
        public Piece Current => wait <= 0f && turns.Count > 0 ? turns[turn] : null;
        TribeStageGame game;
        float wait;

        public void Init(TribeStageGame g)
        {
            game = g;
            var all = Resources.LoadAll<AudioClip>(Folder).OrderBy(c => c.name, System.StringComparer.Ordinal).ToArray();
            Use(all.Where(c => c.name.StartsWith("Tune")).ToArray(), all.Where(c => c.name.StartsWith("Birds")).ToArray());
        }

        /// Plays these: a tune, birds, the next tune, birds…
        public void Use(AudioClip[] tunes, AudioClip[] birds)
        {
            foreach (var p in pieces) CellAssets.Kill(p.source);
            pieces.Clear();
            turns.Clear();
            Piece[] a = tunes.Select(c => Make(c, false)).ToArray(), b = birds.Select(c => Make(c, true)).ToArray();
            for (int i = 0; i < Mathf.Max(a.Length, b.Length); i++)
            {
                // (With one of the two missing there is a pause in its place.)
                turns.Add(a.Length > 0 ? a[i % a.Length] : null);
                turns.Add(b.Length > 0 ? b[i % b.Length] : null);
            }
            wait = Wait;
            turn = 0;
            if (turns.Count > 0) left = Turn(turns[0]);
        }

        Piece Make(AudioClip clip, bool birds)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            var p = new Piece { source = s, birds = birds };
            pieces.Add(p);
            return p;
        }

        static float Turn(Piece p) => p == null ? Quiet : p.birds ? BirdTurn : TuneTurn;

        /// A story, or something with a song of its own. (And it is quiet when all of your tribe are beaten.)
        bool Hushed => game.mode != TribeStageGame.Mode.Playing || game.party.On || game.party.music.level > 0f;

        /// One frame. (Also behind the pause menu, so that its music volume can be heard.)
        public void Step(float dt)
        {
            if (turns.Count == 0) return;
            bool hushed = Hushed;
            if (!hushed)
            {
                if (wait > 0f) wait -= dt;
                else if ((left -= dt) <= 0f) { turn = (turn + 1) % turns.Count; left = Turn(turns[turn]); }
            }
            float want = hushed ? 0f : game.strangers.tribes.Exists(t => t.Raiding) ? InDanger : 1f;
            foreach (var p in pieces)
            {
                float to = p == Current ? want : 0f;
                p.now = Mathf.MoveTowards(p.now, to, dt / (to > p.now ? In : hushed ? OutFast : Out));
                p.source.volume = p.now * p.Volume * GameSettings.Music;
                if (!Application.isPlaying) continue;
                if (p.now > 0f && !p.source.isPlaying) p.source.Play();
                else if (p.now <= 0f && p.source.isPlaying) p.source.Pause();
            }
        }
    }
}
