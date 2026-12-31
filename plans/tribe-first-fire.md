# Tribe stage, piece 4: the first fire, the last visit, and saving

Fourth piece of the build order in `specs/tribal-stage.md`.

1. **`HilltopEnding`**: after the sunset scene night falls, lightning sets a tree beside the creature alight, it walks up and takes a burning branch, fade. The "comes next" card goes.
2. **Last visit**: the creature creator opens with the leftover DNA and found parts, the line *"One last change. Your whole tribe will look like this."* and the button **Light the fire!**, which goes on to the tribe stage.
3. **`StageHandoff.StoreTribe/TakeTribe`**: creature, DNA, island and pack.
4. **`FirstFire.cs`**: at night the chief brings the branch, the campfire flares up, four others and the pack come out of the dark, then dawn while the camera rises. Holding any key for a second skips it (the hilltop scene too). Nobody has a job yet: the first goal is to hand them out.
5. **Saving**: `TribeSave` in `SaveData`: time of day, goods, members, buildings, eggs, ideas, crossed-off pairs, what lies on the stone, pack. Save, Continue, the menu's words, and `AutoSave` as in the other stages.
6. A creature save with a full brain bar starts the hilltop scene when continued. The stage saves itself when the bar fills.
7. Test code `gotribe` in the creature stage goes to the hilltop scene.

The pack only strolls round the fire for now; helping comes with the wild creatures (piece 8). Thunder and fire sounds come with the sounds (piece 10).
`SporkRobot.cs` (left alone) still names the old card, so `HilltopEnding` keeps those two names, or the project wouldn't compile.

Checks: `CheckCreatureEnding` expects the new ending; new `CheckFirstFire` and `CheckTribeSave`.
