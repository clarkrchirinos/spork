# The last fight: the great flower

What the user asked for on 2026-12-30: "for the end i want a big boss fight, the boss should look like a bunch of vines", "like 50 feet tall", "make it epic". Out of four drawings they chose number 4: "i like the thought of the great flower but have it's attacks consist of, make vines burst straight out of the ground, arm pound, bulb laser, and snatch which grabs you and throws you to the ground."

**When:** on the heart's world, once its strands are cut and its three roots are burnt, and you come near (or shoot at it).
**The opening scene** ("i want it to have an epic cutscene where there's rumbling and then it bursts out of the ground, then the boss bar appears with The Smother on it"), ten seconds, any key held skips it:
it rumbles more and more, red cracks run through the ground, small vines shoot up; it bursts out in a cloud of dust; its arms whip up one after the other; it blooms, shows its teeth and roars; then the bar with **The Smother** on it fills up, and the view goes back behind you.
You can't move and nothing can hurt you meanwhile. It plays the first time it wakes, not again after you sank down.

The ball of ropes bursts open, a trunk of wound vines grows out of it, and at its end a black flower opens, 11.5 m across, its top 50 feet high. Its mouth is full of teeth, the red heart is in it, and round it stand six arms, each with a big pale bulb.

**Three stages** ("give it stages each have it do something different"):
1. **The ground wakes**, 4 arms: vines out of the ground, pounds, sweeps, seeds.
2. **The bulbs burn**, 5 arms: the laser, petal blades, and pounds that send out a wave.
3. **The flower hunts**, 6 arms: the snatch, its breath, two lasers crossed, five blades, a ring of vines round you, sweeps there and back.

In each:
1. The mouth is shut. Burn the bulbs: each time an arm withers. While an arm lies on the ground after a pound or a snatch, burning counts double.
2. All arms gone: the flower sinks down before you and its mouth opens. Burn the heart until a third of its strength is gone. After a while it shuts, and two arms grow back.

**Harder and more fun** ("make the boss have more attacks that relate to it and make the boss fight harder and more fun"): two attacks may come together; the fewer arms it has left, the wilder it gets; it hits harder from stage to stage (x 0.75, 0.95, 1.1).
In return there is something to win: shooting into its mouth while it breathes in makes it choke, and every burnt bulb leaves a **green light** that heals.
It takes **five minutes** ("i want the boss fight to take five minutes"): a pretend player who dodges well needs 299 seconds on Regular and gets down to a fifth of its health. Easy and Hard: `plans/difficulty.md`.

**Its attacks** (everything is shown on the ground first):
| | What it does | How one gets away |
|---|---|---|
| Vines | They burst straight out of the ground: round 1 three times where you stand, round 2 a row, round 3 a ring round you and then the middle | Leave the glowing spots |
| Pound | An arm rises, a line glows, it comes down. From round 2 a wave runs out from it | Step aside; jump over the wave |
| Laser | A bulb gathers light and burns along a line. Round 3: two at once, crossed | Get off the line |
| Snatch | A hand hangs over you, its ring follows you, then closes. It lifts you up and throws you down | Run when the ring closes. If it has you: shoot the bulb that holds you, and it lets go |
| Sweep | An arm sweeps low over the ground in a half circle; in stage 3 there and back | Jump over it |
| Seeds | It spits glowing seeds. Where one lands, a little flower with teeth grows and bites whoever comes near | Leave the spots; one short shot burns a flower |
| Petal blades | Three (later five) of its petals spin out along loops on the ground, and back to it | Stand between the loops |
| Breath | Its mouth opens and draws you in. Whoever comes too near is bitten and spat out | Run away, or shoot into its mouth: it chokes, and all its arms lie on the ground for five seconds |

Wardens come at the beginning of rounds 2 and 3. Allies shoot at arms, too. Sinking down is not the end: you wake in your ship, its strength stays as it is, only its arms grow back. While it is awake no new strand can shut its heart.

**So that one sees it:** a pale rim on its vines, a red glow behind it that beats with its heart, and a view that stands further back and wider while it is near.

(Before it come two smaller ones, see `mini-bosses.md`.)

**How:** `SmotherBoss.cs`, and `SmotherBoss.More.cs` (sweep, seeds, blades, breath, lights). Arms and trunk are one mesh each along 17 points, bent in `Works.shader` (`_Felt` 4, `_Rim`), so nothing is worked out per corner in C#. `LandCamera.wide`.
The bar at the top takes the place of the golden line: its name, its strength in three parts, the name of the stage, and what to do now. Music: `Fight`. Sounds: only `Warden` and `Felt`, which the user has picked; its own voice and the laser wait for the user.
Test word in a trial game: `boss` (in space; the nearest world is then the heart's, its roots burnt).

Checks: `CheckBoss` (a pretend player beats it; every attack can be dodged; standing still hurts; sinking down keeps its strength), `CheckSmotherGround`; pictures: `BossPictures`.
