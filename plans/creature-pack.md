# Creature stage: the pack

This follows `specs/creature-stage.md`, the "Your pack" section.

## Changes
- `Scripts/CreatureStage/Pack.cs` (new): this is part of `Wildlife` (a partial class).
  - `pack` holds up to `MaxPack` 3 creatures.
  - `Invite(w)` and `SendHome(w)`.
  - `StepPack`: a pack friend follows behind you in a spread-out line. It runs to catch up, and jumps to you if it's left far behind. It attacks the pack target (what you attack, or whoever bites you).
  - `HurtPackFriend`: a pack friend at zero health falls over, leaves the pack and, after a while, goes home to its nest, still your friend.
- `Species.cs`:
  - `Wildlife` becomes partial.
  - `WildCreature.inPack`.
  - A chasing creature bites the nearest of you and your pack friends.
  - Pack friends don't push you about.
- `Friendship.Gain` gets a pack count: each pack friend adds 0.04 to a right copy.
- `CreatureStageGame`:
  - E next to a friend invites it, and E next to a pack friend sends it home. Only friends can join, and at most 3.
  - The pack target is set when you attack or get bitten.
  - Hints:
    - "E: invite the X to your pack (1/3)"
    - "E: send the X home"
    - "Your pack is full"
- `LandHud`: a "Pack 2/3" label under the DNA.

## Check
- `CheckCreaturePack`:
  - only friends can join, and the 4th is refused;
  - the pack follows you while you walk, and catches up after a jump far away;
  - it attacks your target, which loses health faster than from your bites alone;
  - bites from a chasing creature hit the nearest pack friend;
  - a beaten pack friend leaves the pack, goes home, is still a friend, and can be invited again;
  - E sends a friend home;
  - the pack makes friendship fill faster;
  - preview `67-creature-pack.png`.
- Then run `CheckEverything`.
