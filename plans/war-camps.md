# Enemies and camps on your island (war stage, piece 4)

The user, 2026-12-23: *"continue making the war stage."* From the spec: roam freely, fight in small camps, then the main town. Your island is the easy one: few enemies, slow, bad aim, and they run away early.

## What you get
- **Three camps** on your island, far from your village and from each other: two huts, a fire, low walls to hide behind, a flag, a workbench. They belong to the tribe you got on with worst; the gun lovers.
- **3, 4 and 5 enemies**, each with a gun strapped to its shoulder, in their tribe's clothes. One in each camp wears a crown and is stronger.
- **They see and hear:** a "?" above the head means one has noticed something and comes to look, a "!" means it has seen you. Ducking and the night make you harder to see; shots are heard, the sniper furthest.
- **They are fair:** they shout before they shoot, the first shot always misses, and at most three shoot at once. Low walls stop shots when you duck.
- **Beaten ones** tip over and are gone in a puff of dust. Hurt or alone, some run away for good.
- **Your health:** a small bar at the bottom left, only there when you are hurt. It comes back after 6 seconds without a hit. An orange arc shows where a shot came from. At nothing left you wake up at home, and camps you hadn't taken are full again. (The squad that carries you home is piece 5.)
- **Taking a camp:** when nobody is left, press E at the flag. Yours goes up, you find two gun parts, and its workbench is yours to use. Never during a fight.
- **A strip at the top** shows which way the camps and home are.
- **Gun parts have padlocks now:** 14 from the start, two more in each camp; the other eight come from later islands.
- **Saved:** the camps you have taken, and the parts.

## Building it
- `WarStage/Camps.cs`: finding the places, the models, flags, taking them, who may shoot.
- `WarStage/Soldier.cs`: an enemy: body, gun, seeing, hearing, walking, fighting, running, falling.
- `FirstPerson`: health. `Shooting`: soldiers can be hit; pellets count for each one they hit. `WarHud`: health, arcs, the strip.
- `WarSave`: `raiders`, `raiderColour`, `camps`. `WarStageGame`: stepping, waking up at home.

## Check
`CheckCamps`: on several islands three camps, apart, reachable on foot; seen from the front but not from behind or behind a hut; ducking and night help; shots heard as far as their gun is loud; shout first, first shot misses, never more than three at once; walls stop shots; health comes back; waking up at home; beaten, fleeing; taking a camp, parts, workbench; saved and Continue; a fight costs little time. Pictures 103a and on.

## Not in this piece
The town, peace, the squad, putting the gun away, the map. New sounds (picker page first); the shout is the growl already picked.
