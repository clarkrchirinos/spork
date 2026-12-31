# Walking in first person (war stage, piece 2)

The user, 2026-12-23: *"Walking in first person"* (as the next step after the discovery). From the spec: on your own island, with a stand-in gun and a few targets. Then the user tries it.

## What you get
- **Going outside:** the card after the discovery has a new main button, **Go outside**. It is the next morning, and you stand before the hut, looking at the targets. Main menu and Back to my village stay. Once the discovery was seen, Continue starts outside at once.
- **You are the chief:** the view is from its own eye height, with its own speed, jump and wings.
- **Keys:** W A S D walk, Shift run, C (held) duck, Space jump, mouse look, left click shoot, right click (held) aim, R reload, Esc pause.
- **The gun:** a stand-in with the pistol's numbers (22 damage, 8 shots): wood, iron, a glowing stone, bands in the tribe's color. Held in the chief's own arms; without arms in its front feet; with neither it is strapped to the shoulder.
- **Targets:** five straw discs from near to far, one more that slides from side to side, and three jars. Discs tip over and get up again; jars burst and come back.
- **On the screen:** a small cross in the middle, shots left at the bottom right, and at the left the keys not used yet (each goes away once used) and how many different targets were hit.
- **Your village** stands about and looks at you. Shots don't hurt them; they jump.

## Building it (`Scripts/WarStage/`)
- `FirstPerson.cs`: keys, walking, the camera. Uses `Island.Move`, and `WayFinder` for walls and bridges; slides along what it can't pass.
- `GunHands.cs`: the gun's model and the chief's limbs on it: a second `CreatureBody` of which only those limbs are drawn.
- `Shooting.cs`: `IHittable`, where a shot goes (ground, trunks, huts, walls), spread, reloading, flash and smoke.
- `Targets.cs`: placing them where they can be seen from the start; tipping, sliding, bursting.
- `UI/WarHud.cs`.
- `WarStageGame`: outside or in the discovery; pausing; the day goes on.
- Sounds: the steps and the jump picked for the creature stage. **No gun sounds yet** (picker page first): shot, reload, hitting straw, a jar breaking, an empty click.

## Check
`CheckFirstPerson`: from the card and from Continue; walking, running, ducking, jumping; not through trunks, huts, the village wall or into deep water, but over bridges; all chiefs hold the gun; shots, spread, reloading; every target can be seen, hit and comes back; trunks and walls stop shots; pausing; other islands. Pictures 101a and on.

## Not in this piece
The gun maker and the other three guns, enemies, health, putting the gun away, saving where you stand.
