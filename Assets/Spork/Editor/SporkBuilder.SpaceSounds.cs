using System.Collections.Generic;
using System.Linq;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.SpaceStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// Check: every sound the user picked for the space stage is there, and is heard where and when it should be, and only then; several of one kind take turns; the
        /// heart gets louder as you come nearer.
        [MenuItem("Spork/Check Space Sounds")]
        public static void CheckSpaceSounds()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] space sounds: " + (ok ? "ok    " : "WRONG ") + what); }
            var before = SpaceSounds.find;
            float music = GameSettings.Music, effects = GameSettings.Effects;
            Beasts.tame = true;
            try
            {
                GameSettings.SetMusic(1f); GameSettings.SetEffects(1f);
                // What is there.
                var need = SpaceSounds.Tunes.Select(t => "Music/" + t).Concat(SpaceSounds.Loops).ToList();
                foreach (var s in SpaceSounds.Singles)
                {
                    int many = s == "Smombie" ? 4 : s == "Find" || s == "VoiceSmall" || s == "VoiceBig" || s == "VoiceClick" ? 3 : s == "Part" || s == "VoiceFlute" || s == "VoiceJelly" ? 2 : 0;
                    if (many == 0) need.Add(s); else for (int i = 1; i <= many; i++) need.Add(s + i);
                }
                var gone = need.Where(n => before(n) == null).ToList();
                Say(gone.Count == 0 && need.Count == 56, $"all {need.Count} picked takes are there{(gone.Count > 0 ? ", missing: " + string.Join(", ", gone) : "")}");

                SpaceSounds.find = n => null;
                var g = OpenSpaceStage();
                g.sounds.heard = new List<string>();
                foreach (var s in SpaceSounds.Singles) g.sounds.Once(s);
                Wait(g, 1f);
                Say(g.sounds.all.Count == 0 && g.sounds.heard.Count == 0, "what isn't there is silent, and nothing breaks");
                SpaceSounds.find = before;

                // Flying.
                g = OpenSpaceStage();
                g.hud.lessons.End();
                var on = g.sounds;
                on.heard = new List<string>();
                float Now(string n, bool tune = false) => on.Of(n, tune).source.volume;
                bool Heard(string n) => on.heard.Contains(n);
                Wait(g, 3f);
                Say(Now("Flying", true) > 0.05f && Now("Fight", true) == 0f && Now("Smother", true) == 0f && Now("Ending", true) == 0f, $"you fly: the calm tune ({Now("Flying", true):0.00})");
                float hum = Now("Engine");
                g.flight.throttle = 1f;
                Wait(g, 4f, null, f => { f.gas = 1f; f.boost = true; });
                Say(hum > 0.01f && Now("Engine") > hum, $"the engine hums, and more when you hurry ({hum:0.000}, {Now("Engine"):0.000})");
                Say(new[] { "WindBare1", "WindBare2", "WindBare3", "WindIce", "WindLife", "Rain", "Lance", "Smother", "Heart" }.All(n => Now(n) == 0f), "no wind in space, and none of the Smother");

                // The heart: louder the nearer you are.
                float last = -1f;
                bool grows = true;
                var says = new List<string>();
                foreach (float far in new[] { 120f, 70f, 50f, 30f, 15f, 5f })
                {
                    on.heartFar = far;
                    Wait(g, 1.5f);
                    grows &= far > SpaceSounds.HeartFar ? Now("Heart") == 0f : Now("Heart") > last;
                    last = Now("Heart");
                    says.Add($"{far:0} m: {last:0.000}");
                }
                on.heartFar = float.PositiveInfinity;
                Say(grows, "the heart gets louder as you come nearer (" + string.Join(", ", says) + ")");
                on.smotherFar = 10f;
                Wait(g, 5f);
                Say(Now("Smother", true) > 0.05f && Now("Flying", true) == 0f && Now("Smother") > 0.01f, "near the Smother: its own tune and its own sound");
                on.smotherFar = float.PositiveInfinity;

                // Everybody has a voice, and the takes take turns.
                var voices = g.peoples.all.GroupBy(SpaceSounds.VoiceOf).ToDictionary(v => v.Key, v => v.Count());
                Say(g.peoples.all.All(p => (p.temper == Temper.Pirates) == (SpaceSounds.VoiceOf(p) == "VoicePirate")) && voices.Count >= 5 && voices.All(v => SpaceSounds.Singles.Contains(v.Key)), "voices: " + string.Join(", ", voices.Select(v => $"{v.Key} {v.Value}")));
                on.heard.Clear();
                for (int i = 0; i < 4; i++) { on.Once("Find"); on.Step(1f); }
                Say(string.Join(" ", on.heard) == "Find1 Find2 Find3 Find1", "several of one kind take turns: " + string.Join(" ", on.heard));
                var friend = AtTheirs(g, p => p.temper == Temper.Friendly);
                on.heard.Clear();
                g.talk.Open(friend, false);
                Say(on.heard.Count == 1 && on.heard[0].StartsWith(SpaceSounds.VoiceOf(friend)), $"{friend.Big} say something when you talk to them ({string.Join(" ", on.heard)})");
                Answer(g, "Greet them");
                Say(on.heard.Count == 1, "and don't babble when you answer at once");
                g.talk.Close();

                // The weapons of the ship, a fight, and a hit.
                for (int i = 0; i < g.space.fittings.Count; i++) g.space.fittings[i] = 1;
                foreach (var (gun, name) in new[] { (0, "Cannon"), (1, "Burst"), (2, "Seeker"), (3, "Net") })
                {
                    on.heard.Clear();
                    g.skies.Take(gun);
                    g.skies.held = true;
                    Wait(g, 0.5f);
                    g.skies.held = false;
                    Say(Heard(name) && on.heard.All(h => h == name), $"{name}: heard {on.heard.Count} times in half a second");
                    Wait(g, 1f);
                }
                on.heard.Clear();
                g.skies.Attack(ThePirates(g), 1);
                Say(Heard("VoicePirate"), "pirates call you when they come");
                Wait(g, 3f);
                Say(Now("Fight", true) > 0.05f && Now("Flying", true) == 0f, $"a fight: its own tune ({Now("Fight", true):0.00})");
                g.skies.Hurt(0.05f);
                Say(Heard("Hurt"), "your ship is hit");
                foreach (var s in g.skies.ships.Where(s => s.foe).ToList()) s.Hurt(999f);
                Wait(g, 3f);
                Say(Heard("Beaten"), "a pirate ship falls apart");
                Wait(g, 11f);
                Say(Now("Fight", true) == 0f && Now("Flying", true) > 0.05f, "and a while later it is calm again");

                // The harbor, and the horn.
                on.heard.Clear();
                var town = OwnTown(g, 12);
                g.space.shells = 99999f;
                g.raids.Begin(TownOf(g, town), ThePirates(g), 2);
                Say(Heard("Horn"), "the horn when pirates set out for your town");
                g.space.raid = new Raid();

                // To another star.
                on.heard.Clear();
                g.space.course = g.stars.all.First(s => s.id > 0 && s != g.system.star && s.people < 0).id + 1;
                g.leap.Go();
                Say(Heard("Leap"), "a leap");
                for (int i = 0; i < 400 && g.leap.On; i++) g.Step(0.02f);

                // On the ground: each its own air.
                foreach (var (kind, life, want) in new[] { (PlanetKind.Desert, 0f, "WindBare"), (PlanetKind.Ice, 0f, "WindIce"), (PlanetKind.Moss, 0.9f, "WindLife") })
                {
                    g = OpenSpaceStage(null, Pilot("arms"));
                    on = g.sounds;
                    on.heard = new List<string>();
                    var p = Try((int)kind, 2, 4300 + (int)kind);
                    (p.life, p.air) = (life, 0.8f);
                    if (kind == PlanetKind.Ice) p.warmth = 0.1f;
                    var v = SetDown(g, p);
                    Wait(v, 3f);
                    var winds = on.all.Where(x => x.name.StartsWith("Wind") && x.source.volume > 0f).Select(x => x.name).ToList();
                    Say(winds.Count == 1 && winds[0].StartsWith(want), $"{kind}: {string.Join(", ", winds)}");
                    Say(Heard("Landing") && Now("Engine") == 0f && Now("Flying", true) == 0f, "   the landing was heard; now the engine is off, and only the planet is heard");
                    if (kind != PlanetKind.Desert) continue;

                    on.heard.Clear();
                    v.explore.scanPressed = true;
                    Wait(v, 0.1f);
                    bool early = on.heard.Any(h => h.StartsWith("Find"));
                    Wait(v, 2.5f);
                    Say(Heard("Scan") && !early && on.heard.Count(h => h.StartsWith("Find")) == 1, "the scanner, and what is new when its ring is done: " + string.Join(" ", on.heard));

                    for (int i = 0; i < 12; i++) if (!g.space.dared.Contains(90000 + i)) g.space.dared.Add(90000 + i);
                    foreach (Weapon w in System.Enum.GetValues(typeof(Weapon)))
                    {
                        var a = v.explore.arms;
                        a.drawn = false;
                        a.Take(w);
                        on.heard.Clear();
                        a.held = true;
                        Wait(v, 0.9f);
                        bool ok = w == Weapon.Lance ? Now("Lance") > 0.05f && on.heard.Count == 0 : Heard(w.ToString()) && Now("Lance") == 0f;
                        a.held = false;
                        Wait(v, 0.5f);
                        Say(ok && Now("Lance") == 0f, $"{Arms.Name(w)}{(w == Weapon.Lance ? ": for as long as you hold the button" : "")}");
                    }

                    // Waking it: the tree, the ice rock and the rain.
                    g.space.shells = 99999f;
                    on.heard.Clear();
                    (v.plan.air, v.plan.water) = (0.1f, 0f);
                    var wake = new Dictionary<Waking.Step, string> { [Waking.Step.Air] = "Tree", [Waking.Step.Warmth] = "Mirror", [Waking.Step.Water] = "IceRock" };
                    while (g.worlds.Can(v.plan) is Waking.Step s && wake.ContainsKey(s))
                    {
                        g.worlds.Begin(v.plan);
                        if (s == Waking.Step.Water)
                        {
                            Say(!Heard("IceRock") && Now("Rain") == 0f, "the ice rock is still falling");
                            Wait(v, Worlds.Falls + 0.5f);
                            Say(Heard("IceRock"), "it comes down");
                            Wait(v, 6f);
                            Say(Now("Rain") > 0.05f, $"and the long rain is heard ({Now("Rain"):0.000})");
                            break;
                        }
                        Say(Heard(wake[s]), wake[s]);
                        if (!Done(g, v.plan)) { Say(false, s + " doesn't get done"); break; }
                    }
                    Say(Heard("IceRock"), "so far the waking went");
                }

                // The settings, and the pause.
                GameSettings.SetMusic(0f); GameSettings.SetEffects(0f);
                Wait(g, 0.5f);
                Say(on.all.All(x => x.source.volume == 0f), "music and sounds turned off in the settings: silence");
                Say(on.all.All(x => x.source.ignoreListenerPause == x.music), "in the pause only the music goes on");
                GameSettings.SetMusic(1f); GameSettings.SetEffects(1f);

                // The harbor.
                g = OpenSpaceStage();
                g.hud.lessons.End();
                on = g.sounds;
                on.heard = new List<string>();
                g.space.shells = 99999f;
                g.harbor.Open();
                if (!g.harbor.IsOpen) { OwnTown(g, 12); var o = g.system.star.planets.Find(x => x.houses > 0); PutShip(g, o.at + (o.at.normalized * -1f + Vector3.up * 0.3f).normalized * (o.radius + 80f), o.at + Vector3.up * o.radius * 3f, -o.at.normalized); g.harbor.Open(); }
                g.harbor.Buy(Fitting.Shield);
                Say(g.harbor.IsOpen && Heard("Part1"), "a new part from the harbor");
            }
            finally { SpaceSounds.find = before; GameSettings.SetMusic(music); GameSettings.SetEffects(effects); Beasts.tame = false; Tidy(); }
            Debug.Log(fails == 0 ? "[Spork] space sounds check PASSED" : $"[Spork] space sounds check FAILED x{fails}");
            if (Application.isBatchMode && fails > 0) EditorApplication.Exit(1);
        }
    }
}
