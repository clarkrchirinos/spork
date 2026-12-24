# The game lagged

Measured on the real, running game (1920 x 1080, waiting for the graphics card each frame), on a quiet computer: menu 5 ms,
cell stage 8, fish stage 9, creature stage 10 (walking, 81 wild creatures), tribe stage 6, war stage 8. 16 is smooth.

- The game had no limit on frames a second and kept the whole computer busy. `FrameLimit` sets it to what the screen shows.
- Checks in copies of the project ran while the game was being played. They now run at the lowest priority, and one at a time
  while the player's own Unity is open.
- Not fixed: now and then Unity's own reading of Windows devices (`NewInputUpdate`) stalls for 0.06 to 0.25 s, with no key
  or mouse events and no script of ours running. Which device sets it off is not known.

Measuring again: `SporkPlaySpeed.Measure` (batch mode, without `-quit`; lines with `[Spork] play`) for every stage,
`-speedSave <file>` to go round the island with a copy of a save, `-speedLimited` to keep the limit on.
`SporkBuilder.MeasureWarSpeed` says what each part of the war stage costs.

Measured again on 2026-12-24, after the better looks (a quiet computer, moving about): menu 5 ms, cell stage 8, fish stage 10,
creature stage 10, tribe stage 7, war stage 6 at home and 11 going round the island. The device stall above is still there.
