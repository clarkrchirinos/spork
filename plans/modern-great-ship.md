# Modern war stage, piece 9: the great ship and the ending

From `specs/modern-war-stage.md`. ("9. The great ship and the ending.")

## The great ship is a fourth kind of design (`Design.kind` 3)

So it is made in the same maker (`DesignMaker`), with the same shelves, bars, Undo, Surprise and paint. It has one page, no price and no
weapon. Six shelves: hull, sails, engine, tower, charms, paint. Four of each, and four more hulls that came later (see [more-hulls.md](more-hulls.md)):

| | Yours from the start | Brought by the twelve |
|---|---|---|
| Hull | Ark, Egg, Drum, Cone, Disc | Seedpod, Conch, Glasshouse |
| Sails | Fan sails | Leaf sails, Ring sail, Moon sails |
| Engine | Four kettles | Big rockets, Organ pipes, Fire wheels |
| Tower | Lookout | Glass dome, Lighthouse, Tree house |

Your own four peoples bring the first of each, each of the twelve one more. Bars: Speed, Strength, Distance, Steering, Room. No part is
only better. It flies once it has an engine, or several (see [free-parts.md](free-parts.md)). (`ShipParts.cs` numbers, `ShipBody.cs` models and flames.)

## The shipyard (`Shipyard.cs`)

When the whole sea is yours, a platform on piles grows in the shallows beside the harbour, with a scaffold. The twelve come one after the
other, each in a boat of its colour, and bring their part (about a minute in all, a small line at the left each time). Then you put the
ship together, and it is built in front of you, part by part. Saved: where the yard is, how many have come, the ship, whether it is built.

## The golden line

One step more, `Ship`, between `Whole` and `Over` (a game that was finished with piece 8 goes on with it): a harbour if there is none,
wait for the pieces, put it together, lift off. Under the line there is one button: "Build the ship", then "Lift off!". A click on the
scaffold does the same. After the ending both are there while you look at the ship: "Change the ship" and "Lift off again".

## The ending (`ModernEnding.cs`, about 36 seconds, any key held skips to the card)

1. **Dawn:** all peoples stand on the shore by the ship. 2. **Let go:** the scaffold falls, the engine lights. 3. **Streets:** it rises over
the roofs of your city. 4. **Island** and 5. **Sea:** seen from above, smaller and smaller, until clouds close round it. 6. **Curve:** the
curve of the world, and stars. The card: how each city was won, what you designed, "The space stage comes next.", Keep playing, Main menu.

- `liftoff` typed in this stage shows it at once and saves nothing (also in the war and tribe stage, on the way through this one).
- How each city was won is kept from now on (`PretendWorld.City.won`); for older games only what is known is said.
- Sounds: only those there are, quiet. Wanted: the ship's engine, a crowd, music for the ending ("Deep space" plays for now).

## Checks (`Editor/SporkBuilder.Ship.cs`)

`CheckGreatShip` (every part on every hull, numbers, surprises, the maker), `CheckShipyard` (harbor, the twelve, building, changing, saving),
`CheckShipyardPlaces` (six islands: room for the yard, the crowd, the camera), `CheckModernEnding` (scenes, skipping, card, both buttons,
the test word, nothing saved). `CheckModernGoals` goes on to the ship. Pictures: `ShipShelf`, `ShipBows`, `RenderShipyard`, `RenderEnding`.
The real game: `-speedEnding` in `SporkBuilder.PlaySpeed.cs`.
