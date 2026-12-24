# Shells, harder fights and a better punch (war stage); two lessons and faster strangers (tribe stage)

The user, 2026-12-24: *"in this game shells are the currency so in war stage the player can gather shells from the shore or look camps
for them, with shells the player can buy peoples trust so if the player has enough shells he or she can make the two towns like them.
in tribe stage remove fire dance from the tutorial and replace it with having the player place the thinking stone. also add the camera
controls to the tutorial so after it says do wasd have it do e and q for camera. in tribe stage it took forever for another tribe to
appear make the time less. make the rumblers orange so they match the island but make the yellow if the player is orange. make the
fights harder and longer. make the punch look better. get rid of the option to go back to your village in war stage."* And, while this was being made: *"make the gun parts look better."*

What the user didn't say was chosen by Claude and is easy to change: every number, where the shells lie, how the talk goes.

## 1. Shells buy trust
- **On the shore:** little groups of fan shells lie on the beaches of every island; walk over one to pick it up. New ones wash ashore
  after a while, not where you are looking.
- **In the camps:** every camp has a basket of shells. E takes them, also while they are still there, if you can sneak in.
- **You begin with** some of the shells from your village's store (15 at most).
- **Trust:** the chiefs of the two towns that can become friends tell you what they ask for. G beside the chief (gun away) gives them
  your shells. What you do for them counts too: every thing done for them takes off a third of the price. Once they trust you there is
  peace, just as after the three things. A town you shot at once asks for more; one you shot at twice wants no peace any more.
- The number of your shells is at the top right with a little picture; the trust is a small bar over the words at the chief's side.
- The golden line says so when you have enough.
- No new sounds: the one of a gun part, softly.

## 2. Harder and longer fights
More health, better aim, more of them shooting at once, less running away, and a **second wave**: when half of a camp is beaten, more
come out of its huts. Your own health takes longer to come back. The home island is the mildest, the last one the hardest. Measured with
the checks that play the whole stage: the pretend player should get into danger and lose now and then.

## 3. The punch
The fist stays a round ball that goes straight out. New: an arm of its own (smooth, in your skin, wrapped in cloth) for every creature,
drawing back first, stretched while it flies and squashed when it lands; streaks of air; a burst of light, sparks and a ring instead of
the flat star; the view gives a jolt; whoever is hit is lifted off its feet and falls back.

## 4. The gun parts
All 28 parts are modelled anew in `WarStage/GunLooks.cs`: the same names, sizes, numbers and places (saved guns stay as they are), with real shapes and materials instead of balls and sticks. At the workbench the whole gun fits between the shelf and the card.

## 5. Small ones in the war stage
- The tribe on the volcano island is orange (yellow if you are orange); whoever had that colour takes the one that is free now. In a new
  game the Rumblers get the volcano island if you met them, and they have that colour in the tribe stage already.
- No way back to your village (tribe stage) from the card or the pause menu.

## 6. Tribe stage
- Lessons: move (W A S D), **turn (Q and E)**, pick, send, jobs, hut, egg, **thinking stone**, map, ready. No fire dance.
- Strangers: the first raft after about a minute (the lessons hold it back for 2.5 minutes at most), the next ones 4 minutes apart.

## Files
`WarStage/ShellHunt.cs` (new: shore, baskets, picking up), `WarStage/TownTrust.cs` (new, part of `Town`), `WarStage/Tough.cs` (new: how
hard each island is), `Camps`, `Soldier`, `Landing`, `Town`, `TownFriends`, `FirstPerson`, `Punch`, `Fist`, `GunHands`, `Isles`,
`WarSave`, `WarGoals`, `WarHud`, `Discovery`, `WarStageGame`; `TribeColours`, `Strangers`, `TribeSave`, `Tutorial`.
Checks: `CheckShells`, `CheckTough` (new), the war stage's others, `CheckTutorial`, `CheckStrangers`; pictures 119.

## Done (2026-12-24)
- Everything above. Home asks for 40 shells, the ones behind the thick walls for 60.
- The gun parts needed one more thing: `MeshKit` got the way tiny triangles face wrong (Unity calls very small ones nothing), so small
  shapes looked jagged. They are worked out a thousand times bigger now, for the whole game.
- Fights, measured by the pretend player (steady hand, fast gun): 20 to 60 seconds each. It is beaten 1 to 3
  times on the way through the whole stage, before never.
- The boats bring one raider more only from the Rumblers: with six of the last tribe the village was lost in 15 seconds.
- Found by the checks: a town got well again when everybody outside was beaten and you stood back before the others had come out.
- Not made: nothing else can be bought with shells yet.
