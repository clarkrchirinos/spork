# The gun maker (war stage, piece 3)

The user, 2026-12-23: *"just remember that the player will be making their own gun. continue making the war stage."* From the spec: *"Like building a vehicle out of parts, but with gun parts"*, four types, one carried at a time.

## What you get
- **After the discovery** the main button is **Make your gun**. The stand-in gun is gone: what you carry outside is always the gun you made.
- **The maker:** a workbench in the creators' meadow, with your gun floating above it. At the top the four types; at the left the parts by kind, and paint; at the right what the gun is good at; at the bottom one line of help.
- **Building:** drag a part onto the gun, or click it. Drag a part on the gun to slide it along (up and down turns powder and charms), scroll over it to change its size, drag it away to take it off. Drag the background to turn the gun. Undo, and Surprise me.
- **You can't leave** without a barrel, a grip and something that holds the powder; the help line says what is missing.
- **28 parts:** four each of barrels, grips, powder, stocks, sights, muzzles and charms. Every one but the charms makes something better and something worse; a bigger one does more of both. 14 are there from the start, the others have a padlock. **Until there are camps to find them in, all are open** (`GunParts.AllOpen`).
- **Outside:** a workbench near the start. Press E there to change your gun. The guns shoot by their own numbers: the submachine gun while the button is held, the shotgun nine pellets, the sniper with a close view. The damage shows by the cross when you hit.
- **Saved:** all four guns, and which one you carry. Continue goes outside if there is a finished gun, else to the maker.

## Building it
- `WarStage/GunDesign.cs`: `GunType`, `GunSlot`, `GunNumbers`, `GunPart`, `GunDesign`, `GunParts` (the list).
- `WarStage/GunBody.cs`: the model, with the places for hands, eye and muzzle; the workbench.
- `UI/GunMaker.cs`: the screen.
- `GunHands`, `Shooting`, `FirstPerson`, `WarHud`: use the carried gun.
- `WarSave`: `guns`, `carried`, `gunParts`. `WarStageGame`: opening and leaving the maker, the workbench outside.

## Check
`CheckGunMaker`: from the card to the maker; each of the four types built, carried and shot; a gun without a needed part can't leave; every part has a good and a bad side; sliding, turning, resizing, taking off, undo, paint; padlocks; saved and loaded; Continue; the workbench outside; hands of every chief on every type. `CheckFirstPerson` goes on with a finished pistol. Pictures 102a and on.

## Not in this piece
Finding parts, giving guns to a squad, gun sounds (picker page first), noise that enemies hear.
