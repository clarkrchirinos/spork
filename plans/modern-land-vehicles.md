# Modern war stage, piece 4: land vehicles

From `specs/modern-war-stage.md`. The user tries it afterwards.

**What a vehicle is.** `Design` (body, up to eight parts, two colours, a name), `DesignParts` (four bodies (eight since [more-hulls.md](more-hulls.md)), four ways of moving, four kinds of
armour, seven weapons, four engines, five charms; half are there at the start) and its numbers: speed, strength, damage, reach, climbing, price.
No part is only better. `VehicleBody` draws any of them: a hull bent out of one formula, so that every part finds its place on every body.

**The maker** (`UI/DesignMaker`), like the gun maker: shelves left, bars right, the drawing book of six at the top, Undo, Surprise, a big button.
The book begins with three finished designs in the city's colour: one that throws, a quick one, and one that breaks nothing.

**Vehicles** in the bar at the bottom: a card for each design in the book; a click builds one in the vehicle yard. Each hut and home has a
crew for one, ten at most. `VehicleOrders`: click or drag a box, right click to send or attack, Ctrl and a number keeps a group, Stop, and
Go home and mend.

**Driving.** `SeaWays`: one net of 3 m squares for each island, made when it is first needed; three grades of climbing; streets are the
quickest. Sent over the sea they go to the nearest beach and wait (boats are piece 5).

**Fighting.** `Fleet` (everybody who drives, and what can be attacked), `VehicleMind`, `VehicleShots`. Loudhorn and gift basket break nothing:
whoever hears or gets enough of them turns round and goes home. Beaten ones fall apart in smoke and their crews run home. No homes are aimed at.

**Somebody to fight,** until the others really live (piece 6), in `Raids`:
- a lookout of one of the other peoples on the free place of your island: two towers and three guards. Whoever takes it gets shells and new parts;
- after eight minutes now and then a boat that brings one or two vehicles ashore, slowly more. Your towers shoot at them. The city can't
  be lost yet: with the hall nearly broken they take some shells and leave.

**Not yet:** boats and ferries, losing a city, taking cities, engine sounds (wanted: the user picks them).

**Checks:** `CheckDesigns`, `CheckVehicles`, `CheckVehicleFights`, `CheckModernSaves` with vehicles, `CheckModernSpeed` with sixteen of them; `RenderVehiclePreviews`.
