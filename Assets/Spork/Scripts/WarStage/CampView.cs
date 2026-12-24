using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.WarStage
{
    /// You raise your flag: the view flies up out of your eyes, your colour runs over the camp, and it flies back. Nothing else
    /// happens meanwhile. E, Space or a click goes on at once.
    public class CampView
    {
        /// Until it is up there; when your flag begins to go up; when it flies back, and when it is over.
        public const float Up = 1.35f, Raise = 0.3f, Back = 5.5f, Over = 6.5f;
        public readonly Camp camp;
        public float t;
        readonly WarStageGame game;
        readonly Vector3 middle, spot;
        readonly CreatureBody you;
        readonly Transform root;
        readonly RectTransform[] bars = new RectTransform[2];
        readonly Text words, more;
        public readonly Canvas canvas;
        float ring;
        bool cheered, flies;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));

        public CampView(WarStageGame g, Camp c)
        {
            game = g;
            camp = c;
            middle = Vector3.Lerp(c.at, c.flagAt, 0.45f) + Vector3.up * 1.4f;
            spot = Spot();
            root = new GameObject("camp view").transform;
            root.SetParent(g.transform, false);

            // Your chief, whom you can see from out there.
            var p = g.player;
            you = new GameObject("you").AddComponent<CreatureBody>();
            you.transform.SetParent(root, false);
            you.Build(g.data.war.chief);
            Headdress.Put(you, g.Colour, TribeDress.Home);
            TribeDress.Put(you, TribeDress.Home, g.Colour);
            you.groundAt = q => Island.Height(q.x, q.z);
            you.transform.position = p.transform.position;
            you.transform.rotation = Quaternion.LookRotation(Flat(spot - p.transform.position));
            var on = you.Surface(0.62f, 62f, out var out_);
            var gun = new GameObject("gun").AddComponent<GunBody>();
            gun.transform.SetParent(you.Torso, false);
            gun.transform.localPosition = on + out_ * 0.08f;
            gun.transform.localScale = Vector3.one * Soldier.GunSize;
            gun.Build(g.data.war.Gun);

            // (A canvas gives its object another kind of transform, so it has one of its own.)
            var host = new GameObject("camp view screen");
            host.transform.SetParent(root, false);
            canvas = UiKit.MakeCanvas(host, 25);
            for (int i = 0; i < 2; i++)
            {
                var bar = UiKit.Box(canvas.transform, "Bar", Color.black, null);
                bar.raycastTarget = false;
                bars[i] = bar.rectTransform;
            }
            words = UiKit.Label(canvas.transform, c.side == Side.Town ? "The town is yours!" : "This camp is yours!", 34, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            words.rectTransform.Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(0f, 76f));
            more = UiKit.Label(canvas.transform, "<b>E</b>  go on", 20, UiKit.Ink, TextAnchor.MiddleRight);
            more.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-300f, 14f), new Vector2(-40f, 76f));
            Pose();
        }

        /// Up behind you or round to a side, where no tree or hill is before the camp.
        Vector3 Spot()
        {
            var eye = game.player.Eye;
            var best = Vector3.zero;
            float least = float.MaxValue;
            var behind = Flat(eye - middle).sqrMagnitude > 1f ? Flat(eye - middle).normalized : -(Quaternion.Euler(0f, game.player.yaw, 0f) * Vector3.forward);
            for (int a = 0; a < 360; a += 20)
                foreach (var (far, high) in new[] { (15f, 8f), (13f, 9.5f), (11f, 11f) })
                {
                    var dir = Quaternion.Euler(0f, a, 0f) * behind;
                    var p = camp.at + dir * far;
                    p.y = Mathf.Max(camp.at.y, Mathf.Max(0f, Island.Height(p.x, p.z)) - 3f) + high;
                    float bad = Mathf.Abs(Mathf.DeltaAngle(0f, a)) / 60f + (15f - far) * 0.2f + Mathf.Abs(p.y - camp.at.y - 8f) * 0.15f;
                    foreach (var see in new[] { middle, camp.flagAt + Vector3.up * 3f }) bad += 5f * Hidden(p, see);
                    if (bad < least) (least, best) = (bad, p);
                }
            return best;
        }

        /// How many things stand between two points.
        int Hidden(Vector3 from, Vector3 to)
        {
            int n = 0;
            for (float k = 0.05f; k < 0.95f; k += 0.05f) { var p = Vector3.Lerp(from, to, k); if (Island.Height(p.x, p.z) > p.y - 0.4f) n++; }
            Vector2 a = new Vector2(from.x, from.z), d = new Vector2(to.x, to.z) - a;
            foreach (var o in game.island.obstacles)
            {
                if (!o.tree) continue;
                float k = Mathf.Clamp01(Vector2.Dot(o.at - a, d) / Mathf.Max(0.01f, d.sqrMagnitude));
                float y = Mathf.Lerp(from.y, to.y, k), wide = o.spread * 1.35f;
                if ((a + d * k - o.at).magnitude < wide && y < o.crown + wide * 1.6f) n++;
            }
            return n;
        }

        void Pose()
        {
            var p = game.player;
            var cam = game.cam.transform;
            float k = Smooth(t / Up) * (1f - Smooth((t - Back) / (Over - Back)));
            // Up there it goes slowly round the camp.
            var round = Quaternion.Euler(0f, Mathf.Max(0f, t - Up * 0.5f) * 3.2f, 0f);
            var there = camp.at + round * (spot - camp.at);
            var at = Vector3.Lerp(p.Eye, there, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 2.5f);
            at.y = Mathf.Max(at.y, Mathf.Max(0f, Island.Height(at.x, at.z)) + 0.6f);
            cam.SetPositionAndRotation(at, Quaternion.Slerp(p.Look, Quaternion.LookRotation(middle - at), Smooth(k * 1.5f)));
            game.cam.fieldOfView = Mathf.Lerp(FirstPerson.Wide, 54f, k);
            // (Your own head isn't in the way while the view leaves it.)
            bool out_ = (at - p.Eye).magnitude > you.Radius + 1.3f;
            if (you.gameObject.activeSelf != out_) you.gameObject.SetActive(out_);
            float bar = 88f * Mathf.Clamp01(k * 1.6f);
            bars[0].Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-900f, -400f), new Vector2(900f, bar));
            bars[1].Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-900f, -bar), new Vector2(900f, 400f));
            float says = Mathf.Clamp01((t - 1.1f) / 0.4f) * Mathf.Clamp01((Back + 0.3f - t) / 0.4f);
            words.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, says);
            more.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, says * 0.7f);
        }

        /// False when it is over.
        public bool Step(float dt)
        {
            var p = game.player;
            if ((p.usePressed || p.jumpPressed || p.shootPressed) && t > 0.5f) t = Mathf.Max(t, Back);
            p.LetGo();
            p.look = Vector2.zero;
            t += dt;
            if (t > Raise)
            {
                if (!flies) game.noises.Play(Noise.Flag);
                flies = true;
                camp.Wave(dt);
            }
            Colours(dt);
            // They are glad: you, and those of your squad who are here.
            float glad = Mathf.Clamp01((t - 1.6f) / 0.4f);
            you.Tick(dt, 0f);
            you.transform.position = p.transform.position + Vector3.up * (Mathf.Abs(Mathf.Sin(t * 5.4f)) * 0.45f * glad);
            you.Animate(t);
            int i = 0;
            foreach (var m in game.camps.squad.members)
                if (m.soldier.Standing && Flat(m.soldier.at - camp.at).magnitude < 34f)
                {
                    m.soldier.transform.position = m.soldier.at + Vector3.up * (Mathf.Abs(Mathf.Sin(t * 5.8f + ++i)) * 0.4f * glad);
                    m.soldier.body.Tick(dt, 0f);
                    m.soldier.body.Animate(t);
                }
            if (t < Over) { Pose(); return true; }
            End();
            return false;
        }

        /// A ring of your colour runs over the ground with it, and sparks fly from the flag.
        void Colours(float dt)
        {
            var puffs = game.look.puffs;
            var mine = game.Colour;
            if (camp.Front > 0.5f && camp.Front < 27f)
                for (ring += dt * 210f; ring > 1f; ring--)
                {
                    float a = puffs.R(0f, 6.283f);
                    var q = camp.flagAt + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * camp.Front;
                    q.y = Mathf.Max(0f, Island.Height(q.x, q.z)) + 0.15f;
                    puffs.Add(q, Vector3.up * puffs.R(0.6f, 2.2f), puffs.R(0.45f, 0.9f), 0.34f, 0.08f, mine, 0f, 0.9f);
                }
            if (cheered || camp.raised < 0.98f) return;
            cheered = true;
            game.noises.Play(camp.side == Side.Town ? Noise.Cheer : Noise.Won);
            var top = camp.flagAt + Vector3.up * (Camps.PoleHigh + 0.2f);
            for (int i = 0; i < 46; i++)
                puffs.Add(top, new Vector3(puffs.R(-1f, 1f), puffs.R(0.2f, 1.5f), puffs.R(-1f, 1f)) * 4.2f, puffs.R(0.8f, 1.6f), 0.17f, 0.09f, i % 3 == 0 ? new Color(1f, 0.82f, 0.3f) : i % 3 == 1 ? Color.white : mine, 3.4f, 1f);
        }

        public void End()
        {
            t = Over;
            foreach (var m in game.camps.squad.members) m.soldier.transform.position = m.soldier.at;
            root.gameObject.SetActive(false);
            CellAssets.Kill(root.gameObject);
        }
    }
}
