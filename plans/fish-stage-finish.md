# Finish the fish stage

Spec: `specs/fish-stage.md`. Branch: `feat/fish-and-creature-stages`.

## Where it stands (2026-12-20)

Build-order steps 1–7 are in the code: design and body, bay, swimming and camera, food, HUD and brain bar, cave and objectives, other fish, ink, maker (`sporkfsh`), mating and egg, hand-off from the cell stage, shore crawl and the "comes next" card. Preview pictures 40–49 exist in `Logs/previews` (last made 2026-12-20). The checks (`SporkBuilder.CheckFish`) have not been re-run since the move to `D:\Spork`.

Missing against the spec:

1. **Sounds (step 8).** `FishSounds` has only swish ("Tail whoosh"), crunch ("Potato chip") and the mating call. Not yet made: ink squirt, dash whoosh, brain-grows chime, cave "home" chime, intruder alert, hurt, beach splash/crawl, and about 3 calm sea tunes. `CheckSounds` does not cover fish sounds. `Tools/sounds/index.html` has no fish tab (the earlier picks came from a page that is not in the repo).
2. **Drawings (step 9).** There's no `Spork > Refine Fish Art` menu and no `SandRough`/`RockRough`/`CaveRough.png`. `Sand.png`, `Rock.png` and `Cave.png` already exist.
3. **Whole run by hand (step 10).** Clark does this.

## Steps

0. Re-run `CheckFish` (needs the Unity Editor closed on `D:\Spork`, or run from its menu) and fix anything the move broke.
1. Sounds: add a Fish stage tab to `Tools/sounds/index.html` with 2–3 options for each missing effect and 3 sea tunes. Clark picks. Then build the picks in `FishSounds`, wire them into `FishPlayer`, `Ink`, `FishStageGame`, `ShoreCrawl` and the intruder, and extend `CheckSounds`.
2. Drawings: blank rough files plus a `Spork > Refine Fish Art` menu that never overwrites a rough.
3. Commit each step on its own (`feat:`), then hand over for the by-hand run.

## Check

`D:\6000.4.4f1\Editor\Unity.exe -batchmode -projectPath D:\Spork -executeMethod Spork.EditorTools.SporkBuilder.CheckFish -quit -logFile <file>`, then count the `: ok` and `WRONG` lines. The Editor must be closed. Never pass `-nographics`: the previews come out blank, and the studio render overwrites `Art/Fish/Parts/*.png` with blank icons. `BuildFishStage` rewrites `Scenes/FishStage.unity` with new object IDs, so discard that diff unless the scene really changed.

2026-12-20 run: 218 ok, 0 WRONG, no errors; previews 40–52 look right.
