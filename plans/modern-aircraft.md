# Modern war stage, piece 7: aircraft, and the building maker

From `specs/modern-war-stage.md`. ("7. Aircraft, and the building maker.")

## Aircraft (kind 2, next to land vehicles 0 and boats 1)

**Parts** (`DesignParts.cs`): four bodies (eight since [more-hulls.md](more-hulls.md); a plump one, a dart, a long airship, a round balloon), wings, propellers, tails, weapons (those of the
land vehicles without the ram) and charms. Bars: Speed, Strength, Damage, Reach, Turning, Price. A body without a balloon needs wings.

**Looks** (`PlaneBody.cs`, part of `VehicleBody`): the hull is one more line in the formula of the bodies, so weapons and charms find their place.
Under a balloon the hull is the basket. Propellers spin, feather wings beat.

**Flying** (`Flying.cs`, parts of `Vehicle` and `Fleet`): straight over land, sea and mountains, always a good way over the ground. Planes circle
where they were sent, balloons hang still. "Go home and mend" lands them on the airfield, three on the ground and the rest above it. At most six.
They need no crew from the homes. They can't hold a city: a flag still needs somebody on the ground.

**Fights:** strong against land vehicles; rattlers and towers are strong against them; rams can't reach them; heavy stones mostly miss.

**The others:** the flying peoples defend their cities with aircraft, bring some along on raids, and travel through the air.

**Screens:** a third tab "In the air" at Vehicles; the maker with six shelves.

**Checks:** `CheckAirDesigns`, `CheckFlying`, `CheckAirFights`, `RenderAirPreviews`; six aircraft more in `CheckModernSpeed`.

## The building maker

**What is designed:** homes, workshops, joy places, towers and the city hall: a book of up to six designs for each, the first of each is the look the
game has now. The yard, harbour and airfield keep their looks, for their shape is what makes them work.

**Parts** (`HouseParts.cs`): rooms (round, square, long, on stilts, tower), roofs, doors, windows, balconies, lamps, flags; about 30, half at start.
**Design** (`HouseDesign.cs`): rooms on a small grid, stacked up to three high or side by side; everything else sits on a room.
Bars: Room, Strength, Beauty, Price. Room makes a workshop earn and a home help more, strength makes towers and halls harder, beauty makes people content.
**Looks** (`HouseBody.cs`): drawn as one mesh with `Works`, as big as the ground of its kind allows.
**Maker** (`UI/HouseMaker.cs`): the same screen as the other makers. A changed design only changes what is built after it: every building keeps its own copy.

**Checks:** `CheckHouseDesigns`, `CheckHouseMaker`, `RenderHousePreviews`.
