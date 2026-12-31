# Bug hunt and upgrades

Asked for: "go through my whole game find bugs and fix them, when you finish going through the whole game make it 10 times better."

## Bugs found by reading every stage (each gets a check)

1. Cell: Space on the pause screen saved up a dash that fired on Resume; the scroll wheel zoomed while paused.
2. Saving: a damaged save left Continue pressable but doing nothing; a crash mid-save could lose the save. Now the old save is kept as a backup and used if the new one can't be read.
3. Cell: the go-down-a-level testing code left a mate swimming in from the zone before.
4. Fish: "angry", "running away" and "chasing" timers mixed two clocks, so a fish that had come back later could stay angry or run for minutes.
5. Fish: a meat-eater was told to "follow the arrow", but with no meat lying about there was no arrow. Now it points at the nearest small fish.
6. Creature: after befriending one of a fierce nest, the others still attacked and you couldn't fight back.
7. Creature: when making friends, each creature only ever asked for two of the three moves.
8. Creature: calling a mate and walking off made it follow you anywhere, then laid the egg at the far-off nest. Now it gives up. It also carried on while the secret species maker was open.
9. Creature: being beaten in the same moment as filling the brain broke the ending.
10. Creature: creatures on the ground could bite you high in the air above them.
11. Creature: the golden marker over your nest filled the screen when the camera came close to it (right where you start).

## Upgrades

1. The game saves itself (every 2 minutes, after hatching, on leaving), only for games started from the main menu. New Game asks first if there is a save. Continue says what is saved.
2. Creature stage: an arrow to the nearest nest you haven't met (in the spec, not built until now), then to bone piles.
3. Creature book (B): every species, how it acts, friends and beaten counts, plus places, bone piles and parts found.
4. Fierce creatures go hunting shy and calm ones (in the spec, not built until now).
5. Fights feel like hits: damage numbers, a flinch and a small knock back. The screen edge pulses red when health is low.
6. Time of day on the island: day, golden evening, moonlit night with fireflies, dawn. The ending is at sunset.

New sounds are left out: those wait for picks on the sound picker.

## Checks

`CheckBugHunt` (cell, saving, fish), `CheckCreatureUpgrades` (creature stage), then `CheckCellAndFish` and `CheckCreature` in full.
