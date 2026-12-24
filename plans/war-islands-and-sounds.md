# Islands that match their tribes, and sounds for the war stage

## Islands
The three islands over the sea get land of their own, by whose they are (as in `Kin`); your island and all other stages stay the same.
- **Thick walls**: red rock in high steps, squat thick trees, quill bushes, boulders. A round coast.
- **Big guns**: a volcano with a glowing crater, dark ash with little grass, horn-shaped rocks, basalt columns, trees like embers, smoke.
- **Good at everything**: soft high hills, slim tall trees with flat crowns, pale stone arches, feather plants. A coast with bays.
- `Island.Lands` says which kind an island number is; `Island.Use` looks it up, so the ground, the map and the far view agree.
- Old saves: the same island in its new shape if everything can still be reached, otherwise another one.

## Sounds
Every action in the war stage that should be heard gets a sound. Made with ElevenLabs, chosen by the user on the sound picker page, then wired in.
Sounds picked before (steps, spears, mumbling, campfire, water ...) are used again where they fit.

32 kinds, two or three takes each, are on the "War stage" tab of the picker page as `clips/war-<kind>-<take>.mp3`:
pistol, fast, shotgun, sniper, biggun, reload, empty, hitwood, hitdirt, jar, shield, punch, enemyhit, faint, alarm, youhit, throw, stick, gate, flag, won, cheer, rocks, fizz, boom, cough, idea, part, sail, air, gulls, volcano.
- "Copy my picks" on the page gives a line such as `War sounds: pistol 2, fast 1, ...`.
- Next: bring the picked takes into the game, cut to where the sound starts and ends (as the page does), quiet, with a check that every one plays at its moment.
- No war stage music yet.
