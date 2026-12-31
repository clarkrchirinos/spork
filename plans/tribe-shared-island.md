# The shared island, the wild creatures and the giant (piece 8)

Asked by the user on 2026-12-23 ("build the next part of the tribe stage"). Spec: `specs/tribal-stage.md`, "One shared island" and "Wild creatures and giants".

## Friends grow together (`SharedIsland.cs`)
- From the feast on, a trodden path grows between your village and a friend's, from both ends to the middle, in two minutes. Friends get paths between each other too. Tribes that only pay get none.
- Walking on a path is a third faster, for everybody (as with the Paths idea).
- By day somebody walks over for a visit now and then: a friend, or one of yours without a job. It looks at the fire for a while and goes home. An order from you always goes first.
- Mixed colours: a striped banner at every hut in both villages, and a collar of beads in both colours on every member.
- How long they have been friends is saved (`StrangerTribe.friends`); a friend from an older save starts at 0, so its path grows after loading.

## Wild creatures (`TribeWild.cs`, instead of the four stand-in herds)
- The nests are where the creature stage has them (`Wildlife.Layout`, used by both): the 12 nearest to your village, 3 creatures each. Never your pack's own species, and none right beside a stranger's landing.
- Shy ones run a little way from a hunter, then tire. Calm ones hit back (never the last blow). Fierce ones go for members of yours who come near their nest, two at a time, and let go when they are led too far away.
- A beaten wild creature leaves its meat behind; another one comes after 90 s, as before.

## Your pack
- They go for raiders, fierce creatures and the giant beside your guards. A beaten one limps to the fire and rests. They can't be hunted.

## The giant
- Two live on the island. About every 10 minutes one walks to a village: yours, or one time in three a tribe's. Never during a raid or a feast, nor while your tribe has fewer than 3.
- Left alone at your village for 20 s it breaks a hut. Builders mend it by themselves for half the wood as soon as there is enough. With no hut it eats 10 food.
- Hit enough, it stamps off home. If it was at a tribe that isn't your friend yet, you get a heart from them.
- It only fights back those who hit it. An arrow and the box at the top right say it is coming.
- Nobody dies against it by themselves: guards and pack back off when badly hurt, and stay away until they are better. Those you send yourself fight on.
- A broken hut leans over until it is mended.
- For testing: typing `stomp` sends one to you at once.

## Left out
- The favour "drive a fierce creature away" (the giant at their village takes its place).
- New sounds: the user picks those on the sound picker page (giant steps, a hut breaking).

## Checks
`CheckSharedIsland`, `CheckTribeWild` (both in `CheckTribeA`/`B`), pictures 89.
