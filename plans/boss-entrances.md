# The entrances of the three giants

Asked for: much more build-up. The player has waited for this since the game was started.

## Before anything shows itself (you still walk)
From 95 m on (the great flower: once its roots are burnt; every burnt root already makes the ground jump):
- The day goes dark. The ground thumps, as if something walked under it: every five seconds far away, every second near it. Close by, the music stops.
- Three short lines at the left, one after the other.
- **Hydravine:** little flowers with teeth turn after you and duck when you come near; a mound of earth circles round you.
- **Dreadsilk:** threads hang down from the trees, more and more of them; small spiders sit and watch you, and shoot up their threads when you come near.
- **The Smother:** with every thump red light runs through the ground from you to the heart.

## The scenes (hold a key to skip, as before)
All three: silence first, then the big moment, then a card with the name in the middle of the screen, then the bar.
- **The Smother, 26 s.** Your creature, alone in the dark. From above: red light races in from the horizon, beat by beat, faster and faster. The heart swells, and goes out. Nothing. Then it bursts out of the ground and past the view. Arms, one with each stroke of lightning, seen over your shoulder. The shut flower bends down to look at you. Then it blooms and roars.
- **Hydravine, 21 s.** The little flower sees you, shows its little teeth, and ducks. Silence. Three mounds race in, right past you. A great head for each. The little one comes back, looks up at the others, and swells up to the giant in the middle.
- **Dreadsilk, 20 s.** A thread comes down beside your creature. Eyes open far above, in the old black tree, and go out. Then it comes down behind your creature, without a sound. Your creature turns round, and it is gone. It drops onto its nest, small ones run off in all directions, and it roars.

## Where
`Giant.cs` (dread, thumps, cuts, lightning, card), `ManyHeads.cs`, `Spider.cs`, `SmotherBoss.cs`; `SiteSky.dread`; `SpaceSounds` (silence); `SpaceHud` (card). Only sounds that are already picked.

Checks: `CheckGuard` and `CheckBoss` also: it gets dark and thumps before, silence, the card before the bar, the view never in the ground.
