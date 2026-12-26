# Cell stage

The first of Spork's stages: cell → fish → creature → tribe → war → modern war → space.

## Player experience

- The player is a single cell swimming in a shallow tide pool, seen through an angled 3D camera that follows it.
- **Movement:** WASD (camera-relative), or click / hold left mouse to swim toward the cursor. Scroll zooms.
- **Food:** seaweed (plant) and meat chunks, drawn by the designer. Seaweed sways in the water. The cell's mouth decides what it can eat: filter = plants, jaw = meat, siphon = both.
- **Progress bar** sits at the **top** of the screen. Eating fills it and earns DNA.
- **Cell editor** (button at top-left, or `E`): place parts on the cell, with mirror symmetry, move, scale (scroll), delete (right-click / drag off), undo/redo, body colour, DNA budget.
- **Advance button is `!`**: it appears when the progress bar is full and takes the player to the next stage (fish stage is not built yet, so it shows a placeholder).

## Cell parts (our own refined set)

| Part | Group | Effect |
|---|---|---|
| Sieve mouth | Mouth | Eats plants |
| Snapper jaw | Mouth | Eats meat, bite damage |
| Siphon | Mouth | Eats both, weaker bite |
| Flagellum | Movement | Top speed |
| Cilia fringe | Movement | Turning and a little speed |
| Pulse jet | Movement | Burst dash (Space) |
| Barb spike | Defence | Ramming damage |
| Toxin gland | Defence | Leaves a toxic trail |
| Spark organ | Defence | Shocks nearby cells |
| Ocellus eye | Sense | Wider view (camera pulls back) |

Cells are clear jelly with a nucleus and little organs drifting inside; parts are smooth models made in code (`PartFactory.cs`). The water has depth: soft clouds, rippling light, drifting specks and out-of-focus shapes far below.

## Files (`Assets/Spork`)

- `Art/Food/` — designer's food drawings.
- `Shaders/SporkSprite.shader` — shaded, optionally wavy, billboard sprite shader (URP).
- `Scripts/Cell/` — parts catalog, cell design data, mesh builder, stats.
- `Scripts/Gameplay/` — cell controller, camera, food, spawner, progress.
- `Scripts/UI/` — HUD (top progress bar, `!`), cell editor.
- `Editor/SporkBuilder.cs` — generates materials, volume profile and `Scenes/CellStage.unity`; also renders preview screenshots.

## Out of scope for now

- Threats and other cells (the designer will provide them; the editor is what they'll use).
- Fish stage and later stages; saving/loading games; audio.

## End-to-end check

1. Batchmode compile has 0 errors.
2. `SporkBuilder.BuildAll` creates the scene.
3. `SporkBuilder.RenderPreviews` saves screenshots of the game view and the editor, showing the top progress bar, food, and the cell.
4. In the Unity editor: Play `CellStage`, swim with WASD and mouse, eat food, open the editor, add parts, fill the bar, press `!`.
