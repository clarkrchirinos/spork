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

Again that day, with the new gun parts, the arm and the shells: war stage 11 ms going round the island, creature stage 12, fish stage 10.

## The cell stage (2026-12-24)

The cell stage numbers above were wrong: the measuring tool sat in the cell maker, where nearly nothing moves. Really swimming
through the four zones (`-speedCell`) it was 35, 65, 46 and 42 ms a frame, with 400 to 530 KB of garbage in each. Every creature,
crumb, stone and puff of poison looked at every other one. Now each looks only at what is near: 9, 10, 10 and 10 ms, 1 to 3 KB.

Loading (`-speedLoad`, or the `LOADING` lines of any run): cell to fish took about 2.3 s with the game standing still for 1.1, now
1.3 s and 0.5. The shore is worked out on all cores while the cell stage is played. The others: cell 1 s, creature 1.5, tribe 1.5.

With the new light (2026-12-25, `plans/real-light.md`): cell stage 9 to 11 ms, fish 10, creature 11, tribe 8, war 13 going round the island.
