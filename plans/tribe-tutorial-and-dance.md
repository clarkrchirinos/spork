# Tutorial, fire dance, bigger map, no mats

- **Mats**: gone from round the fire (everybody still has their own place there).
- **Map**: a little wider (208). A click on a village's sign glides there and comes close; the sign grows and says its name under the pointer.
- **Fire dance** (`TribeStage/FireParty.cs`): click the fire. Everybody who is fit stops work, makes one ring round it and dances in step: groove, circle left, groove and spin, circle right. 32 s, or until the fire is clicked again, a raid or a feast. Whoever you send somewhere leaves the ring. Not saved.
- **Song**: three original ones wait on the sound picker page ("Tribe stage" tab). Nothing is wired in until the user picks. (The Rick Astley song is somebody else's, so it can't be in the game.)
- **Tutorial** (`UI/Tutorial.cs`): starts after the first fire. One card at the top right (where "what to do next" is otherwise), one thing to do at a time, a picture, and an arrow at what to click. It moves on by itself when that was done: look round, pick somebody, send them, give everybody a job, build a hut, lay an egg, click the fire, use the map. Skip ends it; "Show me how to play" in the list of keys (H) starts it again. No strangers set sail meanwhile (for 10 minutes at most). Kept in the save (`TribeSave.lesson`).
- **Checks**: `CheckFireParty`, `CheckTutorial` (every step done for real), `CheckTribeMap`.
