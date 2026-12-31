# The Smother: the main goal of the space stage

Design: `specs/space-stage.md`, part 8b. What the user asked for on 2026-12-30: wiping it out is the goal; it begins opposite the player; big strands make a network;
Smother animals; peoples who fear it and help; worshippers who became smombies.

| Piece | Files |
|---|---|
| 1. The network: begins, spreads, grows, is cut off, saved (version 6) | `SpaceStage/Smother.cs`, `SpaceSave.cs`, `PlanetPlan.cs` |
| 2. Its looks: felt over globes, ground, houses and creatures; strands in space and on the map | `Shaders/Smother.hlsl`, `Globe`, `SiteGround`, `Works`, `CreatureSkin`, `MapStrand.shader`, `SmotherSights.cs`, `StarMap.cs` |
| 3. A taken world on foot: roots, knot, wardens, Smother animals, smombies, the heart, allies beside you | `SmotherGround.cs`, `Beasts.cs`, `Explore.cs`, `Village.cs` |
| 4. The peoples: what they say, joining, ships, worshippers' ships; the golden line and the small line under it | `Talk.cs`, `ShipFight.cs`, `SpaceHud.cs` |
| 5. Checks and pictures | `Editor/SporkBuilder.Smother.cs` |

- The planet's plan carries `felt` (its size, 0 to 5), so every place that draws a planet knows it. `Waking.Apply` leaves it alone.
- A world that is freed goes through `Visit.Renew`: mist, and everything stands there as itself.
- Smombies and wardens are `Beast`s with a design of their own, so all weapons work on them at once.
- Test word in a trial game: `felt` (a taken world at this star).
- Sounds: only those the user has picked (`Smother`, `Heart`, `Felt`, `Warden`, the music). Smombies are silent until the user picks (on the picker page since 2026-12-30: `smombie`, `smombiecome`, `smombiehit`, `smombiedown`, `smombiecrowd`).
- Later: the ending with new life (piece 9).

**Built 2026-12-30.** The user chose black over gray, and wanted the grass under it to turn black, too (`FeltPlant` in `Smother.hlsl`).
- In 100 made-up games it could always be wiped out, after 3 to 46 freed worlds (9 on the average), at one world every four minutes.
- Speed on a covered world: 4.4 ms a frame in space, 7.0 landing, 7.4 among its wardens, 6.9 while it is freed (`-speedSpace -speedFelt`).
- Checks: `CheckSmother`, `CheckSmotherGround`, `CheckSmotherPeoples`; pictures: `SmotherPictures`, `SmotherGroundPictures`.

**Vines, 2026-12-30.** The user wanted no yellow specks, vine-like plants of its own, and liked the bulbs.
- The specks are gone from the ground, creatures, houses, globes and the map; the bulbs are pale, and dark beyond some 65 m. Only roots and the knot shine from afar.
- `SmotherShapes.Vine` and `Shoot`, placed by `SmotherGround.Grow`: along the ground, in arches, up rocks and plants, or by themselves. They sink away with the felt, and nothing bumps into them.
- One vine is built at a time while landing (three at once made 12 slow frames, now 1). Speed: 4.5 ms a frame in space, 8.1 landing, 7.7 among its wardens, 7.2 while it is freed.
