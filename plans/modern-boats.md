# Modern war stage, piece 5: boats, the first city won, losing

From `specs/modern-war-stage.md`. ("5. Boats and ferries, and the first city won by force; losing and the mornings.")

**Boats are vehicles, too.** `Design.kind` (0 land, 1 boat), parts of their own (`DesignParts.Boats`: four hulls (eight since [more-hulls.md](more-hulls.md)), four ways of moving, six weapons,
four kinds of armor, four things amidships, charms). `VehicleBody` draws them out of the same formula as the land vehicles (hull in
`BoatBody.cs`). Whoever wins a weapon or armor for the land has it for boats as well. The same maker, with its own book of six.

**The harbour** builds and mends them, six at most. The row above Vehicles gets two tabs: On land, Boats.

**Ways** (`SeaWays`): `Ways` is the search over a net of squares; `LandWays` (one island) and `WaterWays` (the whole sea, 6 m) are its two kinds.

**Ferries** (`Ferry.cs`): vehicles sent to another island drive to the beach and wait; a free boat with a deck comes by itself, takes up to three,
lands them, and they go on to where they were sent. One click. If the boat sinks, so do they.

**Cities** (`Towns.cs`): each of the other twelve has a hall, one to four towers and guards, who come out when something of yours is near. With its
hall broken and no guard near, your flag goes up: shells every day, two crews more, a place to mend, new parts. It keeps its own look.

**The raids** come from a real city over real water, and can be sunk on the way. The first two only want shells; after that they want a city.

**Losing** (`Mornings.cs`, `UI/FallenCard.cs`): without a city the view rises and a card shows up to three mornings, with picture and time, and the
very first one. A morning is saved at dawn, when no enemy is near a city of yours. If your first city is lost but you have another one, vehicles
and boats are built there, so it can be won back.

**Not yet:** building streets and houses in a city you won, their own trade and friendship (piece 6), sounds for boats (wanted).

**Checks:** `CheckBoatDesigns`, `CheckSeaWays`, `CheckFerries`, `CheckTowns`, `CheckLosing`; the old ones; `RenderBoatPreviews`.
