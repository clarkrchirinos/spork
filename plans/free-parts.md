# Parts go anywhere

"make it so that parts don't have set places i want the players imagination to go wild, add a mirror button next to the done button and
make it so that parts can be placed in the back if the hull has a back. make it so that more than one engine type can be on at a time, get
rid of the bell engine, make it so that the space ship only needs a hull and an engine to be able to fly."

- **A part that is dragged is free** (`DesignPart.free`): one wheel, one wing, one engine, one tower, a patch of armor. It has a place along
  the hull and all the way round it, or on the flat back or front (`face` 1, 2; then `along` is how far from the middle). It can be put on
  again and again. What is only clicked, what is in the book and what is in older saved games is a whole set in its old places, and
  looks as before. As soon as a set is grabbed it falls apart into its pieces (`VehicleBody.Unfold`), and the grabbed one moves.
- **Mirror** (left of Done, on at first): what is moved is on the other side, too (`twin`). Off: one side only; a pair that is
  grabbed is two parts from then on. In the middle a part is always there once.
- **How a free part stands** (`FreeParts.cs`): engines, wheels, weapons and what boats carry stay upright and are held beside the hull by
  a strut; wings, sails and towers stand out from it; tails trail; armor and windows bend with it. The left side is the right one mirrored.
  Land vehicles stand on their lowest wheel; planes and the ship stand high enough for what hangs below.
- **Engines:** as many kinds as you like, up to eight (a click adds one, too). Everything else can be there several times, except weapons.
- **Numbers:** pieces count as their part of the set (one of four wheels: a quarter); beyond a whole set, each brings a third.
- **Two bells are gone.** Who had them has Big rockets, which are now what the second people brings.
- **The great ship** needs a hull and an engine. Sails and towers are for looks, distance and steering.
- Checks: `CheckFreeParts` (every part on every hull, all round, back and front, mirrored), and the older ones; pictures `RenderFree`.
