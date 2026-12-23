# The three towns over the sea (war stage, piece 6b)

The user, 2026-12-23: *"continue working on the war stage"*. From the spec: each island has one main town, and each fights in its own way. Numbers and details below are chosen by Claude and easy to change.

## What you get
| | Thick walls (island 2) | Big guns (island 3) | Good at everything (island 4) |
|---|---|---|---|
| The town | A high log wall all round, one gate, two towers | Open, big huts, a huge gun as landmark, no low walls | Low walls all round, a lookout |
| Who is there | 6 guards with big shields, 2 on the towers, the chief | 7 with big guns, the chief | 8 with good guns, the chief |
| How they fight | Slow, their shots hardly hurt. A shield stops shots from the front | A hit takes half your health. They shout first, stand still for a second before they shoot, run straight at you, never take cover and run after every noise | Take cover, two go round behind you, call help from the nearest camp that isn't yours |
| What works | A shotgun breaks the gate (others need long); from the side; or peace | From afar, or luring them one by one | Camps first, your squad from two sides |
| How it ends | Peace or beaten | Beaten | Beaten |
| Parts | peace: 2 (shield parts), beaten: 2 others | 2 | 2 |

- **Each camp taken there** means one guard fewer, as at home.
- **Peace with the thick walls:** come to the gate with your gun away (H) and it opens. Their three things: take the camp near them; bring back their great shell horn from another camp; stand by them in one attack. Sorry once, as at home.
- **On the map and the strip:** a mark for the town; the map says "Peace", "Yours" or nothing.
- All four settled: the news says so (the end card is piece 7).

## Building it
- `Town` gets a kind (0 to 3), its save comes from `Isle.town`; words, thing to bring back, guards and model per kind. The place is already chosen by `Camps.Places` for every island.
- `Soldier`: a `Way` (how it fights): pace, stray, damage, waits, cover, hearing, shield, tower, going round.
- `TownWall` (new): logs, gate (health, opening), towers.
- Peace is only possible for kinds 0 and 1.

## Check
`CheckTowns`: on each island the town stands, can be walked to, is saved; the gate (closed, opens for a gun put away, broken by a shotgun in few shots); shields; big guns take half your health, first shot misses, no cover; going round and help; peace at two only; parts all different. What the biggest fight costs. Pictures 107a and on.

## As built
- Four gun parts were left, not eight: soft stock (thick walls, by peace or beaten), twin barrel (big guns), horn stock and eye stalks (the best ones).
- Shields go down while their owner reloads, and a heavy shot knocks them down for a moment.
- Only one big gun shoots at a time, and it glows for a second first.
- Guards: 7, 6 and 7 at first, and 4, 3 and 4 when all camps there are taken. With small shots the gate takes very long; a shotgun up close needs a few.
- Code: `Town.kind`, `TownWall` (wall, gate, towers, huge gun), `Fighter` in `Soldier`, `Isle.town`. Check: `CheckTowns`; pictures 107a and on.
