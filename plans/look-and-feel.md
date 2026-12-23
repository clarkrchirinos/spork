# Everything looks and feels better

Asked for: "make everything look and feel a lot better."

## What the pictures showed
- Land (creature and tribe stages) is the weakest: flat one-colour ground, few still blades of grass, water and sky in one flat colour, rough angular leaves, dark corners.
- The cell stage, fish stage and menu already have their own look; they gain from the better buttons and panels.
- Feel: buttons hardly react, a click on the ground gives one thin ring, a finished building just stops growing, walking and landing leave no trace.
- Tribe screen: coloured dots for the goods, and the list of keys always in the way.

## Look
1. `LandLook.cs` + `Shaders/Land.hlsl`: one place for the land's look. It bakes the island's height and ground colour into two small pictures the shaders read, and sets wind, night and sun for all of them.
2. Sky (`LandSky.shader`): horizon to overhead, drifting clouds, sun, moon and stars at night. It follows `DayCycle`.
3. Water (`LandWater.shader`): clear and light at the edge, darker further out, waves, glints, foam on the sand.
4. Ground (`LandGround.shader`): clumps and blades of grass, ripples in sand, grain in rock, cloud shadows. The user's colours stay (purple plains, slightly blue forest, slightly orange hills).
5. Grass (`LandGrass.shader`): thick grass round the view, swaying, pressed down where creatures walk and houses stand.
6. Trees: rounder leaves with light through them, moving a little in the wind.
7. Air: drifting specks by day; lighter corners of the screen.

## Feel
1. `Puffs.cs`: dust when walking, sprinting and landing, spray in water, smoke and sparks from the campfire, dust under builders' hands.
2. Creature stage: the view widens when sprinting and dips on a landing.
3. Tribe stage: zoom goes toward the pointer; a click makes a clear double ripple; a finished building pops up with a burst of dust.
4. Buttons grow a little under the pointer and give when pressed; messages pop in.

## Screens
- Panels with a soft light edge and shading, buttons with depth, everywhere (`UiKit`).
- Tribe stage: pictures for the goods, numbers that hop when they change, key help that folds away (H).

## Not in this
- New sounds (recordings are picked by the user), a new typeface (a download, to be asked for), fights and later pieces of the tribe stage.

## Checks
- `CheckLandLook`: the materials work, the pictures match the island, grass only grows where it should, puffs end, buttons spring back, speed.
- The whole set: `CheckCreature`, `CheckTribe`, `CheckCellAndFish`, `CheckCreator`. Then look at the pictures.

## Added: the thinking stone's hut

- `StrangerHuts.StoneHut`: a small round hut, open in front, with a roof of reeds (one layer dyed in the tribe's colour) that peaks over the way in, so the stone and what lies on it can still be seen from above. A lamp glows in it at night.
- Whoever tinkers stands at the way in (any other side if that is blocked).
- Checks: `CheckThinkingHut` (nothing hides the stone from the usual view, also turned 25 degrees), `CheckTribeFeel`, `CheckLandLook`. Pictures: `RenderThinkingHut`, `RenderLandLook`.

## Added: quicker loading, and huts that don't look like circus tents

- Measured first: starting a stage took 1.3 to 3.9 s, most of it working out the music from its notes every time. Pressing Play also reloaded five Unity add-ons nobody uses.
- The five tunes are sound files now (`Resources/Sounds/Tunes`, made by `Editor/TuneMaker.cs`, Spork > Make Tunes). The other sounds, the menu's pictures, the ground and the tribe's way finder are worked out on all cores at once.
- Removed: Visual Scripting, Timeline, Version Control, AI Navigation and Multiplayer Center, Unity's tutorial files, and the few functions nothing used.
- `CheckLoading`: every stage starts within 2 s, and the tunes are still their notes.
- Your hut and the thinking stone's have round roofs of reeds, one layer dyed in the tribe's colour, instead of striped cloth.
