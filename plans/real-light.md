# Real light

The user, 2026-12-25: upgrade the whole rendering to AAA standards (image lighting from the sky, physical materials with normal and
roughness maps, contact shadows, depth in the air, true reflections, film tone, subtle bloom, temporal smoothing, motion blur),
the same on every object, without changing the game, fast enough to play. Pictures from the same spot before and after, until the
difference is obvious on a phone.

## What there was
URP with HDR, soft shadows, weak corner shade and SMAA. Nearly every shader is our own: colour from noise, one wrapped light, a flat
three-colour ambient, no reflections, linear haze.

## How
- **`Shaders/Real.hlsl`**, used by every lit shader: one surface (colour, normal, roughness, metal, thinness) and one way to light it:
  GGX sun, light and reflections from the sky picture, corner shade, contact shadows, fire and lamps with shine, and the air in between.
- **Sky picture (`Gameplay/SkyLight.cs`, `Shaders/SkyLight.shader`)**: the stage's own sky drawn into an HDR cube, blurred step by step
  for rougher surfaces, and turned into the light from all around. A few faces each frame, so it follows the time of day. No downloads.
- **Surface maps (`Gameplay/Surfaces.cs`, `Shaders/Surfaces.shader`)**: tiling normal, roughness and height maps for wood, straw, cloth,
  stone, metal, skin, earth and sand, drawn once by the graphics card at the start. Laid on from three sides.
- **Finish (`Gameplay/Finish.cs`)**: one call per stage camera: temporal smoothing, film tone, subtle bloom, motion blur.
- **Water**: reflects what is on the screen, and the sky picture where the screen has nothing.
- **Settings**: `PC_RPAsset`, `PC_Renderer` (shadows, corner shade).

Kept: the user's drawings, all colours chosen by the player, sizes, places, saves, what is visible at night and under water.

## Checks
- `SporkSameSpots`: the real game, fixed time steps and dice, fixed spots in every stage, before and after.
- `SporkPlaySpeed` before and after, on a quiet computer. Goal: every stage under 16 ms at 1920 x 1080.
- `CheckRealLight`: every lit shader uses the shared light, compiles, has its passes; the sky picture and maps are whole; every stage's
  camera has the finish.
- The look checks of every stage, and the checks of what was touched.

## How it went (2026-12-25)
All of the above is in. Also volumetric sunbeams on land and in the cell pool, heaped clouds and a deeper sky over the beach, richer
gas clouds in space, and a lower, brighter moon. Nothing was downloaded: sky pictures and surface maps are drawn by the game.

Milliseconds a frame at 1920 x 1080 while moving, before and after: cell stage 10 to 11 and 9 to 11, fish 9.2 and 10.0,
creature 10.2 and 11.2, tribe 7.4 and 8.1, war going round the island 10.8 and 13.3. (Measured just before the last moon change.)
`-speedCell` measures the creature stage in the creator on some runs and on the island on others, so compare like with like.

Smallest differences on a phone: the village from high up and the sea floor.
Left as they were: the user's drawings, and the smoke, sparks and space rocks (they still use the old light).
Contact shadows are left off grass, leaves and other thin things; they cost too much there and made specks.
