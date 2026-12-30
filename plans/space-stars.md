# Space stage, piece 4: more worlds, all the stars, the map, leaping, saving

The user, 2026-12-29: "make sure it all looks amazing, make more options for the worlds to be and make challenges for most of them.
give the worlds (if habitable) small or big creatures." Challenges and creatures: see `space-explore.md`.

## More worlds
- Six more kinds (18): **glow** (night-blue ground, lit from within), **bloom** (meadows of petals), **marsh** (pools, reeds, mist), **spring** (hot pools
  ringed in blue, green, yellow and red), **rust** (old iron plates), **marble** (pale stone with colored veins).
- Four more landforms (12): **columns** (six-sided steps), **cones** (hills with a hole on top), **swirls** (ridges wound up like shells), **pools** (basins on basins).
- A **wonder** on about half of them: floating rocks, a giant's bones, ruins, geysers, one enormous growth, or lights that rise from the ground.
- Suns of many colors, each star with its own sky.

## Stars
- `Stars`: 300 of them out of the game's number, on two arms round a bright middle. Yours is a bit outside. Kinds and shapes of all planets are dealt
  out at once (only numbers), so that no neighbors are alike; a star itself is made when you go there.
- Engines reach 11, 15, 21, 30 light years. With the best one every star can be reached, with the first at least 40.
- A planet's number in the save: star * 8 + its place, so what was known of the first star stays right.

## Map (M)
- The whole picture: colored clouds of the arms, all stars in their own light, yours with a ring, what your engine reaches bright and the rest dim.
  Drag or keys move it, the wheel zooms. Click a star: its name, how far, its planets as small balls (if you have been there), and **Set course**.
- Signs: been there (ring), challenge done (small star). Planets can be named there.

## Leaping
- With a course set the arrow shows the way. Hold Shift: the ship turns there by itself, light stretches, and about 4 seconds later you are there. The new star
  is put up a piece each frame meanwhile.

## Saving
- `SaveData.space`. Autosave as in the other stages, after landing, leaping and leaving. Continue comes back to the same spot over the same star.
- Ways in: **Fly on** on the modern war's last card, **Space** in its pause panel once you have flown, Continue, the test word (saves nothing).
- Way back: **Your world** in the space stage's pause panel opens the modern war again.

## Checks
`CheckStars`, `CheckSpaceStart`, `CheckSpaceSaves`, `CheckLeap`, `CheckStarMap`; `CheckSitesA/B`, `CheckFlight`, `CheckVisit` again; sheets of all kinds.
