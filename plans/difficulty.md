# How hard the game is

What the user asked for on 2026-12-30: "add a difficulty system into the game, easy is half as hard, default is regular, and hard is twice as hard."

**One rule in every stage:** whatever hits you or your side hurts **half as much** on Easy, as always on Regular, and **twice as much** on Hard. Nothing else changes, so nobody has to learn another game.

**Where:** Settings (main menu, and Esc in every stage), three buttons: Easy, Regular, Hard. It can be changed at any time, also in the middle of a fight, and is kept with the other settings. Whoever never touches it plays on Regular.

**How:** `GameSettings.Difficulty`, and `GameSettings.Hurts` (0.5, 1, 2), used where each stage takes health away:
| Stage | Place |
|---|---|
| Cell | `PlayerCell.Hurt`, `Poisoned` (Easy: eight hits instead of four; Hard: two) |
| Fish | `FishPlayer.Hurt` |
| Creature, and on foot in space | `LandPlayer.Hurt`; friends in the pack: `HurtPackFriend` |
| Tribe | `Member.TakeHit`, for your people and friends hit by others; and the kick of hunted prey: `HitBack` |
| War | `FirstPerson.Hurt`; your squad: `Soldier.Hurt` |
| Modern war | `VehicleMind.Hurt`, for what is on your side |
| Space, flying | `ShipFight.Hurt` |

Batch checks always run on Regular, whatever the player on this computer has chosen.

**The last fight** takes five minutes on Regular (`plans/space-boss.md`).

Checks: `CheckDifficulty` (each stage), `CheckMainMenu` (the buttons, and that it is kept), `CheckBoss`, `CheckBossEasy`, `CheckBossHard`.
