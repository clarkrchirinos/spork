# The boat, the sea map and three more islands (war stage, piece 6a)

The user, 2026-12-23: *"continue working on the war stage."* Piece 6 of the spec is big, so it is built in three: **6a** the boat, the map and three more islands with camps; **6b** the three towns with their own ways of fighting; **6c** the sailing story.

## What you get
- **A boat** on the beach near your village, with a mark on the strip. **E** beside it opens the sea map.
- **The sea map** (also **M**, anywhere, to look): four islands as they really are, whose they are, how hard, how many camps are yours, and where you are. **Sail here** takes you there.
- **Sailing:** you stand on the raft with your squad, the beach grows small, it gets dark, and the other island comes nearer.
- **Three more islands,** always the same ones in one game: the tribe with the thick walls, the one with the big guns, and the one that is good at everything. Three camps each, a little harder every island. On the beach: your boat and a workbench.
- **Beaten there:** your squad carries you to the boat, and you wake up at home, as before.
- **Sailing isn't possible in a fight.**

## Who lives where
Friends of the tribe stage in order: best = the weak town (home), second = thick walls, third = big guns, least = good at both (they also have the camps at home). Without a tribe stage: from the library.

## Building it
- `WarSave`: `at` (0 home, 1 to 3), `isles` (map, tribe, colour, camps), `sailing`, `tell` (news for after the crossing).
- `WarStage/Isles.cs`: choosing the islands and tribes. `WarStage/Boat.cs`: finding the beach, the raft, leaving and arriving.
- `UI/WarMap.cs`: the map. `WarStageGame`: one island at a time; another one is the same scene loaded again (`Travel`).
- Off home there is no village, discovery, targets or weak town.

## Check
`CheckIsles`: islands and tribes are different and stay the same; each has three camps and a beach that can be walked to; sailing there and back keeps camps, squad, guns, parts; not in a fight; beaten away = awake at home with the losses kept; Continue on another island; old saves get their islands; how long a crossing takes. Pictures 105a and on.
