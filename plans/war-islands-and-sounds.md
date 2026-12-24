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
- The picks (2026-12-23): pistol 1, fast 3, shotgun 3, sniper 3, biggun 3, reload 3, empty 3, hitwood 2, hitdirt 2, jar 3, shield 1, punch 1, enemyhit 2, faint 2, alarm 1, youhit 2, throw 3, stick 3, gate 3, flag 1, won 2, cheer 3, rocks 2, fizz 3, boom 3, cough 1, idea 3, part 2, sail 2, air 3, gulls 2, volcano 2.
- They are in `Resources/Sounds/War`, one channel, cut and levelled as on the page (the three loops end over their own start). `WarSounds.cs` plays them: `game.noises.Play(Noise.Jar, where)`; volumes and distances are in its table.
- `CheckWarSounds` plays through it all and says which sound was never heard.

## Music

Two tunes made with ElevenLabs, picked by the user (2026-12-23): "Walking 2" and "Fighting 1". `WarMusic.cs`:

- Walking tune outside; softer at the workbench and behind the little tune of a camp that turns yours. It goes on where it was.
- Fighting tune as soon as somebody within 80 m fights, until 5 seconds after the last. It starts at its loud part.
- No music in the stories (the end has the fire dance song) or while you are beaten.
- `Resources/Sounds/War/Music`: Walk 41.1 s, Fight 31.9 s (68 beats), each cut where two places sound alike.

Check: `CheckWarMusic`.
