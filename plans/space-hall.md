# Space stage, piece 1: the hall of creatures

Each creature that finishes the creature stage is kept on this computer, so that it can live in space in later games.

- `Scripts/Creature/CreatureHall.cs`: a list in the player's own folder (`creature-hall.json`, with a `.bak`), written as safely as the saved game.
  - `Keep`: once each. The same name and the same looks is the same creature. Without a name it isn't lost: it is called Walker, as everybody is at first.
  - `Others(playing)`: everybody but the one you are playing now (same name, or same looks), for piece 6.
  - `BringFromOldSaves`: once per computer, the creatures of saved games that are past the creature stage, from this folder and those of the
    game's older names (the save and the one before it). The files are only read.
  - A damaged list is put aside as `creature-hall.json.damaged`, and the one before it is used. A creature nobody could draw is left out.
- `HilltopEnding.LightTheFire`: keeps the creature. (Only there does the creature stage end.)
- `SaveGame`: says where old saves are, and reads one without touching it.
- The checks never touch the real list: in batch mode there is none unless `CreatureHall.TestFile` is set.
- Check: `CheckCreatureHall`.
