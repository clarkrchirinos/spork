# A new vehicle builder

"i'm still unhappy with how the vehicle builder looks and works, look at what spore does and do that with our style."

Only the ideas of that game's builder: nothing of its screens, icons, parts, names or sounds. Ours keeps the brass and wood panels
(`UiKit`), our own parts and American spelling. The same builder makes land vehicles, boats, aircraft and the great ship.

## What was chosen (December 28, 2026)

| | |
|---|---|
| Body | **Blocks you put together**; parts can be on any block and on other parts |
| Screen | **Big vehicle, slim shelf at the left** |
| Place | **Plain soft background**: a turntable and a soft color that fades out |
| New | **Handles** to turn and stretch what is picked |
| Not picked | A color for every part, a place to try it out, copying with Alt: don't build them |

## How it works for the player

1. A new page begins with one block. The first folder, **Blocks**, has about ten plain shapes (ball, egg, box, long box, barrel, cone,
   wedge, dome, ring, plank) and below them the present hulls as ready-made big blocks.
2. Drag a block or a part onto the vehicle and it sits where the cursor touches, on whatever is there: a block, a wheel, a tower. It
   follows the surface and leans the way the surface does; wheels and weapons stay upright. Dragged away from everything it comes off.
3. **Click something and it is picked:** it shines softly at its edge and has handles.
   - three thin rings to turn it (they catch every 15 degrees; hold Shift to turn freely);
   - arrows at its sides to stretch it: longer, wider, higher (0.4 to 2.5 times);
   - the scroll wheel still makes all of it bigger or smaller; Delete takes it off; a click beside it lets go.
4. What sits on something goes with it when it is moved, turned or stretched, and comes off with it (one Undo brings all of it back).
5. **Mirror** works as it does now, for blocks, too. With it on, handles change both sides.
6. Undo, and a new Redo (Ctrl Z, Ctrl Y). A drag of a handle is one step.
7. **Limits:** 16 blocks and 40 parts, twins counted once. A thin bar fills as they are used; when it is full it says so in plain words.
   Weapons: still one.

## The screen

- The vehicle takes up about half of the height of the screen and is centered in the space right of the shelf. The view fits itself
  to what is built, gently, and never while something is dragged. Dragging the background turns it; scrolling there zooms.
- Left: one slim panel. A column of picture tabs (drawn by us, with a name when pointed at), then two columns of big tiles without
  boxes in boxes. The words about a part show beside its tile only while it is pointed at.
- Top middle: **Build** and **Paint** (two colors, as now). The pages of the book become a small menu under the name.
- Right: Undo, Redo and Surprise as small round picture buttons in a column. Done is the only big one, at the bottom right, and Mirror
  is right next to it, as wished before.
- Bottom right over Done: the five numbers as thin lines without a panel, brighter when pointed at. The price is next to the name.
- One line of help at the bottom, only for the first minute and when something can't be done.
- Background: no meadow. A big smooth floor that fades into a soft warm color, soft light from the upper left, a gentle shadow, and
  the round stone table. Colors must stand out before it, the light and the dark ones (check with cream, black, teal and red).

## Inside

- `DesignBlock { id, at, turn, size (three numbers), on, twin }` in a new list `Design.blocks`. Empty: an older design; its `body` is one
  block of the old hull shape. `DesignPart` gets `place` (on what: a block or a part, by its number), `spot`, `lean` and `stretch`.
- **Older designs, books and sieges look and count exactly as before** and fight the same. They become the new kind only when they are
  changed in the builder (`VehicleBody.Unfold` and `Spot`/`New` in `FreeParts.cs` say where each piece is). `Design.Put`, `Surprise*` and
  the starters go on working with sets.
- New `Blocks.cs` (shapes as meshes with `Works`, a ray against triangles, how big all of it is) and `DesignHandles.cs` (rings and
  arrows, drawn over everything, at least 14 pixels thick to grab). `DesignMaker.cs` is split: screen, dragging, handles.
- Whoever asks the hull for its size (`shape.len`, `ride`, `Size`, `SeatAt`, `MuzzleAt`, `Chimney`, hits, rings, shadows, room on a boat
  and in the yard) asks one new place, `VehicleBody.Extent`, which knows blocks, too. Limit: 4 wide, 4 high, 7 long (the great ship: twice that).
- Numbers: what a hull gives is shared out by how much room the blocks take, between the smallest and the biggest hull there is, so
  that many tiny blocks don't make a vehicle strong. Boats and planes need nothing more than now; everything can still be built.
- Built meshes are kept by design as now. A vehicle with 16 blocks and 40 parts is made in at most 60 ms, dragging stays over 50 pictures
  a second, and twenty such vehicles in a fight are no slower than twenty of today's biggest.

## Out of scope

Color per part, patterns, trying it out, copying with Alt, new weapons or sounds, the house maker, the creature editors.

## In which order

1. Data, blocks, drawing, sizes and numbers, with older designs untouched. 2. Picking things up and putting them on anything. 3. Handles,
Redo. 4. The screen and the background. 5. Boats, aircraft, great ship; Surprise with blocks; pictures of all four, looked at and corrected.

## Checked by

- `CheckBlocks`: every block and part on every block, on both sides; parents and what sits on them; stretch and turn; limits; older
  designs give the very same meshes and numbers as before (compared with numbers written down before the change); saved and read again.
- `CheckBuilder`: with the mouse only: a vehicle, a boat, a plane and a ship each from an empty page to Done, with handles, mirror on and
  off, undo to the start and redo to the end; and that they then drive, sail, fly and shoot.
- All that there are: `CheckFreeParts`, `CheckWindows`, `CheckDesigns`, `CheckBoatDesigns`, `CheckAirDesigns`, `CheckGreatShip`, `CheckShipyard`,
  `CheckVehicles`, `CheckVehicleFights`, `CheckFlying`, `CheckAirFights`, `CheckFerries`, `CheckLosing`, `CheckModernSaves`, `CheckModernEnding`, trailer ship.
- Pictures `RenderBuilder`: all four builders at 1600 x 900 and 1280 x 720, with something picked and its handles.

Known before this began: `CheckVehicleFights` has one WRONG line, "nobody stops them". The raider there is dealt a rattler, which needs
more than ten minutes for a hall. It was so before parts became free, too.

## The brush (added later, as the user asked)

Paint opens with a brush: a click fills the panel under it with the chosen color, holding and dragging fills more, all in one step to undo. A panel is everything that is drawn in one go in one color (`Works.panels`). What was filled is kept with the part (`DesignPart.dabs`). With the mirror on, the panel across is filled too. The eraser gives a panel its first color back. "All of it" has the two colors of the whole vehicle. The undersides and ends of hulls have the color of the paint, not of the planks.

## As it was built

- There is no `DesignBlock`: a block is a `DesignPart` whose slot is the body. `placed` parts keep `at`, `lean`, `stretch`, where they touch (`foot`, `n`, `spin`),
  their number `key` and what they sit on (`on`). `Design.Built` says whether a design has any.
- `Design.body` stays the hull it began with. A click on another hull swaps that one; dragging a hull onto the vehicle adds it as a block.
- The maker shows an older design as if it were made of blocks (`VehicleBody.Blocky`), and changes the page only when something is moved by hand.
- The first block carries everything: dragging it turns the table. If it is taken off, the next block takes its place; the very last one stays.
- Shelves with more than ten things have three smaller pictures in a row instead of two, so that nothing has to be scrolled.
- Windows, planks and the like are bent to the blocks below them (`DesignPart.drape`), and lie flat beyond an edge.
- `DesignMaker` is in three files: opening and changing, `.Mouse` (dragging and handles), `.Screen`.
- Checks: `CheckBlocks`, `CheckBlockPairs`, `CheckBuilder`; pictures: `RenderBuilder`. `OldDesigns.txt` is how older designs counted and looked before.
