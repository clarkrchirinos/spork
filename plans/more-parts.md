# More parts, thrusters, and windows of their own

"make it so that there are more parts in all vehicle builders take inspiration from spore, make it so that they don't have windows and
add the window in as another folder, make it so that there are more engines that aren't bells have thrusters and stuff like that."

Taken from Spore is only the idea: many small pieces that go anywhere. No names, shapes or pictures of it.

- **Windows** (`PartSlot.Window`): a folder of its own in all four makers, eight kinds, up to twelve on one design, slid and turned like
  charms, on both sides at once. No hull has any by itself any more, also not in saved games. (Cabins and towers keep theirs: they are
  parts, not hulls.) Clicking again puts the next one beside the last.
- **Engines.** Land: Thruster, Two thrusters, Turbine, Big rocket, Big fan, Glow core. Boats: Two thrusters, Big thruster, Big fan,
  Stern wheel. Aircraft (the folder is called Engines now): Two thrusters, Big thruster, Ring fans, Four turbines, Glow rings. Great
  ship: Four thrusters, Big rockets, Ring engine, Turbines, Glow engine, Swivel thrusters. Flames of thrusters grow with the speed.
- **More of the rest.** Land wheels +3, weapons +3 (boats +3, aircraft +2), armor +2, boats' middles +2, wings +3, tails +2, ship's sails +2
  and towers +2. "Charms" is called "Extras" and has eight plain shapes more; room for eight of them.
- All new ones are there from the start, but for the Big rockets (which the second people brings since the two bells are gone, see [free-parts.md](free-parts.md)); what is won and what the twelve peoples bring stays the same. Every part still makes something
  better and something worse. New weapons do what the old ones do, with other numbers, so they need no new sounds.
- With more than eight parts a shelf has three columns; no scrolling.
- `MoreParts.cs` draws the new ones; `Design.Put` finds a free place for windows and extras; `DesignParts` has the numbers.
- Checks: `CheckDesigns`, `CheckBoatDesigns`, `CheckAirDesigns`, `CheckGreatShip`, new `CheckWindows`; pictures `RenderParts`.
