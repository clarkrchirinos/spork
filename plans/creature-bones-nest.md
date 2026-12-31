# Creature stage: bone piles, home nest and mating

This follows `specs/creature-stage.md`, the "Bone piles" and "Your nest" sections.

## Changes
- `Scripts/CreatureStage/BonePiles.cs` (new):
  - 12 piles of bones (rib arcs, long bones and a skull) on dry, open ground, away from nests and your home.
  - `InReach`. Holding E for 2 s while in reach digs through a pile: progress shows in the hint, and leaving reach resets it.
  - A dug pile gives a part not found yet, or 25 DNA if every part is found. Then it sinks and turns grey, and it can't be dug again.
- `Scripts/CreatureStage/LandMating.cs` (new):
  - Your home nest at `Island.NestSpot`: a ring of sticks, a soft glow and a bobbing golden marker.
  - E at the nest calls a mate: a creature like yours walks in from up the beach with pink hearts spinning over its head.
  - When it reaches you, it lays an egg in the nest and leaves. The camera moves in on the egg, the screen washes pink, and the creature editor opens.
  - Walk! hatches the new creature out of the egg.
  - A mate that can't reach you in 25 s comes straight to you.
  - It is cancelled if you're beaten.
- `LandPlayer`: `useHeld`.
- `CreatureStageGame`:
  - Order for E: a friend nearby (pack), then a bone pile (hold), then the nest (call a mate).
  - The first time you come to your nest, a message tells you what E does there.
  - `CloseEditor` hatches the egg.
  - Dying cancels mating.
  - Hints:
    - "Hold E: dig through the bones"
    - "E: call a mate"
- `Wildlife.NestModel` becomes reusable for the home nest.

## Check
- `CheckCreatureNest`:
  - 12 piles, apart and on land;
  - the hint near a pile;
  - holding E for 2 s gives a new part once, and a second dig does nothing;
  - letting go resets the progress;
  - with all parts found, a pile gives DNA;
  - E away from the nest doesn't call a mate;
  - E at the nest: the mate walks in with hearts, reaches you, lays an egg in the nest, and the editor opens;
  - Walk! hatches the new design at the egg;
  - dying wakes you at the nest with a tenth less DNA;
  - previews `69-creature-bones.png` and `70-creature-nest.png`.
- Then run `CheckEverything`.
