# Tribe stage, piece 3: the thinking stone

Third piece of the build order in `specs/tribal-stage.md`: the thinking stone, all 21 pairs, and the ideas that need nothing later.

1. **`Ideas.cs`**: the six things, the table of 15 pairs, what each does, a hint for each and a joke for each silly pair; `ThinkingStone`: the stone by the fire, what lies on it, who tinkers (20 s), what was found and what was crossed off.
2. **Who tinkers**: the nearest free member. One without a job (the chief counts) goes before one at work. Sent away, somebody else goes on where it stopped.
3. **`UI/IdeasPage.cs`**: opened by clicking the stone, the Ideas button (top right) or I. Click or drag two things onto the stone. 15 dark shapes that light up when found; pointing at one gives its hint. The game stands still while it is open.
4. **`UI/Pictures.cs`**: small pictures of things and ideas, drawn in code.
5. **Ideas that work now**: Cooking, Baskets, Fishing, Garden, Spears (fewer blows), Slings (from 8 m), Face paint, Fire dance (dancing; the healing comes with fighting), Paths, Bridge.
6. **Ideas that can be found now but wait for later pieces**: Shields, Wall, Drums, Gifts, Rafts. The page says so.
7. Garden and bridge are buildings that only show up once their idea is found. A bridge always goes straight over the middle of the lake; the pointer turns it.

Checks: `CheckIdeas` (all 21 pairs both ways round, costs, who tinkers, crossing off, the page's real buttons, each idea really doing its thing, a bridge on ten islands), and `CheckVillage` still as strict.
Not in this piece: saving, sounds, strangers, fighting.

## Decided while building
- The chief tinkers if it has nothing to do: it has no job, so it counts as free.
- Fruit and meat are both food in the stores, so both cost food.
- A garden holds 12 food and grows one every 12 seconds; two gardens at most. Gatherers pick there first.
- One tree doesn't fill a basket, so a gatherer goes on to the next one until it is full.
- With slings the hunter still walks over to fetch the meat, so it can be seen.
- The five ideas that wait can already be found, and the ideas page says they have no use yet.
