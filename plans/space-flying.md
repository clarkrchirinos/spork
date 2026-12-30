# Space stage, piece 2: flying

Your own great ship, one star with its planets, the camera behind the ship, the cockpit, and the test word `space`. Nothing is saved yet
(piece 4), there is no landing (piece 3), and it makes no sound until the user has picked some.

- **Scene** `Scenes/SpaceStage.unity`, made by `Spork > Build Space Stage` like the others, and its place in the build settings.
- **Opening it:** typing `space` in the tribe, war or modern war stage, only to look at (`StageHandoff.StoreSpace`). The ship is the one in the
  modern war's save; without one, the plain first ship in your color.
- **`SpaceStage/`**
  - `PlanetPlan`: what a planet is (kind, landform, colors, size, air, water, rings). `Star`: a sun with its planets. Now only the home star:
    your world with its moon, and four others that differ as much as they can.
  - `Globe` + `Globe.shader`, `GlobeAir.shader`, `GlobeRing.shader`: a ball worked out at every dot, so its edge is round from any distance and
    more of the ground is seen the nearer you come. Your world has the drawing from the menu, and lights at night.
  - `StarSystem`: the sun, its light, the globes. The ship stays in the middle of the world and everything else moves.
  - `ShipFlight`: W/S, A/D and the mouse, Q/E, Shift. Levels out by itself. Slows down near planets and slides round them and the sun.
  - `ShipView`: behind the ship; the right mouse button looks round; the wheel zooms, all the way in through the hull into the `Cockpit`: a round
    window, your creature's own limbs on the wheel, lamps for shield and hull.
  - `SpaceStageGame`, `SpaceSave` (what the stage knows, not written yet), `UI/SpaceHud`, `UI/SpaceLessons` (steer, speed, look, zoom in).
- **Golden line:** lessons, then your own moon, then a look at every planet from near.
- **Checks** (`Editor/SporkBuilder.SpaceFlying.cs`): `CheckFlight` (each key does what it says, levels out, nobody gets into a planet or the sun from any side or at any
  speed, no way out of the system), `CheckCockpit` (every hull, with arms, with front feet, with neither, odd designs), `CheckSpaceStart` (the word in three
  stages, with and without a ship, nothing saved, older saves still open), `SpacePictures`, and `-speedSpace` for the frame time.
- Older checks that could break: modern start and saves, tribe, war, menu, real light.
