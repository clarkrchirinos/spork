# Creature stage: making friends (social moves)

This follows `specs/creature-stage.md`, the "Making friends: copy their moves" section.

## Changes
- `Scripts/CreatureStage/Social.cs` (new):
  - `SocialMove { None, Sing, Dance, Pose }`.
  - `Social`, the copy-the-move game with one creature. It has the friendship bar, the move being asked for, a time window, gains and losses, losing interest (30 s cooldown) and making friends.
- `Scripts/Creature/CreatureBody.cs`: `move` and `moveTime`. In `Animate`, the body acts out Sing (head up, mouth opens), Dance (hop and sway) and Pose (rears up).
- `Scripts/CreatureStage/Species.cs`:
  - `WildCreature.friend` and `interestAt`, and a new `Social` state where it stands and faces you.
  - `Nest.befriended`.
  - Friends and befriended species can't be attacked.
  - Guards don't attack while you're making friends with one of their nest.
- `Scripts/CreatureStage/LandPlayer.cs`: keys 1, 2 and 3 set `movePressed`.
- `Scripts/CreatureStage/CreatureStageGame.cs`:
  - It starts a session on 1/2/3 near a creature, steps it, and handles `Befriend` (XP for each creature, and species XP plus a part when the whole nest is befriended).
  - Giants and species you've fought refuse, with a message.
  - The hint shows "1/2/3: make friends".
- `Scripts/UI/LandHud.cs`: a friendship panel with the name, the bar, and the asked move with the key and a closing ring.

## Numbers
- The bar starts at 0.25.
- A right copy adds 0.16, plus 0.1 for each point of the move's skill (singing mouth, dance plume or long legs, crest or frill for Pose).
- A wrong key takes off 0.15, and a miss takes off 0.12.
- The time window is 2.2 s, with a 1.1 s gap between moves.
- Walking more than 12 m away loses interest.

## Out of scope
- Pack bonus (the pack is the next piece).

## Check
- `CheckCreatureSocial`:
  - right copy fills, wrong lowers, a miss lowers;
  - a crest fills Pose faster;
  - the full bar makes a friend (20 XP);
  - the whole nest makes a species friend (65 XP and a part);
  - giants refuse, and a fought species refuses;
  - friends can't be attacked;
  - walking away loses interest and starts the cooldown;
  - preview `65-creature-social.png`.
- Then run `CheckEverything`.
