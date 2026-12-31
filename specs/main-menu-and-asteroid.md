# Main menu and asteroid cutscene

**The game is called Odd Breed** (the user, 2026-12-28; it was Spork before, and Wild Form and Odd Form for a short while in between). The title is "ODD BREED" in plain glossy yellow letters. The code, folders and save file keep the old name; saves from the old name are brought along at the first start.

The game now opens on a main menu instead of dropping straight into the new-game screen. **New Game** plays a short cutscene: an asteroid crashes into an ocean, sinks, cracks open, and the first cell wiggles out. Then the new-game screen opens as it does today.

## Decisions (from the interview)

| Question | Answer |
|---|---|
| Menu buttons | New Game, Continue, Settings, Quit |
| Saving | Later, as its own feature. **Continue is shown greyed out** until saving exists. |
| Menu background | The planet in space, turning slowly among stars (the same planet as the cutscene) |
| Planet colours | Blue seas, purple land, pink sky (a pink glow round the planet's edge) |
| Cutscene length | Medium, about 20 seconds |
| What comes out | The starter cell, then the new-game screen opens |
| Skipping | **Hold to skip**: hold any key or the mouse for about 1 second while a small circle fills; letting go early resets it |
| Settings | Master volume, music volume, effects volume, difficulty (Easy, Regular, Hard; see `plans/difficulty.md`), fullscreen/windowed, screen resolution |
| Music | Claude makes a few short calm space tunes; the user picks one in the sound picker |
| Art | The user draws rough pictures; Claude refines them in the user's style (flat fill, soft darker outline, a few thin lines). The user's originals are never overwritten. |

## Player experience

### Main menu
- A solar system fills the middle-right: a boiling sun, five round, lit, turning planets of different kinds on glowing paths, a belt of rocks, a comet now and then, and stars and coloured space clouds behind. The third planet is home, with the seas and lands of the user's drawing.
- The title logo, ODD BREED, is at the top-left in glossy letters, one word above the other. The buttons are in a column below it, glossy, and swell when the mouse is over them.
- Calm space music plays at the chosen volume.
- **New Game** fades to black and starts the cutscene.
- **Continue** is greyed out, and hovering it says "Coming soon".
- **Settings** opens a panel over the menu:
  - three volume sliders (master, music, effects);
  - Easy, Regular or Hard (three buttons, with a line that says what it means);
  - a fullscreen toggle and a resolution dropdown;
  - a Back button.

  Settings are kept between runs in PlayerPrefs.
- **Quit** closes the game; in the editor it stops Play mode.
- In the cell stage, `Esc` opens a small pause panel with Resume, Settings and Main Menu.

### Asteroid cutscene (about 20 s)
1. **Space (0 to 4 s):** the planet in space, as on the menu. A faint glint appears far off.
2. **Approach (4 to 8 s):** the asteroid streaks toward the planet with a glowing trail. The camera follows it in.
3. **Entry (8 to 10 s):**
   - The asteroid burns through the pink sky: fire trail and a growing roar.
   - The camera shakes a little.
4. **Impact (10 to 12 s):**
   - A big splash on the blue sea, a white flash and a boom.
   - The camera drops under the water.
5. **Sinking (12 to 16 s):**
   - The asteroid sinks through the water in a rush of bubbles and settles on the bottom.
   - The underwater rumble fades down.
6. **Crack (16 to 19 s):**
   - Cracks glow across the asteroid and it breaks into pieces.
   - A tiny starter cell wiggles out toward the camera.
7. **Into the game (19 to 20 s):** a fade into the existing new-game screen (`CellStageGame.StartNewGame`).

The hold-to-skip circle appears in the bottom-right corner once the player starts holding. A skip goes straight to step 7.

## Art

The user draws rough versions of these pictures. Claude refines each one into a clean copy and keeps the user's rough.

| Picture | Rough (the user draws) | Refined (Claude makes) |
|---|---|---|
| Planet (the zigzags on it are left out) | `Art/Menu/PlanetRough.png` | `Art/Menu/Planet.png` |
| Asteroid | `Art/Cutscene/AsteroidRough.png` | `Art/Cutscene/Asteroid.png` |
| Asteroid pieces (3) | `Art/Cutscene/PieceRough1..3.png` | `Art/Cutscene/Piece1..3.png` |
| Title logo | `Art/Menu/LogoRough.png` | `Art/Menu/Logo.png` |

- **Getting started:** first Claude makes blank 512×512 see-through pictures for the roughs (1024×512 for the logo), plus simple placeholders, so everything runs before any drawing is done.
- **Shading:** all of them are shown with the existing `Spork/Sprite` shading.
- **Code-made effects:** stars, fire trail, splash, bubbles, flash, glowing cracks and camera shake are made in code. Nobody draws them.
- **The starter cell:** it comes out of the asteroid as a real `CellBody` (a bare cell), not a picture.

## Sound

- **Effects:** space hum, whoosh/roar on entry, splash and boom, underwater rumble, and a crack. They are made in code in the same way as `CellSounds`, through the effects volume.
- **Music:** about 3 short looping calm space tunes, made in code, through the music volume.
- **Sound picker:** the tunes are added to `Tools/sounds/index.html` as a new "music" kind (and the picker artifact updated), and the user chooses one. The others are removed afterwards.

## Files

- **New scripts:**
  - `Scripts/Menu/MainMenu.cs`: builds the menu UI, the planet backdrop and the buttons, and loads the cell stage.
  - `Scripts/Menu/SettingsPanel.cs`: the sliders, toggle and dropdown; reads and writes `GameSettings`. Used by the menu and the pause panel.
  - `Scripts/Menu/GameSettings.cs`: a static class for the volumes, fullscreen and resolution. It loads and saves PlayerPrefs and applies them (`AudioListener.volume`, separate mixer levels for music and effects through two AudioSource groups, `Screen.SetResolution`).
  - `Scripts/Menu/PlanetView.cs`: the turning planet card, the pink sky glow and the star field. Used by the menu and the cutscene.
  - `Scripts/Menu/AsteroidCutscene.cs`: phases like `Courtship` (Space, Approach, Entry, Impact, Sinking, Crack, Done) with `Step(dt)` for the batch checks, plus hold-to-skip (`SkipHold = 1f`).
  - `Scripts/Menu/MenuSounds.cs`: the cutscene effects and the menu music, made in code.
- **Changed:**
  - `CellStageGame.Start`: if the scene was loaded by New Game, play the cutscene first, then `StartNewGame()`.
  - `CellStageGame`: an `Esc` pause panel.
  - `CellSounds`: its sources go through the effects volume.
- **Scenes:** `Scenes/MainMenu.unity` (new) is built by a new `SporkBuilder.BuildMenu()`. `BuildAll` also builds it and puts it **first** in the build settings, ahead of `CellStage.unity`.
- **The cutscene's home:** it lives in the `CellStage` scene (it ends there and needs the new-game screen). It runs before the world is shown, so there is no scene load mid-cutscene.

## Out of scope

- Saving and loading, and a working Continue.
- Key rebinding, graphics quality settings and language.
- A cutscene for later stages, and an intro voice-over or text.
- Using another game's assets, names or look: everything here is Spork's own.

## End-to-end check

Add batch checks to `SporkBuilder`, run them with all the existing checks, and render previews:

- **`CheckMainMenu`:**
  - The menu scene is first in the build settings and has 4 buttons.
  - Continue is not interactable.
  - New Game leads to the cutscene.
  - The settings sliders change `GameSettings` and survive a reload of PlayerPrefs.
  - Quit is wired.
  - The pause panel opens on `Esc` and Main Menu goes back.
  - Previews: `23-main-menu.png` and `24-settings.png`.
- **`CheckAsteroidCutscene`:**
  - Stepping through, the phases run in order and the whole cutscene is 18 to 22 s.
  - The asteroid moves toward the planet, then sinks.
  - The pieces separate at Crack, and a cell appears and moves toward the camera.
  - It ends in the new-game screen (`mode == Editing`).
  - Holding skip for under 1 s does nothing, and over 1 s skips to the new-game screen.
  - Previews of the space, impact and crack shots: `25-cutscene-space.png`, `26-cutscene-impact.png` and `27-cutscene-crack.png`.
- **`CheckSounds`:** extended so the cutscene effects and music are built with real sound in them, and the music and effects volumes scale them.
- **By hand:** play from the menu in Unity:
  - New Game → cutscene → new-game screen → swim.
  - `Esc` → Main Menu → menu.
  - Settings changes stick after restarting Play mode.
