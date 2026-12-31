# Sun, trail, egg, beach crawl and a new island each time

1. Sun: only the ball and its even glow. The little flames on its edge are gone.
2. Asteroid trail: nothing bends it sideways; the flames are long straight streaks.
3. Fish egg: one smooth shell in a random colour with a random design (spots, stripes, patches or rings).
4. Fish creator: the cell creator's music, while the creator is open.
5. Beach crawl: the belly lies on the sand and the fish tilts with the slope. Fins and tail bend up out of the sand.
6. Island: each arrival in the creature stage is on another island (`Island.Map`, 0 = the first one).
   - Always the same: the beach with your nest in the south, the forest with its lake, the hills with cliffs and a hilltop.
   - Different: the coast, which side the hills are on, the lake, the land's shape, trees, rocks, nests, bones.
   - `Island.Whole` only lets through islands with every feature, all reachable on foot from the nest.
   - The save keeps the number, so Continue brings back the same island.
7. Eating sounds: real recordings the user picked, both CC0. Fruit is "Apple crunch" (BigSoundBank #1114, 1.5 s, quiet); meat is "Juicy meat" (Freesound #234237, 1.257 s, no echo).

Checks: `CheckNewIslands` (new, in `CheckCreatureA`), `CheckFishObjectives`, `CheckFishMating`, `CheckFishSwimming`, `CheckMainMenu`, `CheckAsteroidCutscene`, then the full set (`CheckCellAndFish`, `CheckCreatureA`, `CheckCreatureB`).
