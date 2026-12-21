# Creature stage: Save/Continue and the hilltop ending

This follows `specs/creature-stage.md`, the "Saving" and "The ending" sections.

## Save / Continue
- `Gameplay/SaveGame.cs`: `SaveData` gets the creature-stage fields:
  - `creature` (CreatureDesign), `xp` and `deaths`;
  - `places` (found places);
  - `friends`, `beatenOnce` and `pack` (creatures named "nest.member");
  - `foughtNests` and `beatenNests`;
  - `dugPiles`.
  - It already has `dna`, `unlocked`, `position`, `yaw` and `health`.
- `CreatureStageGame`:
  - `Save()`, hooked to the pause menu's Save button.
  - `LoadSave(s)`:
    - It puts back the design, DNA, XP (and size), found parts and places.
    - Friends and whole befriended species, fought species, and beaten species (whose nests are left empty).
    - Dug piles stay flat.
    - The pack is invited again and placed next to you.
    - You stand where you saved, with the same health. A welcome-back message shows.
  - `Start()` checks `SaveGame.TakePending("CreatureStage")` first.
- `BonePiles.MarkDug(pile)`: used by digging and by loading.
- Saving is the same one save file. Continue on the main menu already opens the scene named in the save.

## The hilltop ending (`HilltopEnding.cs`)
- The 8th brain segment fills (`OnBrainFull`), and the stage goes into Ending mode:
  1. A quick fade to black (0.8 s).
  2. The creature stands on the hilltop, looking out, with its pack round it.
  3. The camera rises and circles slowly for 6 s.
  4. A fade, then a card: "Your creature is getting clever.\nThe tribe stage comes next." with a Main Menu button.
- I'm putting the creature straight onto the hilltop after the fade, instead of walking it there. The hilltop can be far away, and a long walk could get stuck.
- The pause menu is off during the ending, and so is the input (as in the fish stage).

## Check
- `CheckCreatureSave`:
  - Save writes the file.
  - Continue opens the creature stage.
  - Everything listed above comes back the same.
  - The species beaten earlier stays empty.
- `CheckCreatureBrain`:
  - 100 XP fills a segment and grows the creature.
  - Filling the 8th segment starts the ending.
  - The creature ends up on the hilltop with its pack.
  - The card shows with Main Menu.
  - Preview `71-creature-ending.png`.
- Then run `CheckEverything`.
