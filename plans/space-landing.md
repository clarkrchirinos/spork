# Space stage, piece 3: landing and walking

Fly near a planet or moon, press **E**: the ship dives through the clouds, sets down on its legs, a ramp opens under the belly, and your
creature walks out, with a helmet where there is no air. Walk back to the ramp and press **E** to leave.

- **The ground others ask.** `CreatureStage/IGround`: how high, can one stand there, where does a step end. `Island` answers as before;
  `LandPlayer` and `LandCamera` have a `ground` that is empty in all older stages, so those do exactly what they did. A planet's `Site` is another
  one. `LandPlayer.pull` (1 in the older stages) is how hard the planet pulls.
- **`SpaceStage/`**
  - `Landforms`: the shape of the land out of kind, landform and number: islands, canyons, terraces, craters, arches, dunes, needles, plateaus. Only
    numbers, so it is worked out on other cores while the clouds go by.
  - `Growths`: what stands on it: rocks, arches, needles, crystals, and three plants (or growths of stone) of each planet's own.
  - `Site`: the place, 490 meters across: ground, water, things, walking. It finds a spot where the ship stands flat and most of the land can be
    reached, and makes sure that nobody is stuck: where there is no way back up, one can climb.
  - `SiteSky`: sky, sun, neighbors, ring and weather of that planet.
  - `Visit`: the whole visit, from E to E. `Helmet`: fits every head. First person by rolling the wheel all the way in.
- **Shaders:** `SiteGround`, `SiteSky`, `SiteGlass`, `SiteClouds` (the storm planets have no ground below; there are rocks over a sea of clouds).
- **Golden line:** land on your own moon, then take a walk, land on another planet, and see them all. Your own world comes in piece 8.
- **Checks** (`Editor/SporkBuilder.SpaceLanding.cs`): `CheckOldGround` (the island answers the same through the new way as before), `CheckSites` (200 planets: flat place to
  land, nobody stuck, enough to walk on), `CheckVisit` (there and back, helmet, first person, pull, every sort of creature), `SheetSpaceA/B` and `SheetGroundA/B` (60 planets from space and
  from the ground), and the ground in `-speedSpace`.
- Older checks that could break: creature stage walking and camera, tribe, flight.

**Measured** (1920x1080): 5 to 6 ms a frame on the ground; landed after a good 3 seconds. All that a landing needs is made ready while the stage
loads (`Visit.Ready`); without that the picture stood still for more than a second at the first landing.
