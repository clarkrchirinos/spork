# Tribe stage, piece 1: the view from above

First piece of the build order in `specs/tribal-stage.md`. Stops when it can be tried by hand.

## What you can do in it
Open the tribe stage's scene and press Play: five members (one is the chief) by a campfire on the beach. Move, turn and
zoom the view, pick members with a click, a box or a double click, and send them anywhere on the island.

## Steps
1. **`WayFinder`**: the island as a 3 m grid with the climbing and wading rules of `Island.Whole`. It keeps to ground
   that can be reached from home *and* left again, so nobody gets stuck below a cliff. Rocks block; walls and bridges are
   already understood (`walls`, `bridges`, `Changed`), though nothing builds them yet. It also finds the strangers'
   landing spots, since the check needs them.
2. **`Member` and `Village`**: a member walks its way, does what it was sent to do, then goes back to its job. Until
   piece 2 the jobs are only strolls (gatherers to the trees, guards round the village).
3. **`FarBody`**: a creature seen from far off is drawn as one piece (a few frozen walking poses, shared by everyone who
   looks the same) instead of 20 to 40. This is what makes a view of the whole island possible.
4. **`TribeCamera`, `Orders`, `TribeHud`, `TribeStageGame`**, and the scene, fifth in the build.
5. **Checks**: `CheckWayFinder`, `CheckTribeOrders`, `CheckTribeSpeed`; picture `81-village` and others.

## Not in this piece
Jobs that do anything, goods, buildings, day and night, saving, sounds, and getting here from the creature stage. The
strangers and wild creatures only exist as a stand-in crowd (typed code `crowd`), to see how fast it runs.

## Changed files that were there before
- `LandCamera.cs`: finding the ground under the pointer becomes a shared function; it works as before.
- `SporkBuilder.cs`, `SporkBuilder.Menu.cs`: the new scene is built, and is last in the build.
