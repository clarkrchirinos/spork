# The sailing story (piece 6c), and a better-looking war stage

(The toy-size story below was replaced the same day: see `plans/war-kin-and-story-two.md`.)

The user, 2026-12-23: *"continue working on the war stage and make it look better."*

**The story** (35 s, after your first gun; hold any key to skip). The four islands small as toys on the sea, in their real shapes:
1. Long ago boats leave your island for the three others, with dotted lines behind them.
2. Three days and nights go by; the boats and the lines disappear.
3. You send everyone a picture of your own gun, on a board on a raft.
4. The big guns and the best ones jump for joy and hold up guns. The thick walls and the weak town shake their heads, and one raft is sent back.
5. "And that is how the war began." Then you are outside.

It is told once; closed in the middle, it begins again (`WarSave.story`). Code: `SailingStory`.

**Looks**
- The other three islands stand on the horizon, about where the sea map has them, with lamps at night (`FarLands`, shader `FarLand`). The view now goes 1000 m far.
- White birds over the shore; a shot frightens them (`Gulls`).
- The gun is of beaten metal, gold and real wood grain (`Craft.Kind.Iron`; `_Fine` makes the grain finer on small things).
- The sea is clear and blue near by. Its haze was worked out only at the corners of the sheet, so it covered everything; the war stage now does it for each spot (`_TrueFog` in `LandWater`). The creature and tribe stages still have the old haze.
- A mark for every shot left, on a dark panel at the lower right.

Checks: `CheckStory`; pictures 109a and on.
