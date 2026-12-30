# Trailer

A trailer for the game (Odd Breed, called Spork at first), about 80 seconds, 1920x1080, 60 pictures a second, one normal `.mp4` with sound in `Logs/trailer/` (not in git).
Everything in it is the real game: its scenes, its creatures, its own story scenes, filmed picture by picture. Nothing is drawn or made up for it.

## Idea

One creature, always the same teal, from a speck in a pool to a ship among the stars. Each stage is bigger and louder than the one before.

| Part | What is seen | Words |
| --- | --- | --- |
| Hook (3 s) | The asteroid burns through the sky and hits the sea | none |
| Cell | It breaks open; a tiny cell swims off; something big comes after it | Start as a speck. |
| Fish | A reef, a shoal, a hunter right behind, and out onto the sand | |
| Creature | First steps, friends, a giant, stars falling, the maker putting a creature together | You design it. |
| Tribe | The village, and everybody dancing round the fire | Start a tribe. |
| War | The powder blows up, a fleet by torchlight, towns with walls | |
| Modern | Cities by day and night, vehicles, boats, planes, a city stormed | Build a world. |
| The great ship | It lifts off, over the roofs, the island gets small, the curve of the world | Explore |
| End | The Odd Breed logo | |

The exact cuts, on the beats of the music, are in `plans/trailer-cut.txt`, which the cutter reads.

## How

- `SporkBuilder.Trailer.cs`: the film camera. Steps the game 1/60 s at a time and saves each picture; water and leaves get a clock of their own.
- `SporkBuilder.TrailerScenes.cs`: the shots, stage by stage. `-scout` takes a few small pictures of each, to pick from.
- `SporkBuilder.TrailerCut.cs`: finds the beats of the music, joins the shots on them, adds words and sounds, and writes the file with Unity's own video writer.
- `SporkTrailerShip.cs`: Spork > Remake the Trailer Ship opens the ship maker on the ship of the trailer. It is kept in `plans/trailer-ship.json`; the
  `ship` shot is filmed with it (`FilmSecond -only ship`), then the trailer is joined again. Without that file it is the ship every game begins with. Now it is a plain rocket, white and red, made of the maker's own blocks
  (`SporkBuilder.TrailerRocket.cs`); in the film it flies with its nose ahead.
- All of it runs on a scratch copy of the project, never in the user's folder. Editor files only; the game itself isn't changed.

## Music and sounds

Five pieces made with the user's ElevenLabs account (3,030 credits). The user picked number 4, "Emotional piano and strings": 100 beats a minute, quiet until 24 s, big hits at 43, 48, 53, 58, 62 and 67 s, the last one at 72 s, where the logo comes. Sounds are those already in the game.

## Check

Length, size and loudness of the finished file; no shot black, stuck or broken; pictures from all over the finished video looked at.
