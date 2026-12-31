# Better looking creatures and a cleaner creature editor

Asked for: "make the editors feel cleaner in the creature stage creature creator make it feel more like spore and less like the fish stage. make all the creatures look better."

"More like Spore" is taken as the *feel* of that kind of creator (the creature is the star, big and lively, with very little screen clutter). Nothing is copied: no names, art, layouts or sounds from it.

## Creatures (player, wild, mates, giants)

- New skin shader (`CreatureSkin.shader`): soft light, a lighter belly, a second colour, and a pattern (plain, spots, stripes, patches, dark back, bands).
- Smooth, rounded bodies for the Smooth and Normal skins. Polygon and More polygon stay chunky on purpose.
- Legs with real thighs and calves instead of sticks and balls. Feet with toes.
- Every part remade in one smooth style: mouths with lips, teeth and a tongue; glossy eyes with eyelids that blink and look around; horns, wings, crests, feathers, arms.
- The designs saved in the maker keep their shape and parts. Species never edited (13, and the 2 giants) get better hand-made bodies.
- One material per creature and fewer pieces, so it isn't slower than before.

## Creature editor

- Its own bright look (cream panels, dark ink, coral buttons) instead of the fish editor's dark slabs.
- Three modes at the top: **Build**, **Paint**, **Try it**. Only what the mode needs is on screen.
- Build: picture tabs down the side, parts without text under them; the name and what it does show in a small card when you point at one.
- Paint: body colour, second colour, pattern, skin.
- Try it: walk, sing, dance and pose.
- Undo and redo (buttons, Ctrl+Z, Ctrl+Y).
- Handles only show near the cursor. The part you point at lights up.
- The creature reacts: it watches the cursor, blinks, and does a little bounce when you add a part.
- A little meadow with hills and sky behind it instead of a flat blue wall.
- The species maker's list gets the same bright look.

No new sounds (those go through the sound picker).

## Checks

The existing creature checks, plus `CheckCreatureLook`: patterns and colours save and load, old saves still open, eyes blink, undo and redo, the three modes. Then the full run and the speed check.
