using System.IO;
using System.Linq;
using Spork.Creature;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The arms in the creature creator: they can be made longer, shorter, thicker and bent, as the legs can.
    public static partial class SporkBuilder
    {
        [MenuItem("Spork/Check Creature Arms")]
        public static void CheckCreatureArms()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var ed = game.editor;
            var cam = game.cam.Cam;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            float ground = Spork.UI.CreatureEditor.StagePos.y;

            // Arms from before this could be done.
            var old = JsonUtility.FromJson<CreaturePart>("{\"id\":\"arms\",\"along\":0.78,\"around\":100,\"scale\":1,\"uid\":3,\"pairUid\":4}");
            Expect("arms of an older save are the plain ones", !old.Shaped && old.Elbow == CreaturePart.PlainElbow && old.Hand == CreaturePart.PlainHand && old.Thickness == 1f);

            game.dna = 60;
            game.OpenEditor();
            var arms = CreaturePartCatalog.Get("arms");
            ed.PlacePart(arms, 0.78f, 100f);
            // (Undone and done again: so that putting them on is a step of its own.)
            bool own = ed.Undo() && ed.Redo();
            var right = ed.working.parts.First(p => p.id == "arms" && !p.Left);
            var left = ed.working.Find(right.pairUid);
            Expect("arms go on as a pair, plain", own && left != null && left.Left && !right.Shaped && !left.Shaped);
            Expect("the words say what can be done with them", arms.description.Contains("longer") && arms.description.Contains("bend"));
            int paid = ed.budget;
            float Mirrored() { var (a, b) = (ed.body.ArmJoints(right.uid), ed.body.ArmJoints(left.uid)); Vector3 T(Vector3 v) => ed.body.Torso.InverseTransformPoint(v); Vector3 M(Vector3 v) => new Vector3(-v.x, v.y, v.z);
                return Mathf.Max((T(a.shoulder) - M(T(b.shoulder))).magnitude, (T(a.elbow) - M(T(b.elbow))).magnitude, (T(a.hand) - M(T(b.hand))).magnitude); }

            // The handles.
            ed.yaw = 90f; ed.pitch = 6f; ed.PlaceCamera();
            ed.Refresh();
            ed.HoverAt(new Vector2(-5000f, -5000f));
            Expect("no handles show when the cursor is away", Enumerable.Range(0, 3).All(j => !ed.LegHandleShowing(right.uid, j)));
            ed.HoverAt(ed.LegHandleScreen(right.uid, 1));
            Expect("an arm's three dots show when the cursor is near it", Enumerable.Range(0, 3).All(j => ed.LegHandleShowing(right.uid, j)));
            for (int j = 0; j < 3; j++)
            {
                var at = ed.LegHandleAt(ed.LegHandleScreen(right.uid, j));
                Expect("its " + new[] { "shoulder", "elbow", "hand" }[j] + " is found under the cursor", at.uid == right.uid && at.joint == j && at.arm);
            }
            foreach (float yaw in new[] { 90f, -90f })
            {
                ed.yaw = yaw; ed.PlaceCamera(); ed.Refresh();
                var seen = ed.VisibleArm(right.uid);
                Expect("the dots are on the arm that faces you (" + (yaw > 0 ? "one" : "other") + " side)", seen == (Vector3.Distance(cam.transform.position, ed.body.ArmJoints(right.uid).shoulder) < Vector3.Distance(cam.transform.position, ed.body.ArmJoints(left.uid).shoulder) ? right : left));
            }
            ed.yaw = 90f; ed.PlaceCamera(); ed.Refresh();

            // Longer.
            float reach0 = right.ArmReach;
            var hand0 = ed.body.ArmJoints(right.uid).hand;
            ed.MoveArmJoint(right.uid, 2, new Vector3(0.1f, 0f, 0.3f));
            var hand1 = ed.body.ArmJoints(right.uid).hand;
            Debug.Log($"[Spork] hand moved {ed.body.Torso.InverseTransformVector(hand1 - hand0)}, reach {reach0:0.00} to {right.ArmReach:0.00}");
            Expect("pulling the hand makes the arm longer", right.ArmReach > reach0 + 0.1f);
            Expect("and the hand goes where it is pulled", (ed.body.Torso.InverseTransformVector(hand1 - hand0) - new Vector3(0.1f, 0f, 0.3f)).magnitude < 0.06f);
            Expect($"the other arm does the same, the other way round ({Mirrored():0.000})", left.Shaped && left.ArmReach == right.ArmReach && Mirrored() < 0.01f);
            Expect("it costs nothing", ed.budget == paid);
            Expect("Undo and Redo know it", ed.Undo() && Mathf.Abs(ed.working.Find(right.uid).ArmReach - reach0) < 0.001f && ed.Redo() && ed.working.Find(right.uid).ArmReach > reach0 + 0.1f);
            right = ed.working.Find(right.uid);
            left = ed.working.Find(right.pairUid);

            // Pulled by the other hand it is the same.
            float reach1 = right.ArmReach;
            ed.MoveArmJoint(left.uid, 2, new Vector3(-0.1f, 0f, 0.1f));
            Expect("the left hand can be pulled as well", right.ArmReach > reach1 && Mirrored() < 0.01f);

            // Bent.
            var was = ed.body.ArmJoints(right.uid);
            ed.MoveArmJoint(right.uid, 1, new Vector3(0f, 0.15f, 0f));
            var bent = ed.body.ArmJoints(right.uid);
            Expect("pulling the elbow bends the arm and leaves the hand where it is", bent.elbow.y > was.elbow.y + 0.1f && Vector3.Distance(bent.hand, was.hand) < 0.03f && Mirrored() < 0.01f);

            // Thicker.
            float Wide() => ed.body.PartModel(right.uid).GetComponentsInChildren<Transform>().First(t => t.name == "upper arm").lossyScale.x;
            float thin = right.Thickness, wide0 = Wide();
            for (int i = 0; i < 4; i++) ed.ThickenArm(right, 0.1f);
            Expect($"scrolling makes it thicker ({wide0:0.00} to {Wide():0.00})", right.Thickness > thin + 0.35f && left.Thickness == right.Thickness && Wide() > wide0);
            for (int i = 0; i < 40; i++) ed.ThickenArm(right, 0.1f);
            Expect("up to a limit", Mathf.Approximately(right.Thickness, CreaturePart.Thickest));
            for (int i = 0; i < 60; i++) ed.ThickenArm(right, -0.1f);
            Expect("and thinner, down to a limit", Mathf.Approximately(right.Thickness, CreaturePart.Thinnest));
            for (int i = 0; i < 6; i++) ed.ThickenArm(right, 0.1f);

            // The ends of what can be done.
            ed.MoveArmJoint(right.uid, 2, new Vector3(0.5f, 0.5f, 9f));
            Expect($"an arm can only be so long ({right.ArmReach:0.00})", right.ArmReach <= CreaturePart.MaxArmBone * 2f + 0.001f && right.ArmReach > reach0 * 1.7f);
            for (int i = 0; i < 12; i++) ed.MoveArmJoint(right.uid, 2, new Vector3(0f, -0.4f, -0.1f));
            Expect($"and the hand never goes through the floor ({ed.body.ArmJoints(right.uid).hand.y - ground:0.00} m above it)", ed.body.ArmJoints(right.uid).hand.y > ground - 0.01f && ed.body.ArmJoints(left.uid).hand.y > ground - 0.01f);
            ed.Raise(-5f);
            Expect("not when the body goes down either", ed.body.ArmJoints(right.uid).hand.y > ground - 0.01f && ed.body.ArmJoints(right.uid).elbow.y > ground - 0.01f);
            for (int i = 0; i < 30; i++) ed.MoveArmJoint(right.uid, 2, ed.body.Torso.InverseTransformVector(ed.body.ArmJoints(right.uid).shoulder - ed.body.ArmJoints(right.uid).hand) * 0.3f);
            Expect($"or short ({right.ArmReach:0.00})", right.ArmReach >= CreaturePart.MinArmBone * 2f - 0.001f && right.ArmReach < reach0);

            // Moved over the body, and taken off and put on again.
            right.Shape(new Vector3(-0.42f, -0.1f, 0.2f), new Vector3(-0.6f, 0.1f, 0.62f), 1.4f);
            left.ShapeLike(right);
            ed.body.Build(ed.working);
            float along = right.along;
            var shape = (right.Elbow, right.Hand, right.Thickness);
            ed.MoveShoulder(right.uid, 0.6f, 80f);
            Expect("the shoulder slides over the body and the arm keeps its shape", Mathf.Abs(right.along - along) > 0.05f && left.along == right.along && Mathf.Approximately(left.around, -right.around) && (right.Elbow, right.Hand, right.Thickness) == shape && Mirrored() < 0.01f);
            ed.MoveShoulder(right.uid, 0.78f, 100f);
            var copy = right;
            ed.RemovePart(right);
            Expect("arms put back somewhere else keep their shape", ed.PlacePart(arms, 0.7f, 90f, 1f, copy) && ed.working.parts.Where(p => p.id == "arms").All(p => (p.Elbow, p.Hand, p.Thickness) == shape) && ed.working.parts.Count(p => p.id == "arms") == 2);
            right = ed.working.parts.First(p => p.id == "arms" && !p.Left);
            left = ed.working.Find(right.pairUid);

            // Saved and opened again; and they still do their work.
            var again = JsonUtility.FromJson<CreatureDesign>(JsonUtility.ToJson(ed.working));
            Expect("the shape is saved", again.parts.Where(p => p.id == "arms").All(p => (p.Elbow, p.Hand, p.Thickness) == shape) && ed.working.Clone().parts.Where(p => p.id == "arms").All(p => p.Shaped));
            var rest = ed.body.HandPoint;
            ed.body.armReach = 1f; ed.body.Animate(0f);
            Expect("long arms still reach up for fruit", ed.body.HandPoint.y > rest.y + 0.15f && CreatureStats.From(ed.working).grab);
            ed.body.armReach = 0f; ed.body.Animate(0f);

            // To look at: as they come, long and thick, long and thin and bent, short.
            Spork.UI.UiKit.CaptureWith(ed.Canvas, cam);
            (string name, Vector3 elbow, Vector3 hand, float thick)[] looks =
            {
                ("plain", Vector3.zero, Vector3.zero, 1f), ("strong", new Vector3(-0.42f, -0.12f, 0.12f), new Vector3(-0.55f, 0.08f, 0.62f), 1.7f),
                ("thin", new Vector3(-0.5f, 0.3f, -0.1f), new Vector3(-0.6f, 0.1f, 0.55f), 0.6f), ("short", new Vector3(-0.13f, -0.02f, 0.06f), new Vector3(-0.18f, 0.06f, 0.16f), 1.2f)
            };
            ed.yaw = 125f; ed.pitch = 10f; ed.PlaceCamera();
            foreach (var l in looks)
            {
                (right.elbow, right.hand, right.thickness) = (l.elbow, l.hand, l.thick);
                left.ShapeLike(right);
                ed.body.Build(ed.working);
                ed.HoverAt(ed.LegHandleScreen(right.uid, 1));
                for (int i = 0; i < 2; i++) Render(cam, Path.Combine(outDir, "60m-arms-" + l.name + ".png"));
            }
            Debug.Log("[Spork] creature arms check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}
