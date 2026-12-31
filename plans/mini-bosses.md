# Two guards before the last fight: Hydravine (many heads) and Dreadsilk (the spider)

What the user asked for on 2026-12-30: "i want two minor planets you have to clear first that have mini bosses on it, i want the many heads to be one and the spider to be one. make it so that each fight takes about three minutes and give them their own special attacks so they are different from each other. give both of them epic cutscene that are unique to it." (Both were drawings 2 and 3 when the great flower was chosen.)

Names, worlds and Hydravine's rule were changed by the user the same day: "i need names … spider's planet would have huge black trees and he comes down from one of those, many heads boss would have a desert a wasteland, and the smother should be a planet of plains with the occasional vine tree"; "the heads can grow back as the name implies so the player has to go for the main head while the other heads are trying to kill the player."

**Where:** on two small worlds next to the star of the heart, where nobody lives. The Smother holds them from the beginning, and each feeds the heart by a strand of its own. These two strands never wither, no ally cuts them, and the heart stays closed until both guards are beaten. Older saved games get them, too. The map and the main goal name them. Freeing one brings 1,500 shells more.
No roots there: one lands, walks to the nest, and it begins. Both are 30 feet high; the great flower stays the biggest.

Both have two stages, the bar at the top with their own name, green lights that heal, and everything they do shows on the ground first. Sinking down keeps their strength where it was. Easy and Hard work as everywhere.

## Hydravine: it stays where it is, and grows back
Six necks with flower heads (4 in the first stage), and one in the middle with the heart.
**Its own rule:** burn a head, and after eight seconds **two grow back** (never more than six). Clearing them only buys a little time and a green light. What counts is the **main head** in the middle with the heart: it can be burnt from the beginning, half its strength in each stage.

| Attack | What it does | How one gets away |
|---|---|---|
| Bite | A head snaps down where you stand, and sticks there for a moment: burning counts double | Leave the ring |
| Bites in a row | Three heads (later five), one after the other | Keep walking |
| Spit | Glowing sap flies in arcs and leaves puddles that burn for a while | Keep out of them |
| Hot breath | A head breathes over a wide cone | Walk sideways out of it |
| Digging | A head dives into the ground, a mound of earth runs after you, and it bursts up under you | Run, and leave the ring |
| Scream | All of them scream together: three rings run out | Jump three times |
| Great bite | The main head rears up and comes down in a great ring, and then lies there with its mouth open: burning counts double | Leave the great ring, then burn it |

**Opening scene:** see `boss-entrances.md`.

## Dreadsilk: it walks, leaps and hunts
Eight legs of wound vines with a pale bulb at each knee, and one round body like a cage that glows red. It has no head: pale eyes sit all round its body, the greatest in front, and its mouth is right underneath, with two rings of teeth, six hooked jaws and red roots that hang round it. The heart is inside.
**Its own rule:** it is never in one place. Burn its **knees**: four in the first stage, six in the second. Then it falls on its belly, its cage opens, and the heart can be burnt.

| Attack | What it does | How one gets away |
|---|---|---|
| Stab | A front leg is raised and stabs. It sticks for a moment: burning counts double. Later three in a row | Leave the ring |
| Webs | It spits webs on the ground. Whoever walks in one is slow | Walk round them, or jump |
| Leap | It leaps into the sky; its shadow follows you, and then it lands | Get out of the shadow, jump over the wave |
| Charge | It rears up and runs along a lane. While it rears up its **eyes** are open: shoot them, and it stumbles and lies there | Step aside, or shoot its eyes |
| Call | It rears up and calls, and small versions of itself come down round you on threads: three in the first stage, five in the second. They stand up and run after you | Rings show where they land. One short burst each |

**Opening scene:** see `boss-entrances.md`.

## Their worlds
`PlanetPlan.lair`: **Wastes** (Hydravine: red dunes, giant bones, dead bleached trees), **Woods** (Dreadsilk: black trees 30 to 56 m high in pale mist; the oldest stands behind its nest, and its thread hangs from a bough), **Plains** (the Smother: golden grass, vine trees with bulbs, black round the heart). They keep their look when they are free. Nothing high grows within 34 m of a guard.

## How
- `Giant.cs`: what all three share (out of `SmotherBoss.cs`): bent vines, camera, marks on the ground, healing lights. `MiniBoss.cs`: the stages of these two. `ManyHeads.cs`, `Spider.cs`.
- `Smother.cs`: `Guard` in the saved game, `Post`, `GuardOf`. `PlanetPlan.guard`. `SmotherGround.guard`.
- Sounds: only those the user has already picked. Their own voices wait for the user.
- Test words in a trial game: `heads` and `spider` (like `boss`).

Checks: `CheckHeads`, `CheckSpider` (scene; each attack hurts who stands still and nobody who gets out of the way; own rule; a pretend player needs about three minutes), `CheckSmother` (both are there in every game, and the heart is closed until they are beaten), `CheckBoss` as before.

Films of all three opening scenes, with their sounds: `FilmFlower`, `FilmHeads`, `FilmSpider` (`Editor/SporkBuilder.BossFilms.cs`) make `Logs/films/*.mp4`. Only in a copy of the project.
