using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.ModernWarStage
{
    /// The mornings to go back to when the last city is lost: every dawn the game is kept beside the save, if no enemy is in or near a city
    /// of yours. The last three of them stay, and the very first one.
    public class Mornings
    {
        public class Morning { public SaveData data; public Texture2D picture; public int Day => data.modern.days + 1; }

        public const int Last = 3;
        /// How near no enemy may be, how long after dawn it still tries, and how long the view rises before the card comes.
        const float Calm = 130f, Tries = 150f, Rise = 3.2f;

        readonly ModernWarGame game;
        ModernSave M => game.data.modern;
        float before, trying, clock;
        FallenCard card;
        readonly List<Morning> shown = new List<Morning>();
        /// The last city is lost: nothing else happens any more.
        public bool CardShowing { get; private set; }
        public FallenCard Card => card;
        /// How many mornings it has kept (for the checks).
        public int kept;

        public Mornings(ModernWarGame g, bool first)
        {
            game = g;
            if (M.game == 0) M.game = Guid.NewGuid().GetHashCode() | 1;
            before = g.day.time;
            // (The very first one: as soon as everything stands. Also for a save from before there were mornings.)
            if (first || ReadOne(0) == null) trying = float.MaxValue;
        }

        bool Allowed => AutoSave.On && !game.trial;

        // ---------- Keeping ----------

        static string Name(int slot, string end) => Path.Combine(Path.GetDirectoryName(SaveGame.FilePath) ?? "", Path.GetFileNameWithoutExtension(SaveGame.FilePath) + "-morning-" + slot + end);

        /// Is no enemy in or near a city of yours, and all well?
        public bool Quiet
        {
            get
            {
                if (game.raids.Going && !game.raids.Leaving) return false;
                foreach (var t in game.towns.Held)
                {
                    if (t.progress > 0f || !game.towns.HallOf(t).Stands) return false;
                    foreach (var v in game.fleet.others) if (v.Alive && v.Team != 0 && !v.calm && !game.raids.guards.Contains(v) && (v.at - t.At).magnitude < Calm) return false;
                }
                return game.towns.Held.Any();
            }
        }

        public void Step(float dt)
        {
            if (CardShowing) { Show(dt); return; }
            float now = game.day.time;
            if (before < DayCycle.DawnAt && now >= DayCycle.DawnAt) { M.days++; trying = Tries; }
            before = now;
            if (trying <= 0f) return;
            trying -= dt;
            clock += dt;
            if (clock < 2f || !Quiet || !Allowed) return;
            bool first = ReadOne(0) == null;
            Keep(first ? 0 : 1 + (M.days - 1) % Last);
            trying = 0f;
        }

        void Keep(int slot)
        {
            try
            {
                game.Gather();
                game.data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                Directory.CreateDirectory(Path.GetDirectoryName(Name(slot, "")));
                File.WriteAllText(Name(slot, ".tmp"), JsonUtility.ToJson(game.data));
                File.WriteAllBytes(Name(slot, ".jpg"), Picture());
                if (File.Exists(Name(slot, ".json"))) File.Replace(Name(slot, ".tmp"), Name(slot, ".json"), null); else File.Move(Name(slot, ".tmp"), Name(slot, ".json"));
                kept++;
            }
            catch (IOException e) { Debug.LogWarning("[Spork] couldn't keep this morning: " + e.Message); }
            catch (UnauthorizedAccessException e) { Debug.LogWarning("[Spork] couldn't keep this morning: " + e.Message); }
        }

        /// Your city as it is just now, small.
        byte[] Picture()
        {
            const int w = 360, h = 216;
            var at = game.towns.Held.First().At;
            var eye = new GameObject("morning camera").AddComponent<Camera>();
            eye.enabled = false;
            eye.CopyFrom(game.cam);
            eye.enabled = false;
            eye.targetTexture = null;
            (eye.nearClipPlane, eye.farClipPlane, eye.fieldOfView) = (1f, 900f, 40f);
            var look = Quaternion.Euler(34f, game.view.yaw, 0f);
            eye.transform.SetPositionAndRotation(at + Vector3.up * 3f - look * Vector3.forward * 78f, look);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            RenderPipeline.SubmitRenderRequest(eye, new RenderPipeline.StandardRequest { destination = rt });
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = was;
            var jpg = tex.EncodeToJPG(86);
            rt.Release();
            CellAssets.Kill(rt);
            CellAssets.Kill(tex);
            CellAssets.Kill(eye.gameObject);
            return jpg;
        }

        /// One that was kept, if it belongs to this game and can be read.
        SaveData ReadOne(int slot)
        {
            try
            {
                var file = Name(slot, ".json");
                if (!File.Exists(file)) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
                return d != null && d.stage == ModernWarGame.SceneName && d.modern != null && d.modern.game == M.game && d.modern.days <= M.days ? d : null;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Spork] couldn't read a morning: " + e.Message);
                return null;
            }
        }

        /// The last three, the newest first; and the very first one after them, if it isn't among those.
        public List<Morning> All()
        {
            var all = new List<Morning>();
            for (int i = 0; i <= Last; i++)
            {
                var d = ReadOne(i);
                if (d == null) continue;
                var m = new Morning { data = d };
                if (File.Exists(Name(i, ".jpg"))) { m.picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp }; m.picture.LoadImage(File.ReadAllBytes(Name(i, ".jpg"))); }
                all.Add(m);
            }
            return all.OrderByDescending(m => m.data.modern.days).ToList();
        }

        // ---------- The last city has fallen ----------

        public void Fallen()
        {
            if (CardShowing) return;
            CardShowing = true;
            clock = 0f;
            game.hud.canvas.enabled = false;
            game.view.LookAt(Vector3.Lerp(game.view.focus, Vector3.zero, 0.35f), 620f);
            shown.AddRange(All());
        }

        void Show(float dt)
        {
            clock += dt;
            if (clock < Rise) return;
            if (card == null)
            {
                card = new GameObject("Fallen card").AddComponent<FallenCard>();
                card.Build(shown, m => MainMenu.Load(SaveGame.Open(m.data)));
            }
            card.Step(dt);
        }

        public void Clear() { foreach (var m in shown) if (m.picture != null) CellAssets.Kill(m.picture); shown.Clear(); }
    }
}
