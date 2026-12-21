using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// The cell stage's render distance: anything farther from the player than Distance is hidden and does less work,
    /// so a big pool full of cells doesn't slow the game down. Far creatures stop animating their bodies and only think
    /// every few frames; far food, obstacles and current bubbles stop drawing and moving. They come back as the player
    /// gets near. (The fog hides the edge, and the camera never sees that far anyway.)
    public class RenderDistance : MonoBehaviour
    {
        /// How far from the player things are still drawn, and how often (seconds) the check runs.
        public const float Distance = 70f, CheckGap = 0.25f;
        /// A far creature only thinks once in this many frames (with that many frames' time at once).
        public const int FarThinkEvery = 4;

        CellStageGame game;
        float nextCheck;
        readonly HashSet<Component> hidden = new HashSet<Component>();

        public void Init(CellStageGame g) => game = g;

        /// Whether a spot is close enough to the player to be drawn.
        public bool Near(Vector3 p)
        {
            if (game == null || game.player == null) return true;
            var d = p - game.player.transform.position;
            d.y = 0f;
            return d.sqrMagnitude < Distance * Distance;
        }

        public bool IsHidden(Component c) => hidden.Contains(c);
        public int HiddenCount => hidden.Count;

        void LateUpdate()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckGap;
            Check();
        }

        /// Hides what's far away and shows what's near again.
        public void Check()
        {
            if (game == null || game.player == null) return;
            // While the editor is open the pool isn't on screen at all; leave everything as it is.
            if (game.mode == CellStageGame.Mode.Editing) return;
            if (game.creatures != null)
                foreach (var c in game.creatures.creatures)
                {
                    if (c == null) continue;
                    bool near = Near(c.transform.position);
                    c.far = !near;
                    // The body stops wobbling and beating when nobody can see it.
                    if (c.body != null) c.body.enabled = near;
                    Show(c, near, true);
                }
            if (game.food != null)
                foreach (var f in game.food.items)
                    if (f != null) Show(f, Near(f.transform.position), false);
            if (game.obstacles != null)
                foreach (var o in game.obstacles.obstacles)
                    if (o != null) Show(o, Near(o.transform.position), false);
            hidden.RemoveWhere(c => c == null);
        }

        /// Turns a thing's drawing (and its own per-frame work) off or on. A creature's body may have been rebuilt
        /// while hidden, so hidden creatures are hidden again each time.
        void Show(Component c, bool near, bool always)
        {
            bool was = !hidden.Contains(c);
            if (near == was && !(always && !near)) return;
            foreach (var r in c.GetComponentsInChildren<Renderer>(true)) r.enabled = near;
            if (!(c is CreatureCell) && c is Behaviour b) b.enabled = near;
            if (near) hidden.Remove(c);
            else hidden.Add(c);
        }

        /// Shows everything again (leaving the stage, or for pictures).
        public void ShowAll()
        {
            foreach (var c in hidden)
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
