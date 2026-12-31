using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Dragging the creature's spine into any shape in the creature creator.
    public static partial class SporkBuilder
    {
        /// Check: holding the body anywhere and dragging pulls that part along with the cursor; the rest follows without tearing,
        /// folding or going through the floor; parts and legs stay on. Pictures of strange shapes.
        [MenuItem("Spork/Check Spine Drag")]
        public static void CheckSpineDrag()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var ed = game.editor;
            var cam = game.cam.Cam;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            void Shot(string file) => Render(cam, Path.Combine(outDir, file));

            // Is the creature all in one piece?
            string Wrong()
            {
                var d = ed.working;
                int n = d.sections.Count;
                for (int i = 0; i < n; i++)
                {
                    var p = d.SectionAt(i);
                    if (float.IsNaN(p.x + p.y)) return "section " + i + " is nowhere";
                    if (i > 0 && (p - d.SectionAt(i - 1)).magnitude > FishDesign.Gap * (CreatureDesign.Farthest + 0.35f)) return $"a gap of {(p - d.SectionAt(i - 1)).magnitude:0.00} at section {i}";
                }
                if (ed.body.Lift + ed.body.Skin.Extent.min.y < -0.1f) return $"it is {-(ed.body.Lift + ed.body.Skin.Extent.min.y):0.00} m in the floor";
                foreach (var l in d.legs)
                    if (l.planted && Mathf.Abs(ed.body.LegJoints(l.uid).foot.y - Spork.UI.CreatureEditor.StagePos.y) > 0.03f) return "a foot is off the floor";
                foreach (var p in d.parts)
                {
                    var at = ed.body.PartModel(p.uid).localPosition;
                    var skin = ed.body.Surface(p.along, p.around, out var normal);
                    if (Vector3.Distance(at, skin) > 0.05f) return p.id + " came off the skin";
                    if (Mathf.Abs(normal.magnitude - 1f) > 0.01f) return p.id + " faces nowhere";
                }
                return null;
            }

            // Holds the body where it is seen at a spot along it, and drags by so many metres (up, forward) as the mouse would.
            float missed = 0f;
            int Drag(float along, Vector2 by, int steps = 12)
            {
                var spot = ed.body.Torso.TransformPoint(ed.body.Surface(along, 90f, out _));
                var ray = cam.ScreenPointToRay(cam.WorldToScreenPoint(spot));
                if (!ed.HitBody(ray, out float a, out float r)) return -1;
                int i = ed.SectionNear(a);
                var before = ed.working.SectionAt(i);
                var held = ed.body.Torso.TransformPoint(ed.body.Surface(a, r, out _));
                ed.BeginSpineDrag(i, held);
                for (int k = 1; k <= steps; k++)
                    ed.PullTo(cam.ScreenPointToRay(cam.WorldToScreenPoint(held + new Vector3(0f, by.x, by.y) * k / steps)));
                missed = (ed.working.SectionAt(i) - before - by).magnitude;
                return i;
            }
            void Start(CreatureDesign d)
            {
                ed.Open(d, 500, game.unlocked);
                ed.yaw = 90f; ed.pitch = 5f; ed.PlaceCamera();
            }

            // Old creatures keep their shape.
            var old = JsonUtility.FromJson<CreatureDesign>(JsonUtility.ToJson(CreatureDesign.Starter()).Replace("\"shift\":0.0", "\"old\":0.0"));
            Expect("a creature saved before keeps its shape", old.sections.Count == 5 && old.sections.All(s => s.shift == 0f) && old.sections[0].rise == CreatureDesign.Starter().sections[0].rise);

            Start(CreatureDesign.Starter());
            Expect("it starts whole", Wrong() == null);

            // The way from the skin to along-and-around and back.
            float Off()
            {
                float worst = 0f;
                for (float a = 0.05f; a < 0.96f; a += 0.05f)
                    for (float r = -150f; r <= 180f; r += 30f)
                        worst = Mathf.Max(worst, Mathf.Abs(ed.body.Inside(ed.body.Surface(a, r, out _))));
                return worst;
            }
            Expect($"every spot of the skin is found again ({Off():0.000} off at most)", Off() < 0.05f);

            int head = Drag(0.95f, new Vector2(0.35f, 0f));
            Expect($"holding the head and dragging up pulls it up with the cursor ({missed:0.000} m off)", head == 0 && missed < 0.02f);
            Expect("the creature stays whole (" + (Wrong() ?? "all of it") + ")", Wrong() == null);
            ed.EndSpineDrag();
            Start(CreatureDesign.Starter());
            int tail = Drag(0.04f, new Vector2(0.5f, 0.45f));
            Expect($"the tail goes up and forward over the back ({missed:0.000} m off)", tail == 4 && missed < 0.02f && Wrong() == null);
            var neighbour = ed.working.SectionAt(3) - ed.working.SectionAt(4);
            Expect($"the spine next to it follows, without tearing ({neighbour.magnitude:0.00} m apart)", neighbour.magnitude < FishDesign.Gap * CreatureDesign.Farthest + 0.01f);
            ed.EndSpineDrag();
            Expect("let go, it stands over the middle of the stand again", Mathf.Abs(ed.working.sections.Average(s => s.shift)) < 0.001f && Wrong() == null);
            Start(CreatureDesign.Starter());
            int belly = Drag(0.5f, new Vector2(0.25f, 0.15f));
            Expect($"the middle can be pulled too ({missed:0.000} m off)", belly > 0 && belly < 4 && missed < 0.02f && Wrong() == null);
            ed.EndSpineDrag();
            Start(CreatureDesign.Starter());
            Drag(0.95f, new Vector2(-3f, 0f), 40);
            Expect("the head stops at the floor (" + (Wrong() ?? "fine") + ")", Wrong() == null && ed.working.sections[0].rise < 0f);
            ed.EndSpineDrag();

            // From behind or in front it can only go up and down: no wild jumps.
            Start(CreatureDesign.Starter());
            ed.yaw = 180f; ed.PlaceCamera();
            var at0 = ed.working.SectionAt(0);
            ed.BeginSpineDrag(0);
            ed.PullTo(cam.ScreenPointToRay(cam.WorldToScreenPoint(ed.DotWorld(0) + new Vector3(0.6f, 0.2f, 0f))));
            Expect("seen from the front, dragging up lifts it and dragging sideways does nothing", Mathf.Abs(ed.working.SectionAt(0).x - at0.x - 0.2f) < 0.04f && Mathf.Abs(ed.working.SectionAt(0).y - at0.y) < 0.05f);
            ed.EndSpineDrag();

            // The arrow above the back raises the whole creature.
            ed.yaw = 90f; ed.PlaceCamera();
            Expect("the arrow above the back is found under the cursor", ed.HandleAt(ed.HandleScreen(102)) == 102);
            var shape = ed.working.sections.Select(s => s.rise).ToArray();
            float lift = ed.body.Lift;
            ed.BeginSpineDrag(102);
            bool raising = ed.DraggingBody;
            ed.Raise(0.2f);
            Expect("dragging it raises the whole body and keeps its shape", raising && ed.body.Lift > lift + 0.15f && ed.working.sections.Select(s => s.rise).SequenceEqual(shape) && Wrong() == null);

            // Pulled about wildly, by all its parts, it never breaks.
            var rnd = new System.Random(5);
            float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            string broken = null;
            int hits = 0, tries = 0;
            var clock = new System.Diagnostics.Stopwatch();
            int moves = 0;
            for (int c = 0; c < 12 && broken == null; c++)
            {
                var d = CreatureDesign.Starter();
                for (int k = 0; k < c % 5; k++) d.Lengthen(1);
                if (c % 3 == 2) d.legs.Clear();
                Start(d);
                for (int k = 0; k < 14 && broken == null; k++)
                {
                    clock.Start();
                    int i = Drag(R(0.03f, 0.97f), new Vector2(R(-0.9f, 0.9f), R(-0.9f, 0.9f)), 5);
                    clock.Stop();
                    tries++;
                    if (i >= 0) { hits++; moves += 5; }
                    broken = Wrong();
                    ed.EndSpineDrag();
                    broken = broken ?? Wrong();
                    // (Where it lies against itself a spot can be inside another bit of it, so only what sticks out is wrong.)
                    for (float a = 0.05f; a < 0.96f && broken == null; a += 0.1f)
                        if (ed.body.Inside(ed.body.Surface(a, 0f, out _)) > 0.08f) broken = $"its skin is lost at {a:0.00}: {ed.body.Inside(ed.body.Surface(a, 0f, out _)):0.00}, spine {string.Join(" ", Enumerable.Range(0, ed.working.sections.Count).Select(q => ed.working.SectionAt(q).ToString("0.00")))}";
                }
                if (broken != null) broken += " (creature " + c + ")";
            }
            Expect($"pulled about {tries} times at random it stays whole ({broken ?? "always"})", broken == null);
            Expect($"and it can nearly always be taken hold of ({hits} of {tries})", hits > tries * 0.9f);
            float ms = (float)clock.Elapsed.TotalMilliseconds / Mathf.Max(1, moves);
            Expect($"a pull is quick ({ms:0.0} ms)", ms < 25f);

            // Strange shapes, for looking at. Each one saves and loads, and walks.
            var shapes = new (string file, Color colour, (float along, Vector2 by)[] pulls, int longer)[]
            {
                ("65-spine-swan.png", new Color(0.95f, 0.6f, 0.35f), new[] { (0.95f, new Vector2(1.1f, -0.1f)), (0.95f, new Vector2(-0.1f, 0.3f)) }, 3),
                ("65b-spine-scorpion.png", new Color(0.45f, 0.75f, 0.45f), new[] { (0.04f, new Vector2(0.9f, 0.1f)), (0.04f, new Vector2(0.3f, 0.7f)) }, 4),
                ("65c-spine-hump.png", new Color(0.4f, 0.6f, 0.9f), new[] { (0.5f, new Vector2(0.6f, 0f)), (0.95f, new Vector2(-0.3f, 0f)) }, 2),
            };
            foreach (var (file, colour, pulls, longer) in shapes)
            {
                var d = CreatureDesign.Starter();
                d.bodyColor = colour;
                for (int k = 0; k < longer; k++) d.Lengthen(1);
                d.Add("crest", 0.5f, 0f);
                Start(d);
                foreach (var (along, by) in pulls) { Drag(along, by); ed.EndSpineDrag(); }
                ed.yaw = 115f; ed.pitch = 8f; ed.PlaceCamera();
                ed.HoverAt(ed.HandleScreen(0));
                Shot(file);
                Shot(file);
                var saved = ed.working.Clone();
                Expect($"{file}: whole ({Wrong() ?? "yes"}), and saved as it is", Wrong() == null && saved.sections.Select(s => s.shift).SequenceEqual(ed.working.sections.Select(s => s.shift)) && saved.sections.Any(s => Mathf.Abs(s.shift) > 0.05f));
            }
            ed.Close();
            var p = game.player;
            p.move = new Vector2(0f, 1f);
            var from = p.transform.position;
            for (int i = 0; i < 45; i++) game.Step(1f / 30f);
            Expect("a creature pulled out of shape walks off on the island", !ed.IsOpen && (p.transform.position - from).magnitude > 2f && p.body.Skin.Extent.max.y > 0.5f);
            Shot("65d-spine-walking.png");
            Debug.Log("[Spork] spine drag check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}
