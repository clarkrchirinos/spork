using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.WarStage
{
    /// Those who are still in the huts when the shooting begins: once half of the others are beaten they come out, one after the
    /// other. (They need nothing new: each is one of those who are gone already, well again.)
    public class Reserve
    {
        public const float First = 0.8f, Gap = 1.1f, WalkFor = 0.9f;

        readonly Camp camp;
        /// Do they come out at all just now?
        readonly System.Func<bool> may;
        /// How many there are at first, and how many are still inside; have they been called?
        public readonly int most;
        public int left { get; private set; }
        public bool called { get; private set; }
        public bool Busy => coming.Count > 0;
        /// Everybody outside is beaten, and the next ones are just about to come.
        public bool Next => Busy || called && left > 0 && !camp.soldiers.Exists(s => s.Able && !s.leader);
        /// Where they stand inside, and the place before the door.
        readonly List<(Vector3 inside, Vector3 door)> huts;
        class Way { public Soldier who; public Vector3 from, to; public float t; }
        readonly List<Way> coming = new List<Way>();
        float next;
        int hut;

        public Reserve(Camp c, int many, IEnumerable<(Vector3, Vector3)> doors, System.Func<bool> when = null)
        {
            camp = c;
            may = when;
            huts = doors.ToList();
            left = most = huts.Count > 0 ? many : 0;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public void Step(float dt)
        {
            for (int i = coming.Count - 1; i >= 0; i--)
            {
                var w = coming[i];
                w.t += dt / WalkFor;
                var g = camp.camps.game;
                w.who.CarryAt(g.Ground(Vector3.Lerp(w.from, w.to, w.t)), Quaternion.LookRotation(Flat(w.to - w.from) + Vector3.forward * 1e-4f).eulerAngles.y, Flat(w.to - w.from).magnitude / WalkFor, dt);
                if (w.t < 1f) continue;
                coming.RemoveAt(i);
                w.who.indoors = false;
                w.who.Alarm(g.player.transform.position, true);
            }
            if (left == 0 || camp.taken || may != null && !may()) return;
            if (!called)
            {
                if (camp.soldiers.Count(s => s.Able) > camp.soldiers.Count / 2) return;
                called = true;
                next = First;
                foreach (var s in camp.soldiers) if (s.Able) s.Alarm(camp.camps.game.player.transform.position, true);
                camp.camps.News("More of them come out of the huts!", true);
                camp.camps.game.noises.Play(Noise.Alarm, huts[0].door);
            }
            next -= dt;
            if (next > 0f) return;
            var who = camp.soldiers.FirstOrDefault(s => s.mood == Soldier.Mood.Gone && !s.leader && !s.perch);
            if (who == null) return;
            left--;
            next = Gap;
            var (inside, door) = huts[hut++ % huts.Count];
            who.Again();
            who.indoors = true;
            who.PutAt(inside, 0f);
            coming.Add(new Way { who = who, from = inside, to = door });
        }

        /// As it was before you came.
        public void Again()
        {
            foreach (var w in coming) w.who.indoors = false;
            coming.Clear();
            (left, called, next) = (most, false, 0f);
        }

        /// There are none any more (they gave up, or the check is about something else).
        public void Off()
        {
            Again();
            left = 0;
        }
    }
}
