# Odd Breed

You begin as a single cell and end among the stars: cell → fish → creature → tribe → war → modern war → space.
(The repository is called Spork, the game's first name. The code still uses it.)

- **Engine:** Unity **6000.4.4f1**, Universal Render Pipeline 17.4, Input System 1.19. All packages come from Unity's own registry; the exact versions are in `Packages/packages-lock.json`.
- **System:** Windows 10 or 11, 64-bit.
- **No accounts, keys or servers.** The game needs no credentials, and there is no `.env` file.

## Set up (Windows, once)

1. Install **Git** with **Git LFS** (all pictures and sounds are in LFS), and Unity Hub:

   ```powershell
   winget install Git.Git GitHub.GitLFS Unity.UnityHub
   ```

2. In Unity Hub sign in (a free Personal license is enough). Then install exactly **6000.4.4f1** from the [Unity download archive](https://unity.com/releases/editor/archive), with **Windows Build Support (Mono)** if it is offered. Another version changes files all over the project.
3. Open a new terminal and get the project:

   ```powershell
   git lfs install
   git clone https://github.com/clarkrchirinos/spork.git
   cd spork
   git config user.name "Your name"
   git config user.email "the address of your own GitHub account"
   ```

   If you cloned before, run `git fetch`, switch to the branch you were told, and run `git lfs pull`.

Plan on about 5 GB of space, most of it Unity's `Library` folder. It is made on your computer and never committed.

## Play

**Double-click `Play.cmd`.** It finds Unity, makes the Windows game in `Builds\Windows`, and starts it. The first time takes several minutes. After that it only makes the game again when something has changed.

To work on the game, open it in Unity:

```powershell
.\Play.cmd editor
```

Then press **Play** at the top. It always starts at the main menu; **Spork > Play From Main Menu** switches that off, to try one scene by itself.

At the main menu press **New Game**. After a short scene (hold any key to skip it) you make your cell: drag a **mouth** onto it (it can't leave without one) and an **eye**, then press **Swim!** at the top right.

The game opens fullscreen. Alt+Enter, or Settings, puts it in a window. Settings also has the difficulty: on Easy everything hurts you half as much, on Hard twice as much.

If Unity is somewhere unusual, copy `unity-path.example.txt` to `unity-path.txt` and write the way to your `Unity.exe` there. That file stays on your computer.

Saved games are in `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Odd Breed`. The editor and the built game share them. Copy that folder before you try something risky.

## Controls

The game teaches each stage as you go. **Esc** pauses everywhere.

| Stage | Keys |
|---|---|
| Cell | W A S D, or hold the left mouse button, to swim. Space dashes (with a pulse jet). E calls a mate. Wheel zooms. |
| Fish | W A S D and the mouse. Space up, Ctrl down, Shift sprints. Hold left click to eat or bite. E calls a mate in the cave. |
| Creature | W A S D and the mouse. Space jumps (hold it to glide with wings), Shift sprints, left click bites, E uses or invites, B opens the creature book, Tab shows the pointer. |
| Tribe | W A S D or the screen edge moves the view, Q and E turn it, wheel zooms. Click or drag a box to pick, click to send. B builds, J jobs, M map, H lists all keys. |
| War | W A S D and the mouse. Shift runs, C ducks, Space jumps, left click shoots, right click aims, R reloads, H puts the gun away, E talks, G gives shells, V punches, Tab orders, M map. |
| Modern war | W A S D, Q and E, wheel. Click picks, right click sends. M sea map, H your city, Space the last event. Buildings, Street and Vehicles are at the bottom. |
| Space, flying | Mouse or A and D steer, W and S speed, Shift boosts, left click shoots, F scans, E lands, M star map. Wheel all the way in: the cockpit. |
| Space, on foot | W A S D and the mouse, Space, Shift. 1 to 4 choose a tool, left click uses it, F scans, E uses. |

### Shortcuts for testing

Type these words while playing. Jumps marked * save nothing.

| Where | Word | What it does |
|---|---|---|
| Cell | `lvlup` | on to the next zone |
| Cell | `gofish` | to the fish stage |
| Fish | `lvlup` | finishes the current goal |
| Creature | `lvlup` | more experience |
| Creature | `gotribe` | to the tribe stage |
| Tribe | `spark` | to the war stage* |
| Tribe or war | `modern` | to the modern war stage* |
| Tribe, war or modern war | `space` | to the space stage* |
| Space, after `space` | `gold`, `raid`, `felt` | 5,000 shells; pirates; the Smother takes a world |
| Space, after `space` | `heads`, `spider`, `boss` | one of the two guards, or the last fight, waits on the nearest world |

## Checks

The checks are editor methods that build parts of the game, play them and say `ok` or `WRONG`. Close the project in Unity first, then:

```powershell
.\Check.cmd CheckStars
.\Check.cmd CheckMainMenu CheckSaving CheckFlight
```

`Check.cmd` ends with "All passed" or "FAILED", and gives exit code 0 or 1. The whole output is in `Logs\checks`. In Unity the same checks are in the **Spork** menu.

- **Does it compile?** Any check answers that first. Start with `CheckStars`; it is quick.
- **What you changed:** run the checks of that stage. They are in `Assets/Spork/Editor/SporkBuilder.*.cs`, and most plans in `plans/` name theirs.
- **Known:** `CheckVehicleFights` has one WRONG line, "nobody stops them". It is older than this README.
- **Never** run Unity with `-nographics`: it writes blank pictures over real ones.
- There is no automatic check on GitHub yet, so put your check output into the pull request.

## Where things are

| Folder | What |
|---|---|
| `Assets/Spork/Scripts` | the game, one folder for each stage, and `UI` |
| `Assets/Spork/Editor` | what builds the scenes, and all checks |
| `Assets/Spork/Shaders`, `Art`, `Resources` | looks, pictures, sounds, ready-made creatures |
| `specs/` | what each stage should be, and what the maker decided |
| `plans/` | how each piece was built |

Scenes are made by the **Spork > Build …** menu items. Running one gives every object a new number, so commit a scene only if you meant to change it.

## When something goes wrong

- **Pink or missing pictures, no sound, tiny files:** Git LFS was missing. Run `git lfs install`, then `git lfs pull`.
- **"One or more packages could not be added … EPERM":** something, often a virus scanner, held a file while Unity unpacked it. Just start it again.
- **"This project is open in Unity":** close that Unity window; a project opens only once at a time.
- **"Unity 6000.4.4f1 was not found":** install that version, or use `unity-path.txt` (see Play).
- **License errors:** open Unity Hub, sign in, and look under Preferences > Licenses.
- **It could not be made:** the reason is near the end of `Logs\build.log`.
- **Files changed that you never touched:** the first import and making the game let Unity rewrite `Assets/Settings/*.asset`, `ProjectSettings.asset` and a few `.shader.meta` files. Don't commit them. Undo them with `git restore Assets/Settings ProjectSettings Assets/Spork/Shaders` (only if you changed nothing there yourself).
- **Everything is strange after switching branches:** close Unity, delete the `Library` folder, and open the project again.

## Working together

Read [AGENTS.md](AGENTS.md) first; it holds for people and for coding assistants. Open work is in the GitHub issues. Where the sounds and pictures come from is in [CREDITS.md](CREDITS.md).
