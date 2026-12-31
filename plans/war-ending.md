# The end of the war stage (piece 7)

The families that sailed away in the story of how the war began come home again.

- **When:** all four towns are settled (beaten or friends), and you are on your own island with nobody fighting, talking or
  sailing. A line at the left says boats are coming; 7 seconds later it begins. If the last town falls on another island, the
  news says to sail home. It comes once (`WarSave.ended`), saved when the card shows, so leaving half way shows it again.
- **What (33 seconds, hold any key to skip to the card):** four rafts sail in and everybody waves; each tribe on its own
  beach, where the two that love guns lay them down, the beaten ones fly your flag and the friends jump for joy; at night all
  sixteen dance round one fire; then boats go to and fro between the four islands.
- **Card at the left:** "The war is over", how the towns were settled, "The space stage comes next.", "Keep playing" (back
  where you stood) and "Main menu".
- **Sound:** cheer and flag from the picked war sounds, and "Dancing embers", the song of the fire dance. Nothing new.
- **To look at it:** type `reunion` while walking about at home. Nothing is saved then.

Files: `WarStage/Homecoming.cs` (the other half of `SailingStory`, which has the beaches, figures and map),
`WarStageGame.WaitForEnd / TellEnd / Ended`, `Editor/SporkBuilder.WarHomecoming.cs`.

Checks: `CheckHomecoming` (two, one and no friends on three islands, skipping, saving, only once, not too early, not abroad);
pictures 112a to 112k from `RenderHomecomingPreviews`.
