# All tribes look better

Asked by the user on 2026-12-23 ("make all the tribes look better").

- **Clothes (`TribeDress.cs`):** every member of a tribe wears its tribe's colour, in the way of its tribe (which goes by the kind of hut): yours a scalloped cape with golden spirals, dome a collar of leaves with a flower, tent a jagged cape with horn teeth, long house a thick blanket with stone studs, stilt house a long scarf with shells. Not the wild ones, nor the pack; not in the first cutscene. Whoever joins another tribe wears its clothes.
- **Chiefs (`Headdress.cs`):** a crown for each kind of tribe: yours as it was, with rounder fronds; blossoms and leaves; a ring of horns; standing stones; coral and pearls.
- **Villages (`VillageTrim.cs`):** a landmark behind the first hut, a small thing beside each of the strangers' huts, and strings of flags and lanterns from hut to hut (never across the fire). The lanterns glow at night. All within the ground the huts take up already, so nobody's way changes.
- **Huts:** bent wood and horns are round (`StrangerHuts.Bent`); the shapes from the user's drawings stay.
- **Face paint** moves to the back half of the body, where clothes don't hide it.
- Checks: `CheckTribeDress`, and `CheckTribeColours`, `CheckTribeLook`, `CheckTribeSpeed` as before. Pictures 85, 86, 96.
