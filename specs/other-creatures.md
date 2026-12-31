# Other creatures (cell stage)

The designer makes the other cells (threats, prey) with the same body editor. Players never see the maker.

## Access
- While swimming, type the code `sporkdv` (no "e", because E opens the cell editor) on the keyboard. The creature maker opens.

## Creature maker
- A list of saved creatures: name, size, Edit, Delete (press twice to confirm).
- "New creature" starts from the starter cell; "Close" goes back to swimming and respawns the creatures.
- Edit opens the body editor in creature mode: DNA is free, the top-left box becomes a size picker (Small, Normal, Big), Done saves and returns to the list.
- Sizes, relative to the player's cell: Small 0.4x, Normal 1x, Big 3x. Spawned per design: Small 5, Normal 3, Big 3 (Big ones spread evenly round the edge; they come back on the far side from the player).

## Saving
- `CreatureLibrary` saves a JSON list. In the Unity editor: `Assets/Spork/Resources/Creatures.json` (ships with the game). In a build: `persistentDataPath/creatures.json`, falling back to the shipped file.

## Behaviour (`CreatureCell`)
- Wanders; grazers seek seaweed, meat-eaters seek meat, and both eat with their mouths only.
- Meat-eaters at least 0.6x the player's size hunt the player when close and bite with their mouths.
- Creatures much smaller than a meat-eating player flee from it; a creature that gets hurt flees for a while.
- Spikes, toxin and spark hurt whoever bites them (player or creature).
- The player's meat mouth swallows creatures at most half its size whole (extra DNA and progress) and bites bigger ones; dead creatures drop meat. Dead creatures come back after a while, away from the player.
- Bodies push each other apart, heavier ones less.

## Player health
- Health meter under the top bar, red flash when hurt, slow regeneration.
- At zero health the cell is eaten: it respawns somewhere quiet with full health, keeping its DNA and progress.

## Files
- `Scripts/Cell/CreatureLibrary.cs` (new), `Scripts/Gameplay/CreatureCell.cs` (new: creature + spawner), `Scripts/UI/CreatureMaker.cs` (new)
- `CellEditor.cs` (creature mode), `CellStageGame.cs` (code, maker, deaths, meat drops), `PlayerCell.cs` (health, biting creatures), `Hud.cs` (health, hurt flash)

## Out of scope
- Creatures in later stages, per-zone creature lists, creature AI beyond the rules above.

## End-to-end check
- `SporkBuilder.CheckCreatures` (batch): a hunter bites the player and lowers health; a spiked player hurts the biter; the player swallows a small creature; a creature killed drops meat; sizes are 0.4/1/3; the editor's creature mode saves name and size. Plus a preview screenshot of creatures and the maker.
