# Modern war stage, piece 10: looks and sounds

From `specs/modern-war-stage.md`. ("10. Looks and sounds: each civilization's own style, night windows, pictures looked at and improved.")

What the tour of all cities showed (`TourDay`, `TourNight`, `TourDusk` in `Editor/SporkBuilder.ModernLook.cs`): your own city is fine; the
other twelve are one and the same in twelve colours, their streets are bare earth with ragged edges, and at night they have no lamps.

## Twelve ways of building (`CivStyles.cs`)

By whoever built the city: mounds, caps, stilts, spires, keels, hives, tents, blocks, pots, lanterns, shells, buds. Each has three houses, a
hall, a lamp and a pattern of its square. All in the colour of the people, so that one still sees whose it is. Houses stand exactly where
they stood before (saved games). In the gaps round the square: a stone statue of their creature (yours to make!), a stall, a tree, a
well, a bed of flowers; beside the houses small gardens. Streets as in your own city: laid stones with kerbs.

## Night

- Lamps along the streets of every city, and they light up what is round them in the city you look at.
- Windows: not all at once. They go on one after the other as it gets dark, and a few stay dark (`Works.late`, `Works.shader`).
- Smoke from the chimneys of the city you look at.

## Sounds

Nothing is played in this stage that the user hasn't chosen for it, the music included. `CityAir.cs` has a place for each: engines on land,
at sea and in the air, a harbor, a crowd, and the tunes for peace, a fight and the ending play by themselves when they should; the thrower,
the rattler, the horn, the bell, the flag, the splash, the sinking boat, the kettle and the lift-off come from what happens. The game looks
for `Resources/Sounds/Modern/<name>` (tunes: `Sounds/Modern/Music/<name>`). As long as there is no such file it is silent, or plays the
sound the user chose for the war stage, as before. The takes to choose from are on the sound picker page, in the tab "Modern war stage". All 17 are picked and in the game (the fight: trumpets; the city: people 2).
The tune of peace goes on all the time, in the makers, the pause and the opening too; only a fight and the great ship have their own music.

## Checks

`CheckCivStyles` (each style, each house: stands on the ground, keeps to its place, not too many corners, all different; lamps; statues),
`CheckModernSounds`, and `CheckModernWholeForce`, `CheckModernWholePeace` and `CheckModernWholeReady` (somebody who only follows the golden
line, from the end of the first war to the last card, with Continue after every step: by force, by trade and friendship, and with nothing
but the finished designs).
