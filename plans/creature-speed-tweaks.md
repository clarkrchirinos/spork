# Creature stage: speed, shy, giants, eating, footsteps

## Why it lagged (measured by `CheckCreatureSpeed`)
- The camera took about 14 ms a frame: `Island.Blocked` worked out the ground height at every tree, for 24 points.
- Drawing took 33-47 ms: about 2,000 tree, rock and grass pieces, each a separate object with its own tint.

## Changes
1. `Island`: remember each obstacle's foot height, and look obstacles up in a grid of squares instead of all of them.
2. `Island`: join trees, rocks and grass into one mesh per square of the island, coloured from the mesh corners
   (`Spork/LandGround`, with an optional shine so trees look the same as before).
3. `CellAssets.Tint`: wild creatures and food share one material per colour, so the graphics card can draw them together.
4. Shy creatures run only when the player sprints toward them close by, or attacks them.
5. Giants: slower than a walking player.
6. Beaten creatures can be eaten bite by bite by a mouth that eats meat. Not befriended ones.
7. Footsteps quieter.
8. Checks: `CheckCreatureSpeed`, and new steps in the food and fighting checks.
