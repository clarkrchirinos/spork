# Better looking cell and fish stages

**Asked for:** "make the cell and fish stages look 10 times better."

**Kept as they are:** how both stages play, all sizes and hit areas, the user's drawings (seaweed, meat, bubble, snowflake, stone, shell), the four skin choices, the chiselled rocks, the purple beach, the round cave mouth, saved cells and fish. Nothing from any other game.

## Cell stage
- **Body:** a see-through jelly with a bright rim, a wall you can see, grains drifting inside, and wet highlights. The nucleus has its own depth. "Normal" shows its facets only softly; the polygon skins stay sharp.
- **Parts:** smooth, rounded models for every part. Eyes are glossy, look about and blink together; meat eaters frown.
- **Water:** real depth below the cell (soft light and shade at several distances), out-of-focus cells and strands drifting by, soft floating specks. Each zone keeps its own colours.
- **Bubbles** look like glass; the other drawings get a soft edge light.

## Fish stage
- **Fish:** smooth bodies with pale bellies, a second colour and pattern, scales and gills; ribbed fins; real jaws, lips and snouts; the same lively eyes. A fish and the land creature it becomes wear the same colours and pattern.
- **Water:** rippling light on the sand, rocks and fish; beams of sunlight; a bright moving surface overhead; specks and bubbles; a sky and foam at the beach.
- **Sea floor:** corals, sponges, anemones, starfish and waving sea grass, joined together so it stays fast. They never block the way.

## How
- Shaders: `Sea.hlsl` (light ripples), `CellJelly`, `SeaDeep`, `SeaDust`, `SeaRays`, `SeaSky`, `SeaSurface`, `SeaGround`, `SeaPlant`; additions to `SoftBlob`, `SporkSprite`, `CreatureSkin`.
- Code: `Cell/Sea.cs` (materials, specks, beams), `FishStage/SeaGarden.cs`, `PartFactory`, `FishPartFactory`, `FishBody`, `CellBody`, `CellShape`, `Decor`, `Bay`.

## Checks
- New `CheckSeaLook`: skins, eyes, light, garden clear of the cave and the start, and the speed of both stages.
- Then everything else, with pictures looked at.
