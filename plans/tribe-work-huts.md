# Tribe stage: fish, three work huts, a build menu, eggs without beds

The user asked for this on 2026-12-22. Where it differs from `specs/tribal-stage.md`, this file counts.

## Decided
- **Fish** is a good of its own (the third food). A new job, **fisher**, stands on the beach and catches it in the sea. Gatherers don't fish any more.
- **Three work huts**, one of each: gathering (baskets, garden), hunting (spears, slings, cooking), fishing (fishing). `Ideas.HutOf` says which idea goes where.
- A hut can be built once one of its ideas is found. **An idea that belongs in a hut starts to work when its hut stands**, and its thing can be seen at the hut. That is what each hut is for; the fishing hut also brings the fisher job. Gardens need the gathering hut.
- Kept our own (the spec says no shop-like row of tool huts): one hut for each kind of work, filled by the ideas from the thinking stone. Nothing is bought in them.
- Looks: a huge basket under a leaf roof with a fruit on top; a hide tent with horns; planks on legs under an upturned boat.
- **Eggs** cost 10 food and need no bed. So that huts still matter, an egg hatches twice as fast with a free bed. At most 20 members, as before.
- **Build menu:** one Build button (or B) opens cards in three columns, with a picture, what it does, what it costs (red: not enough) and what is locked.
- Older saves: whoever already has ideas for a hut gets that hut for free, so nothing stops working.
- The test word for a raid is now `grunt` (`trouble` has a B in it).

## Files
`Worksites`, `Village*`, `Member*`, `JobWear`, `Ideas`, `Buildings`, `TribeSave` (version 2), `Strangers*`, `TribeStageGame`, `TribeHud`, `IdeasPage`, `Pictures`; new `TribeStage/WorkHuts.cs`, `UI/BuildMenu.cs`, `Editor/SporkBuilder.WorkHuts.cs` (`CheckWorkHuts`, pictures 91).

## Added on 2026-12-22: sheds
- The user's new drawing (`Art/Tribe/HutShedRough.png`): a plank shed leans on the side of the hut. All goods lie under the first hut's shed (`Village.StoreAt`), by the fire only until there is a hut. What is over 50 lies in the store.
- Each of the four strangers' huts has a shed built like the hut itself, with some goods under it.
- A hut and its shed share one round piece of ground (radius 3.1; strangers 2.9), so nothing else had to change to walk round them.
- The fishing hut has a steep board roof and a carved fish instead of the boat.
- Checks: `CheckSheds`, pictures 92.
