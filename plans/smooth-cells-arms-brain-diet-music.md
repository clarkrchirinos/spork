# Smooth cells, arms, brain, diet and music

What the player asked for on 2026-12-24, and how it was done.

1. **The cell stage lagged.** Every cell, crumb, stone and puff of poison looked at every other one, each frame. Now each only
   looks at what is near it (a grid of squares), and nothing makes garbage in every frame. 35 to 65 ms a frame became 10 to 12.
   Checked by `CheckCellSpeed`; measured with `-speedCell`, which really swims through all four zones.
2. **Cell to fish took long.** The shore of the bay was worked out while the player waited. It is worked out ahead now, on all
   cores, while the cell stage is being played (`CheckBayAhead`): about 2.3 s became 1.3. The game stands still for half of that.
3. **Arms like legs.** In the creature stage's nest: click an arm, then drag the dots at its elbow and hand (longer, shorter,
   bent), or scroll over it (thicker, thinner). Both arms of a pair change together. `CheckCreatureArms`.
4. **Three more brain levels** in the creature stage: 8 instead of 5. After the fifth the body grows only a little, or it would be
   too big for its own nest.
5. **The store** says what it does: it keeps up to 100 of each thing, instead of 50.
6. **What the tribe eats follows its creature** (`TribeDiet`, `CheckTribeDiet`). Plant eaters: no meat, no fish, no fishing hut.
   Meat eaters: no fruit, no berries, no garden. Those who eat anything keep all of it. Where an idea needed what is gone, another
   pair makes it. An older save is changed over when it is opened, and what a removed building cost is given back.
7. **Tribe music and bird calls** (`TribeMusic`, `CheckTribeMusic`). Three tunes and three bird pieces without a beat are on the
   sound picker page. Picked and in the game: "At home" (Village 1) and "Morning meadow" (Birds 2). The game plays all that is in `Resources/Sounds/Tribe/Music` ("Tune …" and "Birds …" in turn), and is quiet
   while that folder is empty. Only what the player picks goes in.

## Putting the picks in

Copy the picked pieces into the folder and run `CheckTribeMusic`: it also hears whether they go round without a click. They load in
the background (`preloadAudioData: 0`, `loadInBackground: 1`), so that the stage doesn't open more slowly.
