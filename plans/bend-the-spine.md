# Drag the spine into any shape, and three colours of grass

What the user asked for: click and hold the spine in the creature creator and drag that part around, to make weird shapes. And grass that is purple in the plains, a slight blue in the forest and a slight orange in the hills.

- **Data:** each `SpineSection` keeps `rise` (up or down) and gets `shift` (forward or back), so it can sit anywhere in the creature's middle plane. Old saves have shift 0 and keep their shape.
- **Skin (`FishBody`, land creatures only):** the body is made straight as before, then every point is moved onto the curve through the sections, with each ring square to the curve. Parts, legs and dots go through the same `Bend`; `Straighten` goes the other way, for finding where the cursor is on the skin.
- **Dragging (`CreatureDesign.DragSection`):** the grabbed section goes with the cursor, the rest follow like a rope: neighbours stay 0.7 to 1.3 gaps apart and can't fold sharper than the body is thick. Nothing goes under the floor. The feet stay on the ground.
- **Creator:** hold the body anywhere to grab the nearest section; scroll there to make it thicker. Raising the whole body moves to an arrow above the back.
- **Grass:** colours in `Island` only. The creator's meadow and the fish stage's beach stay purple.
- **Checks:** old shapes keep their shape, dragging each way, parts on the skin, feet down, undo, saving; grass colours. Pictures of weird shapes.
