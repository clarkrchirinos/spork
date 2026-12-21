# A better menu and logo

The user asked: "make the menu's art a lot better and improve the spork logo."

- **Logo** (`Art/Menu/Logo.png`, painted by `SporkBuilder.MenuLook.cs`; the user's `LogoRough.png` is blank): chunky glossy letters. The K's stem is a spork; the O holds a cell whose eyes follow the mouse and blink (`Scripts/Menu/LogoFace.cs`).
- **Home planet:** the user's `PlanetRough.png` was never used. `Planet.png` is now made from it (land, mountains, distance to land), and the planet is a round, lit, turning ball with clouds and pink air. Used by the menu and the start of the cutscene.
- **Space:** shaders `SpaceBody` (planets), `SpaceSun`, `SpacePath` (paths and the rock belt), `SpaceSky` (clouds and faint stars). Bigger planets of five different kinds, a comet now and then.
- **Buttons:** glossy, and they swell when pointed at.
- **Unchanged:** five planets and what they do, blowing planets up, the flight in, the settings, all sounds.
- **Checks:** `CheckMainMenu` and `CheckAsteroidCutscene` as they are, plus new lines for the logo's eyes, the buttons and the drawing speed.
