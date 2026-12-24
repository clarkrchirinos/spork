# The war comes to you, and one clear thing to do

The user, 2026-12-24: *"continue working on the war stage"*. Until now nobody ever attacked you, and the stage never said what to do
next (the user asked for clearer goals in the creature stage before). Everything here is suggested by Claude and easy to change.

## 1. Boats attack your village
- **Who and when:** the two tribes that love guns (big guns, good at both), once you have taken a camp on their island and their town
  still stands. With two of their camps, word comes from home while you are still on their island, and they arrive soon after you get
  back. Otherwise they come when you have been near your village for a while and nobody fights. Each comes once if you win, twice at most.
- **How:** "Sails!" Two rafts in their colour come in from the sea for about 20 seconds: time to change your gun, or to shoot at them
  from the beach. Then they run to your village and pull your flag down. (Your village has a flag on a pole now.) It takes them
  25 seconds beside it; stand by it yourself and it goes up again. Your people run into their huts. Your squad fights along.
- **You win** when all of them are beaten: their town has a guard fewer for good, somebody new joins the squad if there is room, and
  your people come out and jump for joy.
- **You lose** when the flag is down, or you are beaten: they win back one of the camps you took from them, and sail home. Nothing else.
- Not saved half way: Continue begins it again.

## 2. One thing to do at a time
A golden line under the strip at the top: what, and how far and which way, in words; a golden marker over the place (the one of the
creature stage). It comes from how things stand, so nothing is saved: raise your flag / beat the raiders / defend your flag / take a
camp / meet the town / what the town asked for / beat the town / sail to the next island / sail home. It never forces anything.
Hidden during the lessons, talks, stories and the crossing. The line about the town at the lower right moves up there.

## 3. The whole stage in one check
`CheckWarWhole` and `CheckWarWholeFight`, promised in the spec: from the discovery to the last card, once with two peaces, once with none, through
the real keys and saves, following the goals only: if a goal is missing or wrong, it gets stuck.

## Files
- `WarStage/Landing.cs` (new): the rafts, the crew, the flag. `WarStage/WarGoals.cs` (new): the goal and its marker.
- `Camps` (foes, who can be hit, wake up), `Boat` (its place and rocking also for their rafts), `Town` (a guard fewer), `Isles`
  (`Isle.came`, `Isle.repelled`), `Discovery` (your people hide), `WarHud` (the lines, the mark on the strip), `WarStageGame`.
- `Editor/SporkBuilder.WarLanding.cs` (`CheckLanding`, `CheckLandingIsles`, `CheckWarGoals`, pictures 118), `Editor/SporkBuilder.WarWhole.cs`.

## Done (2026-12-24)
All of it. The whole stage was played by the check in both ways, doing only what the golden line says: about 5 minutes of fighting, with
the walking and talking left out. A steady player with a full squad is never beaten in it, and one with a shaky hand and no squad
neither, though it takes half as long again: it is on the easy side. A frame costs 10.3 ms in real play, as before.

No new sounds: the shout, the sail, the flag, the cheer and the fighting tune that were picked already.
