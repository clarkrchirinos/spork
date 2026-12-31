# Tribes that are versions of you, a better story, a better punch, and a view of the camp turning yours

The user, 2026-12-23: *"make the cutscene look a lot better. make the other tribes versions of the player in order to match the lore behind why the war started. make the punch look better. when the player captures a camp have the camera zoom out and show the camp changing colors."*

1. **Kin** (`Kin.cs`): every tribe of the war is your chief's creature after years apart. Same parts in the same places; another build, colour and pattern, and one or two parts of its own. They keep their names, huts and colours. Old saves get it once (`WarSave.kin`).
2. **The story** (`SailingStory.cs`, about 55 s): on real beaches of your island with full-size creatures. Farewell at dawn; rafts at sea; the map; one after the other they change into the four tribes; your gun is sent out; two love it, two don't; the fleet at sunset.
3. **The punch** (`Punch.cs`, `Fist.cs`): a clenched, wrapped fist; straight, from the side, from below in turn; the view goes along; a flash, and stars round their head.
4. **The camp** (`CampView.cs`): the view flies up from your eyes, the colour runs over the camp, and back (6.5 s; E, Space or a click goes on).

Checks: `CheckKin`, `CheckStory`, `CheckPunch` (with the camp's view). Pictures 108, 109, 110.
