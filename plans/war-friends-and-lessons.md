# War stage: lessons, friends, a ball for a fist, fires with wood

Asked for by the user (2026-12-23).

- **Lessons** (`UI/WarLessons.cs`): one card at the top left after the sailing story: walk, shoot a target (an arrow points at it), reload, punch, gun away, sea map, ready. It goes on by itself, waits during a fight, Enter skips it. Saved in `WarSave.lesson` (0: none or done), so older saves don't get it by themselves. Pause menu: "Show me how to play".
- **Friends** (`WarStage/TownFriends.cs`): the big guns' tribe and the best one stand by each other, as in the story. 7 seconds into a fight at one's town, three of the other run in from the edge, out of your sight. Not when their own town is yours or your friend. When the town gives up they run away, so they never keep you from the flag.
- **Punch**: a plain ball in the chief's colour, straight ahead from right below your eyes, the same every time.
- **Story fires**: every beach fire has logs and a ring of stones (`Camps.FirePit`), the rafts have torches on canes that stand on the deck.

Checks: `CheckFriends`, `CheckWarLessons`, `CheckPunch`, `CheckStory`. Pictures: `RenderFriendsPreviews` (113), `RenderLessonsPreviews` (114), `RenderPunchPreviews` (108), `RenderStoryPreviews` (109).
