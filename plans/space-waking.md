# Space, piece 7: waking planets, towns, the harbor and ship parts

What `specs/space-stage.md` (6 and 7) asks for, and how it is made.

## Waking a planet
- Any world with ground and without a people can be woken. Four things it needs, each 0 to 1: air, warmth, water, life. What it has by itself counts: many have one or two already.
- On foot, **T** opens a small panel: the four steps with what is there, and one button for the next one, with its price in shells.
  1. **Air:** an air tree is planted beside you. It grows, and the sky takes on color. No helmet needed next time, or as soon as it is done.
  2. **Warmth:** a sun mirror (cold worlds) or a shade sail (hot ones) goes up into the sky, seen from space, too.
  3. **Water:** an ice rock comes down behind the hills, with a flash and a long rain. Seas fill.
  4. **Life:** seeds. The ground turns green, in that world's own colors; animals you have scanned elsewhere come along.
- Prices: 150, 200, 200 and 250 shells, a town 400. (A challenge pays 150 to 400, so a world is two or three of them.)
- Each takes 60 to 100 seconds of play, wherever you are meanwhile. News tells when it is done. In order, one at a time for each world.
- `Waking.cs`: `Change` (what was done to one world, saved), `Waking.Of(plan, change)` gives the plan as it is now: everything else (globe, ground, sky, plants,
  animals, helmet) goes by the plan, as it does already. So a woken world is right everywhere at once, from space and on foot.
- From space it changes little by little while you watch: the globe gets its colors, sea, air and clouds again each second or so.

## Towns
- Once all four are there: the same panel says "Build a town" (shells). It stands where you stand (84 m or more from the ship), on flat ground of its own; mist hides the land for a moment while it becomes the new one.
- Its houses are the player's own house designs (`HouseBody`) from the modern war; without any, the first ones there are. 5 houses at first, up to 30, one more every 40 seconds of play.
- Your own creatures live there and greet you. Shells: 1 for each house every 20 seconds. At most 30 towns.
- Pirates who raid your own towns come with piece 8, together with its warnings and the way to ward them off.
- Lights on the night side, a green sign on the star map.
- Beaten in space, you are towed to the nearest town, not always home.

## The harbor and ship parts
- In a town (E at one of your people) or over a world with a town of yours, or over home: **H** opens the harbor: what your ship can do, and what there is to buy.
- Six things in three strengths each: engine (reach and speed), shield, hull, cannon (beam), burst, seeker, net; tools: a wider hold and a stronger scanner.
- "Change its looks" opens the ship maker as it is today. Parts for looks and parts that do something never mix, so every design still flies.
- Weapons of the ship: 1 to 4 in space, like on foot.

## The golden line
… meet a people → grant a wish → **wake a planet → build a town → buy an engine** → beat a band → three towns.

## Checks
`CheckWaking`, `CheckSpaceTowns`, `CheckHarbor`; and `CheckFlight`, `CheckSpaceSaves`, `CheckSpaceSpeed`, `CheckSites` once more with woken worlds.
