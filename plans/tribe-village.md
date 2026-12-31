# Tribe stage, piece 2: the living village

Second piece of the build order in `specs/tribal-stage.md`: jobs that do something, goods, huts, eggs, eating, day and night.

1. **World things** (`Worksite`): what a member can work at: trees (wood), rocks (stone), fruit trees and bushes (food), shells on the beach, wild prey (meat), a building going up.
2. **Members** go out, work a while, carry what they got home and put it down. Right click on such a thing sends whoever is picked to do that once.
3. **`Village`**: goods with a limit, jobs by number, beds, eggs, eating (1 food each 2 minutes; at 0 everyone is at half speed).
4. **`Buildings`**: a hut (12 wood, 4 beds) and a store (10 wood, 5 stone, room for 100). Placed with a green or red shadow, built by the builders.
5. **`JobWear`**: basket, pointed stick, hammer, shield, on any body.
6. **Day and night** (`DayCycle` from the creature stage): at night everyone but the guards goes to the fire, which lights the village.
7. **Screen**: stores, jobs with - and +, egg, buildings, what a right click would do, and one next goal at a time so there is always something to aim for.
8. **Wild prey** is a simple stand-in (4 herds of 3) until piece 8.
9. **Smaller things**: Shift adds to who is picked; a slow moment can't make anyone jump.

Bugs found on the way: a creature whose mouth is high up (a long raised neck) couldn't reach food on the ground.

Checks: `CheckVillage`, and the older tribe checks changed only where members now really work.
Not in this piece: feasts, ideas, strangers, fighting, saving, sounds.

## Decided while building
- Shells and stone are wanted less often than fruit and wood (3 and 2 times less): with an even split the gatherers let the food run low, and nothing costs shells yet.
- A new grown-up has no job until you give it one; the screen says so.
- One store per village. The hut has one shape for now; the four hut shapes of the tribe maker come with the strangers.
- The campfire's light is worked out in our own shaders (`FireLight.hlsl`), plus a normal lamp for the things that use Unity's.
