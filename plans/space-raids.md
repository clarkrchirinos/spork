# Space, piece 8a: pirates raid your towns

What `specs/space-stage.md` (7, fights) asks for. The Smother, the other half of piece 8, comes after this.

## One raid
- Pirates who haven't given up, and peoples you have wronged, come for one of your towns. One raid at a time, at least ten minutes from the end of one to the next; the first comes eight minutes after your first town.
- 1 to 6 ships: more with every band you have beaten, and one more for a big town. Before your first band it is a single ship.
- **Warning:** two to four minutes ahead (the farther you are away, in leaps, the longer). News at the left in red; the line at the top says which town, how long, and how to get there; a red arrow on the star map, and the planet's card says so, too.
- **There they are:** they shoot at the town. It holds out two and a half minutes against one ship, and three quarters of a minute against six. The line at the top shows how much of its strength is left.
- It is the same raid wherever you are (`Raids.cs`):
  - **at another star:** it goes on by the clock, with the town's guns and friends nearby;
  - **over the town in space:** the ships are there; about half go for you as soon as you are near, the others for the town;
  - **on foot in the town's world:** they circle over the houses, low enough for your weapons. The guns of the town shoot, too.
- Whoever comes and goes in between finds as many ships as were left.

## How it ends
- **All beaten, and you were there:** shells for each ship and for the band, as in any fight. A band beaten this way counts for the golden line.
- **The town did it alone:** news, nothing lost.
- **Nobody stopped them:** they take some shells (30 a ship and 4 a house, never more than you have) and one to three houses fall, never below the first five. Houses grow again by themselves. Nothing else is lost, and it is never game over.
- **Your ship is beaten:** you are towed as always, and they get away with that.
- **You pay them, or say sorry:** they go, and the town is left alone.

## Guns of the town
- Three at most. The town buys its own with 10, 18 and 26 houses. You can buy one sooner: **T** in the town's world (200, 300, 400 shells).
- They stand at the way in, with a turning barrel. From space one sees their green shots come up from the ground.
- Friends within 20 light years of the town send two ships when you are there, and help from afar when you aren't.

## Saved
- `SpaceSave` version 5: the raid under way (`raid`), when the next one may come (`raidNext`); in `Change`: `guns`.

## Sounds
- None yet: the warning horn, the pirates' music and the shots wait for the picks on the sound page.

## Checks
- `CheckSpaceRaids`: when they come and how many; the warning, the line at the top and the map; the three ways of being there; guns bought by the town and by you; how it ends each way; saving in the middle.
- Once more: `CheckSpaceSaves`, `CheckSpaceStart`, `CheckSpaceFight`, `CheckSpaceTowns`, `CheckWaking`, `CheckHarbor`, `CheckStarMap`, `CheckTalk`, `CheckVisit`, `CheckFlight`, `CheckRealLight`, and the speed.
- `SpaceRaidPictures`.
