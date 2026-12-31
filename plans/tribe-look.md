# Making the whole tribe stage look better

What was wrong, from the pictures: everything built looks like flat plastic with hard facets; villages stand on the same bare
purple as the field; at night only one fire gives light; the dark blue boxes on the screen don't look like a tribe's.

1. **Materials** (`Shaders/Craft.shader`, `Scripts/TribeStage/Craft.cs`): every piece of a tribe is drawn as what it is made of:
   wood with grain along the log, strands of reed, woven cloth and hide, mottled stone. Darker by the ground, light on the edges.
   Round things look round: corners flatter than about 60 degrees are smoothed. `Village.Piece` picks the material by name.
2. **Worn earth** (`LandLook.Wear`): a small picture of where feet have worn the grass away: round the fire, the huts, and
   paths between them. The ground and the grass shaders both read it.
3. **Land**: patches of slightly different purple (blue, orange), flowers in the grass, better rocks.
4. **Village life**: a torch on each side of every hut's door, mats round the fire (one for each member) in the tribe's colour.
5. **Night**: up to twelve small warm lights (torches, doors, fires far away) that light the ground, grass, huts and creatures.
6. **Screen**: carved wood panels and buttons with warm colours, in the tribe stage only (`UiKit.tribe`).

Not in it: new sounds, other stages' screens. No totems, nothing from another game or a real people's costume.

Checks: `CheckTribeLook` (new), `CheckTribeA`, `CheckTribeB` side by side, then creature, cell/fish and creator groups; pictures
before and after; `CheckTribeSpeed` must stay as fast as it was.
