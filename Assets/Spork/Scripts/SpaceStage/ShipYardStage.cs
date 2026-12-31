using System.Collections.Generic;
using Spork.ModernWarStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// Your ship in the ship maker, out here: space is put away for as long as it is open. What the ship can do doesn't change with its looks.
    public class ShipYardStage : MonoBehaviour, IMakerHost
    {
        SpaceStageGame game;
        public DesignMaker maker;
        readonly List<Design> pages = new List<Design>();
        (Color sky, Color side, Color ground, float near, float far, CameraClearFlags clear, Color light, float strong, Vector3 at, Quaternion turn, float wide) was;

        public bool IsOpen => maker != null && maker.IsOpen;
        public Camera Eye => game.cam;
        public Color Colour => SpaceSave.ColourOf(game.data);
        public int Number => game.data.map;
        public Light Sun => game.system.sunlight;
        public List<Design> Book(int kind) => pages;
        /// (Whoever got this far may use every part.)
        public bool Has(DesignPartDef d) => true;
        /// (Silent out here, until its sounds are chosen.)
        public void Sound(string name, float loud, float pause) { }

        public static ShipYardStage Make(SpaceStageGame g)
        {
            var s = new GameObject("Ship yard").AddComponent<ShipYardStage>();
            s.game = g;
            s.maker = new GameObject("Ship maker").AddComponent<DesignMaker>();
            s.maker.transform.SetParent(s.transform, false);
            s.maker.Init(s);
            return s;
        }

        public void Open()
        {
            pages.Clear();
            pages.Add(game.space.ship.Clone());
            var (c, sun) = (game.cam, game.system.sunlight);
            was = (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, c.nearClipPlane, c.farClipPlane, c.clearFlags, sun.color, sun.intensity, c.transform.position, c.transform.rotation, c.fieldOfView);
            Space(false);
            (c.nearClipPlane, c.farClipPlane) = (0.05f, 400f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (new Color(0.62f, 0.6f, 0.66f), new Color(0.5f, 0.45f, 0.46f), new Color(0.38f, 0.32f, 0.3f));
            (sun.color, sun.intensity) = (new Color(1f, 0.95f, 0.86f), 1.7f);
            maker.Open(0, Done, 3);
        }

        void Space(bool on)
        {
            game.system.gameObject.SetActive(on);
            game.skies.gameObject.SetActive(on);
            game.hud.gameObject.SetActive(on);
            game.DustShows(on);
            if (!on) { game.ship.gameObject.SetActive(false); game.cockpit.gameObject.SetActive(false); }
        }

        void Done()
        {
            var (c, sun) = (game.cam, game.system.sunlight);
            (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (was.sky, was.side, was.ground);
            (c.nearClipPlane, c.farClipPlane, c.clearFlags, c.fieldOfView) = (was.near, was.far, was.clear, was.wide);
            c.transform.SetPositionAndRotation(was.at, was.turn);
            (sun.color, sun.intensity) = (was.light, was.strong);
            Space(true);
            var d = maker.Design;
            if (d.Missing() is string need) game.hud.events.Add($"That one can't fly: it still needs {need}. Your ship stays as it was.", 10f);
            else { game.Rebuild(d.Clone()); game.hud.events.Add("Your ship looks new.", 6f); }
            game.StepLook(0f);
            game.Keep();
        }

        public void Close() { if (IsOpen) maker.Finish(); }
        public void Step(float dt) => maker.Step(dt);
    }
}
