# The civilization maker (modern war stage, piece 1)

The user, 2026-12-26: *"i want the other cities to be a lot of them and have their names and creatures randomized and i will make and name
the creature options"*, and *"two different civilizations can't be the same creature."*

## What you get
- Type `sporkciv` while walking in the creature stage. A list opens, like the tribe maker's.
- **New civilization** opens the creature creator with every part free. Two things to give: the looks and the name. Done puts it in the list.
- **Edit** and **Delete** (press twice) beside each. "7 of 12 made" at the top right. Make as many as you like.
- Below your own, the stand-ins that still fill the empty places up to 12, paler and marked "stand-in". Each one you make takes a stand-in's place.
- **No two names alike** (big and small letters and spaces at the ends don't matter). The creator stays open and says so when a name is taken
  or empty, so nothing you made is lost.

## Building it
- `ModernWarStage/CivLibrary.cs`: `CivEntry` (a creature; its name is the people's name), the list in `Resources/Civilizations.json`,
  `Pick` (yours first, at random; stand-ins only fill up; copies, so a game under way never changes), 12 stand-ins with new shapes.
- `UI/CivMaker.cs`: the list. `CreatureStageGame`: the code. `CreatureEditor.OpenForTribe`: may be given a reason not to close yet.
- A stand-in whose name you have used is left out.

## Check
`CheckCivMaker`: the code opens it; new, edit, name, delete twice; names taken and empty; saved to a scratch file; the real list untouched;
stand-ins fill up to 12, are no copies of the wild species or the tribes; picking 12 is fair and never doubles; the other two codes still work.
Pictures 110a and on. Again: `CheckSpeciesMaker`, `CheckTribeMaker`, `CheckCreatureEditor`.

## Not in this piece
Opening it from the modern war stage (there is none yet); the far shape for streets and flags.
