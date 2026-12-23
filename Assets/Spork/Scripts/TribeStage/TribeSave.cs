using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using UnityEngine;

namespace Spork.TribeStage
{
    /// Everything of the tribe stage in a saved game (besides the creature, its DNA and its island, which every stage saves the
    /// same way). Kinds of things are saved as their numbers.
    [Serializable]
    public class TribeSave
    {
        [Serializable]
        public class SavedMember
        {
            public bool chief;
            public int job, carrying, load, hides;
            public float grown = 1f, yaw, health = 1f;
            /// A beaten chief: how long until it is well.
            public float resting;
            /// A chief that joined from another tribe: what it looks like (empty for everybody else).
            public string looks = "";
            public Vector3 at;
        }

        [Serializable]
        public class SavedBuilding
        {
            public int kind;
            public Vector3 at, far;
            public float progress, crop;
            /// The wood it takes to mend it, if it is broken.
            public int owed;
            /// Which way you turned it (degrees; below 0: it looks at the fire by itself).
            public float yaw = -1f;
            public List<float> gates = new List<float>();
        }

        [Serializable]
        public class SavedEgg
        {
            public Vector3 at;
            public float left;
        }

        /// 0: before the thinking stone was a building and the strangers came. 1: before there was fish, and huts for work.
        public int version;
        public const int Now = 2;
        /// The strange tribes, and how long this game has been going.
        public List<StrangerTribe> strangers = new List<StrangerTribe>();
        public float sinceStart, sinceRaid = 999f;
        /// Until the next giant comes (0: an older save).
        public float giantIn;
        public List<Fights.Grave> graves = new List<Fights.Grave>();
        /// How far the tutorial is (-1: it is over).
        public int lesson = -1;
        /// The ending has been seen (it comes only once).
        public bool ended;
        /// The last tribe fell, and this is the morning after the dream. (Not in the file.)
        [NonSerialized] public bool dreamt;
        /// The time of day, and how far it is to the next meal.
        public float time, eaten;
        /// In the order of Good. (Older saves have only the first four; all their food counts as fruit.)
        public int[] goods = new int[Village.Kinds];
        public List<SavedMember> members = new List<SavedMember>();
        public List<SavedBuilding> buildings = new List<SavedBuilding>();
        public List<SavedEgg> eggs = new List<SavedEgg>();
        /// Ideas found; the silly pairs that were tried (one after the other); and what lies on the stone (nothing, or two).
        public List<int> ideas = new List<int>(), tried = new List<int>(), lying = new List<int>();
        public float tinkered;
        /// The friends that came along: a copy, so a change in the species maker leaves them alone.
        public List<SpeciesEntry> pack = new List<SpeciesEntry>();
        /// Where the view was.
        public Vector3 focus;
        public float turn, distance;
    }

    public partial class Village
    {
        public void SaveTo(TribeSave s)
        {
            s.version = TribeSave.Now;
            s.eaten = eaten;
            s.goods = goods.ToArray();
            foreach (var m in members.Where(m => m.state != Member.State.Dead))
                s.members.Add(new TribeSave.SavedMember
                {
                    chief = m.chief, job = (int)(m.becoming ?? m.job), carrying = (int)m.carrying, load = m.load, hides = m.hides, grown = m.grown, at = m.Position, yaw = Mathf.Round(m.transform.eulerAngles.y * 10f) * 0.1f,
                    health = m.health, resting = m.Beaten ? Mathf.Max(1f, m.resting) : 0f, looks = m.strong ? JsonUtility.ToJson(m.body.design) : ""
                });
            foreach (var b in buildings) s.buildings.Add(new TribeSave.SavedBuilding { kind = (int)b.kind, at = b.at, far = b.far, progress = b.progress, crop = b.crop, owed = b.owed, yaw = b.yaw ?? -1f, gates = b.gates ?? new List<float>() });
            foreach (var e in eggs) s.eggs.Add(new TribeSave.SavedEgg { at = e.model.position, left = e.left });
            s.ideas.AddRange(stone.found.Select(i => (int)i));
            foreach (var (a, b) in stone.tried) { s.tried.Add((int)a); s.tried.Add((int)b); }
            if (stone.lying.HasValue) { s.lying.Add((int)stone.lying.Value.a); s.lying.Add((int)stone.lying.Value.b); }
            s.tinkered = stone.progress;
        }

        /// Brings everything back, in a village that has just begun its life (with its goods) and has nobody in it yet.
        public void Restore(TribeSave s, CreatureDesign creature)
        {
            eaten = s.eaten;
            foreach (var k in s.members)
            {
                bool other = !string.IsNullOrEmpty(k.looks);
                var m = game.Join(this, other ? JsonUtility.FromJson<CreatureDesign>(k.looks) : creature, (Job)k.job, k.chief, other ? Member.ChiefSize : 1f);
                m.strong = other;
                m.health = k.health;
                m.transform.SetPositionAndRotation(k.at, Quaternion.Euler(0f, k.yaw, 0f));
                m.goal = k.at;
                if (k.grown < 1f) m.Grow(k.grown);
                if (k.resting > 0f) m.Rest(k.resting);
                if (k.load <= 0) continue;
                m.carrying = (Good)k.carrying;
                m.load = k.load;
                m.hides = k.hides;
                m.wear.Carry(m.carrying);
            }
            foreach (var k in s.buildings)
            {
                var b = game.buildings.Put((BuildingKind)k.kind, k.at, k.far, k.progress, k.gates, k.yaw < 0f ? (float?)null : k.yaw);
                if (b.Done) Finished(b, false);
                b.crop = k.crop;
                b.owed = k.owed;
                if (b.owed > 0) Buildings.Lean(b);
            }
            // (It was there from the start then.)
            if (s.version < 1 && !stone.Built && game.buildings.Room(BuildingKind.Thinking) is Vector3 room)
                Finished(game.buildings.Put(BuildingKind.Thinking, room, room, 1f), false);
            foreach (var k in s.eggs) PutEgg(k.at, k.left);
            foreach (int i in s.ideas) stone.found.Add((Idea)i);
            for (int i = 0; i + 1 < s.tried.Count; i += 2) stone.tried.Add(((Thing)s.tried[i], (Thing)s.tried[i + 1]));
            // (What was known worked without a hut then, so they get the huts for it.)
            if (s.version < 2)
                foreach (var hut in new[] { BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing })
                    if (Ideas.In(hut).Any(Knows) && !Stands(hut) && game.buildings.Room(hut) is Vector3 place) Finished(game.buildings.Put(hut, place, place, 1f), false);
            foreach (var idea in stone.found.ToList()) Learned(idea);
            if (s.lying.Count == 2) stone.Lay((Thing)s.lying[0], (Thing)s.lying[1], s.tinkered);
        }
    }
}
