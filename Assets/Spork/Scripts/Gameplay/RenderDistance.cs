using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// The cell stage's render distance, so a big pool full of cells doesn't slow the game down. What the camera can't see
    /// isn't drawn, and bodies there don't wiggle. Anything farther from the player than Distance does less work too: far
    /// creatures only think every few frames, and far food and obstacles stop moving. All of it comes back before the player
    /// gets to see it.
    public class RenderDistance : MonoBehaviour
    {
        /// How far from the player things are still drawn, and how often (seconds) the check runs.
        public const float Distance = 70f, CheckGap = 0.25f;
        /// A far creature only thinks once in this many frames (with that many frames' time at once).
        public const int FarThinkEvery = 4;

        CellStageGame game;
        float nextCheck;
        /// What isn't drawn now, and which of its bodies that was (a creature may get a new one while it is hidden).
        readonly Dictionary<Component, int> hidden = new Dictionary<Component, int>();
        readonly List<Component> gone = new List<Component>();
        static readonly List<Renderer> pieces = new List<Renderer>();
        float reachThen;

        /// How far from the player things are drawn: a good bit farther than the camera sees.
        public float Sight
        {
            get
            {
                float reach = game != null && game.cam != null ? game.cam.ViewReach : 25f;
                return Mathf.Min(Distance, reach * 1.2f + 8f);
            }
        }

        /// Whether something this big at a spot may be on the screen.
        public bool Seen(Vector3 p, float size)
        {
            if (game == null || game.player == null) return true;
            var d = p - game.player.transform.position;
            float far = Sight + size;
            return d.x * d.x + d.z * d.z < far * far;
        }

        public void Init(CellStageGame g) => game = g;

        /// Whether a spot is close enough to the player to be drawn.
        public bool Near(Vector3 p)
        {
            if (game == null || game.player == null) return true;
            var d = p - game.player.transform.position;
            d.y = 0f;
            return d.sqrMagnitude < Distance * Distance;
        }


        public int HiddenCount => hidden.Count;

        void LateUpdate()
        {
            // (Zooming out shows more at once.)
            bool wider = game != null && game.cam != null && game.cam.ViewReach > reachThen * 1.04f;
            if (Time.unscaledTime < nextCheck && !wider) return;
            nextCheck = Time.unscaledTime + CheckGap;
            Check();
        }

        /// Hides what's far away and shows what's near again.
        public void Check()
        {
            if (game == null || game.player == null) return;
            // While the editor is open the pool isn't on screen at all; leave everything as it is.
            if (game.mode == CellStageGame.Mode.Editing) return;
            if (game.cam != null) reachThen = game.cam.ViewReach;
            if (game.creatures != null)
                foreach (var c in game.creatures.creatures)
                {
                    if (c == null) continue;
                    c.far = !Near(c.transform.position);
                    // The body stops wobbling and beating when nobody can see it.
                    bool seen = !c.far && Seen(c.transform.position, c.body != null ? c.body.Outside * 1.5f : 0f);
                    if (c.body != null) c.body.enabled = seen;
                    Show(c, seen, c.body != null ? c.body.builds : 0);
                }
            if (game.food != null)
                foreach (var f in game.food.items)
                    if (f != null) { f.enabled = Near(f.transform.position); Show(f, f.enabled && Seen(f.transform.position, f.size)); }
            if (game.obstacles != null)
                foreach (var o in game.obstacles.obstacles)
                    if (o != null) { o.enabled = Near(o.transform.position); Show(o, o.enabled && Seen(o.transform.position, o.size)); }
            foreach (var c in hidden.Keys) if (c == null) gone.Add(c);
            foreach (var c in gone) hidden.Remove(c);
            gone.Clear();
        }

        /// Turns a thing's drawing off or on. (body: a creature that got a new body while hidden is hidden again.)
        void Show(Component c, bool seen, int body = 0)
        {
            bool isHidden = hidden.TryGetValue(c, out int then);
            if (seen ? !isHidden : isHidden && then == body) return;
            c.GetComponentsInChildren(true, pieces);
            foreach (var r in pieces) r.enabled = seen;
            pieces.Clear();
            if (seen) hidden.Remove(c);
            else hidden[c] = body;
        }

        /// Shows everything again (leaving the stage, or for pictures).
        public void ShowAll()
        {
            foreach (var c in hidden.Keys)
            {
                if (c == null) continue;
                foreach (var r in c.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                if (c is Behaviour b) b.enabled = true;
                if (c is CreatureCell cc) { cc.far = false; if (cc.body != null) cc.body.enabled = true; }
            }
            hidden.Clear();
        }
    }
}
