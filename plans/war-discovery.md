# The war stage opens: the discovery of black powder (piece 1)

The user, 2026-12-23: *"a cutscene where the player's chief smashes rocks against grey powder, then zoom to outside the house where an explosion comes through the windows and entrance, then zooms back into the house (which is now coated in black as well as the chief) and the chief has a light bulb appears above his head. then it goes to the gun maker"*, and later: *"build the cutscene into the war stage"*.

## What you see (about 25 seconds; holding any key skips to the card)
| | Where | What |
|---|---|---|
| 1 | Inside the hut, evening | The chief bangs two rocks together over a heap of grey powder: twice, sparks, nothing. It tilts its head. Three hard bangs. The heap starts to glow and fizz, and the view pulls back to the door. |
| 2 | Outside | The village is quiet. Then fire and smoke burst out of the windows and the entrance, the roof hops, the flags flap, everybody jumps and turns round. The view goes in through the smoking door. |
| 3 | Inside again | Everything is black, the chief too; only its eyes show. It blinks, coughs a small puff, and a light bulb pops up above its head and lights the room. |
| 4 | Card | "Black powder!" The gun maker comes next (not built yet). **Main menu** and **Back to my village**. |

## How you get there
- **Tribe ending's card:** a third button, **Go to the war stage**, above Main menu and Keep playing.
- **After Keep playing, or in a save from after the ending** (the ending comes only once): **War stage** in the pause panel (Esc), and a line at the left that says so.
- **Test word** `spark` in the tribe stage: straight to the cutscene; nothing is saved. In the war stage, on the card, it plays again.

## Building it
- `Scenes/WarStage.unity`, made by `BuildWarStage` like the tribe stage's; sixth in the build order.
- `WarStage/WarStageGame.cs`: the island, the village as it stood, the evening light, saving. `WarStage/Discovery.cs`: the cutscene and its card. `WarStage/PowderHut.cs`: the hut from outside with windows (the home hut's own model, plus windows) and its inside (a set of its own, high above the island, where the camera has room), the rocks, the powder and the bulb.
- **Handing over:** `StageHandoff.StoreWar(SaveData, trial)`. The war stage gets the whole saved tribe game: creature, island, village, strangers.
- **Saving:** `SaveData.war` (`WarSave`: the chief's own looks, the tribe's color, whether the discovery has been seen). `SaveData.tribe` stays in it, so nothing of the village is lost: there is only one saved game, and the war stage is only a scene so far. Hence **Back to my village**. Saved when the stage opens (Continue starts the scene again) and at the card (Continue shows the card).
- **Holding the rocks:** in its arms; without arms in its front feet, rearing up a little; with only one pair of legs or none, one rock in its mouth, on another that lies in the powder.
- **Looking down while it rears up:** `CreatureBody.nod` bends its front half (skin, parts, clothes and all). Also for coughing and looking up at the bulb.
- **Black:** `_Soot` (0 to 1) in the skin's and `Craft`'s shaders, set per piece, so that some color still shows through. The eyeballs stay clean.
- **No sounds yet** (picker page first). It would need: rocks banging, fizzing, the explosion, a cough, the bulb's "ding".

## Check
`CheckDiscovery` and `CheckWarSaves` in `Editor/SporkBuilder.War.cs` (`CheckWar` runs both and the pictures): the order of the scenes and how long; rocks meet over the powder with arms, front feet or mouth; blast from every opening; everybody jumps and turns; everything black afterwards but the eyes; the bulb; skipping from each scene; the hand-over from the tribe's ending with the right chief, headdress, color, island and huts; saving and Continue, before and after the scene; back to the village; old saves. Pictures 100a and on.
Changed with it: the build has six scenes now (`CheckTribeOrders`), and `CheckLoading` times the war stage too.

## Not in this piece
The gun maker, walking about, shooting, the sailing story, sounds.
