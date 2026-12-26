# Seven islands in one sea (modern war stage, piece 2)

Proves the big risk of `specs/modern-war-stage.md` first: all seven islands at once, from close by until they are toys, fast enough.
After this piece the user looks at it, before anything is built on it.

## What you get
- Typing `modern` in the tribe or war stage shows the sea at once and saves nothing.
- Your island in the middle, just as it was; six others close round it, with straits of about 60 to 100 m, each with another outline (`Coastline`):
  long, horseshoe, three arms, hourglass, starfish, drop. (Changed on 2026-12-26 at the user's wish; they were round and 650 to 850 m off.)
- W A S D, Q and E and the wheel as in the tribe stage; the wheel goes on until all islands are in view, with a coloured flag over each city.
- **M**: the sea map, a click goes there. **H**: your city. **Esc**: the pause panel.
- A **pretend world**, only to measure and look at: 13 cities of plain buildings, a free place on each island, and 120 vehicles that go round.
  (The check fills the free places too: 20 cities.) It goes away as the real cities and vehicles come.

## Building it
- `SeaPlan`: which seven islands, what kind of land, and where. `IslandCopy`: one of them, finished: heights, lake, trees and rocks to bump into, all in
  its own place, with no static state. Its height is that of the ground as it is drawn. `SeaWorld`: all of them, and the sea.
- `Island.Use` and `Build` make each in turn, with the same code as ever. New there: it can keep a list of what it joined, and leave places for cities free.
- **Near and far:** each island is cut into blocks of about 135 m. A near block has the full trees and grass; a far one has the same trees, simpler.
- **The shaders' picture of the land:** `_SporkLandHeight` and `_SporkLandColor` become a sheet with all seven side by side, and `LandUv` in `Land.hlsl`
  finds the right one. With one island (every other stage) nothing changes.
- `SeaCamera`, `ModernWarGame`, `UI/SeaMap`, `UI/ModernHud`, `PretendWorld`, `Works` (many-coloured things in one mesh) with `Shaders/Works.shader`.
- Scene `ModernWarStage.unity`, and its entry in the build settings.

## Checks
- `CheckSeaWorld`: ten seas: heights as the single island's, nothing overlapping, your own land unchanged, places for cities, the map, the test word.
- `CheckModernSpeed`: 20 cities and 120 vehicles, near, middle and far: under 14 ms a frame at 1920 x 1080; loading under 6 s.
- Also the really running game, as in `plans/game-speed.md`. Again: the checks of the land's look, real light, loading, and the tribe and war stages.

## Not in this piece
The way in, saving, real cities, vehicles one can send, sounds.

## Measured (2026-12-26, with the islands close together)
With 20 cities and 120 vehicles at 1920 x 1080, in the running game: 5.0 to 6.2 ms a frame at every height (32, 75, 140, 330, 700 and 1700 m, and
flying out and in), loading 3.9 s. In the check: 4 to 5 ms, loading 4.2 s. To measure again: `SporkPlaySpeed.Measure` with `-speedModern`.
