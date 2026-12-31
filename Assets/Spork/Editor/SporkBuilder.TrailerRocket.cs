using System.IO;
using System.Linq;
using Spork.ModernWarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The rocket of the trailer: plain, white and red, put together out of the blocks of the game's own ship maker, so that a player can build it, too.
    public static partial class SporkBuilder
    {
        static Design Rocket()
        {
            const float Small = 0.54f;
            Color white = new Color(0.97f, 0.96f, 0.93f), red = new Color(0.86f, 0.09f, 0.08f);
            var d = new Design { kind = 3, name = "Red Rocket", main = white, second = red };
            DesignPart Put(string id, Vector3 at, Quaternion lean, Vector3 stretch, bool twin = false)
            {
                var p = new DesignPart { id = id, key = d.parts.Count + 1, on = d.parts.Count == 0 ? 0 : 1, free = true, placed = true, twin = twin, at = at, lean = lean.eulerAngles, stretch = stretch };
                (p.at, p.stretch, p.foot, p.n) = (at * Small, stretch * Small, at * Small, Vector3.up);
                d.parts.Add(p);
                return p;
            }
            var up = Quaternion.Euler(-90f, 0f, 0f);
            // The hull, its nose, and the skirt it stands on.
            Put("block-egg", new Vector3(0f, 0.2f, 0f), up, new Vector3(2.9f, 2.9f, 4.3f));
            Put("block-cone", new Vector3(0f, 4.15f, 0f), Quaternion.identity, new Vector3(1.72f, 2f, 1.72f));
            // Four fins.
            var thin = new Vector3(0.2f, 2.5f, 2.1f);
            Put("block-wedge", new Vector3(1.75f, -2.6f, 0f), Quaternion.LookRotation(Vector3.up, Vector3.right), thin, true);
            Put("block-wedge", new Vector3(0f, -2.6f, 1.75f), Quaternion.LookRotation(Vector3.up, Vector3.forward), thin);
            Put("block-wedge", new Vector3(0f, -2.6f, -1.75f), Quaternion.LookRotation(Vector3.up, Vector3.back), thin);
            // Round windows, and one engine.
            Put("win-round", new Vector3(1.56f, 1.1f, 0f), Quaternion.LookRotation(Vector3.up, Vector3.right), Vector3.one * 2.4f, true);
            Put("win-round", new Vector3(0f, 1.1f, 1.56f), Quaternion.LookRotation(Vector3.up, Vector3.forward), Vector3.one * 2.4f);
            Put("win-round", new Vector3(0f, 1.1f, -1.56f), Quaternion.LookRotation(Vector3.up, Vector3.back), Vector3.one * 2.4f);
            Put("ship-thrusters", new Vector3(0f, -3.6f, 0f), Quaternion.identity, Vector3.one * 1.7f);
            return d;
        }

        /// (Nose and fins are filled with the brush, as in the maker.)
        static void Red(VehicleBody b, Design d)
        {
            foreach (var (part, number, side) in b.Panels.ToList())
                if (part.id == "block-cone" || part.id == "block-wedge") part.Fill(number, side, d.second);
        }

        /// Makes it, and shows it from two sides. (Into Logs/previews: from there it is taken to plans/trailer-ship.json.)
        public static void RocketPictures()
        {
            var g = OpenSpaceStage();
            g.hud.lessons.End();
            var d = Rocket();
            var v = new GameObject("rocket").AddComponent<VehicleBody>();
            v.Build(d, true);
            Red(v, d);
            string dir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "rocket.json"), JsonUtility.ToJson(d, true));
            v.Build(JsonUtility.FromJson<Design>(File.ReadAllText(Path.Combine(dir, "rocket.json"))), false);
            Debug.Log($"[Spork] rocket: missing {d.Missing() ?? "nothing"}, {v.Size.x:0.0} x {v.Size.y:0.0} x {v.Size.z:0.0} m, {JsonUtility.ToJson(d).Length} letters");
            PutShip(g, new Vector3(3000f, 2600f, 9000f), new Vector3(9000f, 4000f, 14000f), Vector3.up);
            g.StepLook(0.02f);
            g.view.gameObject.SetActive(false);
            g.ship.gameObject.SetActive(false);
            g.hud.canvas.enabled = false;
            for (int i = 0; i < 2; i++)
            {
                var c = g.cam.transform;
                v.transform.SetPositionAndRotation(c.position + c.forward * 58f - c.up * 11f, Quaternion.LookRotation(c.forward, c.up) * (i == 0 ? Quaternion.Euler(0f, 25f, 0f) : Quaternion.Euler(-20f, 45f, -30f)));
                v.Burn(i, 1f, 0.1f, g.cam);
                Render(g.cam, Path.Combine(dir, $"rocket-{i}.png"));
            }
        }

        /// In the trailer it stands and flies with its nose ahead, like a rocket, and not like a ship with a bow. turned: how the ending has it.
        static Quaternion NoseAhead(ModernEnding.Shot shot, Quaternion turned) => shot switch
        {
            ModernEnding.Shot.Dawn or ModernEnding.Shot.LetGo => turned,
            ModernEnding.Shot.Curve => turned * Quaternion.Euler(90f, 0f, 0f),
            ModernEnding.Shot.Streets => turned * Quaternion.Euler(62f, 0f, 0f),
            _ => turned * Quaternion.Euler(48f, 0f, 0f),
        };
    }
}
