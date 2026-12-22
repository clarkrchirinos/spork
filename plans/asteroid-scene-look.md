# The asteroid scene matches the new menu

The user asked: "match the asteroid scene with the new menu and improve the asteroid and it's trail. on my picture it had a mountain range that you saw as clouds get rid of the squiggly line."

- **Planet:** the zigzags drawn on the land become wide mountain ranges with lit and shaded slopes, in darker purple (no pale line), and clouds keep off them.
- **Asteroid:** the user's drawing (shape, craters, crystals) with real depth: `AsteroidMap.png` and `PieceMap1-3.png` hold which way each spot faces. Shader `SpaceRock`: light that stays put as it tumbles, glowing crystals, a red-hot front that cools in the water.
- **Trail:** shader `Fire`: rolling flames, white-hot by the rock, then orange, red and smoke, with sparks; a glowing cap in front.
- **Sky and sea:** shaders `DawnSky` (pink sky, clouds, low sun, rounded purple mountains), `DawnSea` (waves, sun glitter, the fire's light), `Splash`.
- **Underwater:** deep open water with light beams, specks and bubbles. No sea floor in sight (the user asked for that).
- **Unchanged:** the story, timing, sounds and hold to skip. `CheckAsteroidCutscene` keeps every line.
