# Fish stage

The second of Spork's stages: cell → **fish** → creature → tribe → war → space.

The cell has left the pool. It is now a small fish in a shallow bay near the shore. It finds a cave to call home, grows its brain by doing objectives, and at the end crawls up onto the beach.

## Decisions (from the interview)

| Question | Answer |
|---|---|
| View and movement | Full 3D swimming in open water. The camera sits behind the fish and follows it. |
| Controls | W forward, S slow/back, A/D sideways, mouse turns the fish and camera. Space up, Ctrl down. Hold Shift to sprint (uses stamina). Scroll wheel zooms. |
| Food | Diet comes from the mouth: plant mouth = herbivore (seaweed), meat mouth = carnivore (meat), both-mouth = omnivore (both). |
| Progress | A bar of **3 brain segments**. **Doing an objective fills one segment.** |
| Brain | Each filled segment: the brain grows and the next objective appears (friends joining was taken out at the user's request). (Spork's own design, not copied from any other game.) |
| Objectives | Start: **find a cave to call home**. After segment 1: **eat 15 food**. After segment 2: **defeat an intruder**. After segment 3: **go to the shore**. |
| Other fish | Small prey fish, same-size fish and big predators. The user designs them with a secret code. |
| Fighting | Carnivores and omnivores: left click bites, a sprint charges in. Herbivores: mostly run and hide; only sprinting and ink. |
| Intruder | A rival fish swims into your cave. Meat-eaters must bite it until it flees. Plant-eaters chase it off by sprinting into it or inking it. |
| Fish editor | A bendy spine of round sections (stretch it, make each section fatter or thinner), plus body shape buttons like the cell editor. |
| Parts | Mouths, fins and tails, eyes, plus the three carried over from the cell's defence parts (below). |
| DNA | Eating earns DNA. Every part is open from the start (no locks). |
| Editor access | At the start of the stage, then **only in your cave** (by mating there, see below). |
| Death | You wake up in your cave with full health and keep your progress (a quiet spot if you have no cave yet). |
| Start | Pressing **!** in the cell stage goes straight to the fish editor, with the cell's design turned into a fish. |
| End | Reaching the shore plays a short scene of the fish crawling onto the beach, then a "creature stage comes next" card. |
| World | One bay, a few minutes across: sandy seabed you can see, shells and stones set into it, bigger rocks, seaweed scattered around. One rock is a small cave. The shore is at one end. |
| Sound | New underwater effects and a few sea tunes, which the user picks on the sound picker page. |
| Also in | Mating and eggs, and the user's own drawings. |

## Player experience

### Start: from the cell stage
1. The cell stage's bar is full and the player presses **!**. The old placeholder card ("isn't built yet") is gone.
2. The screen fades and the **FishStage** scene loads.
3. The fish editor opens at once, with the cell turned into a fish:
   - the body colour and skin texture are kept;
   - each cell part becomes its fish part (table below), in about the same place round the body;
   - the leftover DNA carries over, plus a bonus of 40 to get started.
4. **Swim!** closes the editor. The fish starts in open water near the middle of the bay, with the first objective: *Find a cave to call home*.

### Swimming
- **Camera:** behind and a little above the fish. It never lets a rock or the cave wall hide the fish: inside the cave it comes in with you. The mouse turns the fish and the camera together. While swimming the mouse pointer is hidden and locked; `Esc` frees it (and opens the pause panel, as in the cell stage).
- **Keys:**
  - W forward, S slow down and back up;
  - A/D swim sideways;
  - Space up, Ctrl down;
  - hold Shift to sprint: faster, with a faster tail beat. It uses up the **stamina bar** (blue, next to health), which fills again slowly when you stop. If it runs out the fish is tired (grey bar) and can't sprint until the bar is a third full again;
  - scroll wheel zooms the camera in and out;
  - Q squirt ink (with an ink sack);
  - left click bite (meat mouths only).
- **Limits:** the fish stays under the water. The bay has soft edges: rocks and fog all round. It can't go through the seabed or rocks.
- **Eating:** swim into food with the right mouth. Herbivores eat seaweed. Carnivores eat meat (from fish they kill) and can swallow tiny prey whole. Omnivores eat both. Each bite heals a little and earns DNA.
- **Health:** a health meter under the bar, a red flash when hurt and slow healing.

### The bar and the brain
- At the top of the screen, a bar of **3 brain-shaped segments**, empty at the start.
- The current objective is written under it, with a small arrow at the edge of the screen pointing the way when there is a place to go.
- When an objective is done:
  1. its segment fills and glows;
  2. the brain grows (a small chime and a message, "Your brain grew!");
  3. the fish grows a little bigger (about 15% each time);
  4. (no friend joins any more: taken out at the user's request);
  5. the next objective appears.

  The friends look like your fish, follow you around and keep up. They bite what you bite if they have meat mouths. When you flee they flee with you.

### The objectives
1. **Find a cave to call home.** One rock in the bay is a small cave. A soft glow shows at its mouth, and the arrow points toward its general direction. Swimming inside it makes it your home: a message, "This cave is your home now", and the segment fills.
2. **Eat 15 food.** Any 15 bites of food your mouth can eat, counted on screen ("Food eaten: 6 / 15").
3. **Defeat an intruder.** A same-size rival fish swims into your cave, with an alert sound and a message. You have to get it out:
   - **meat-eaters and omnivores** bite it until it flees or dies;
   - **plant-eaters** sprint into it or ink it 3 times, and it flees.

   When it leaves the cave area, the segment fills.
4. **Go to the shore.** The arrow points to the beach. When the fish reaches the shallow water at the beach, the ending plays.

### The cave
- A small hollow rock with one opening, big enough for your fish and its friends.
- Inside the cave the player can press **E** to **call a mate**, as in the cell stage:
  1. a fish like yours swims in with hearts round its head;
  2. it lays an egg in the cave, and the camera zooms into the egg;
  3. the fish editor opens;
  4. closing the editor hatches your new fish from the egg.

  This is the only way to reach the editor after the start. A hint says so the first time the cave becomes home.
- When the fish dies it wakes up in the cave.

### Other fish
- **Small prey fish:** in little groups. They flee from meat-eaters. Carnivores swallow them whole, and they drop meat when bitten.
- **Same-size fish:** some graze and leave you alone, some bite back if you bite them, and meat-eaters among them hunt small fish.
- **Big predators:** a few roam the deeper half of the bay. They chase your fish when it comes close, and bite hard. Running, hiding in your cave (they can't fit) and ink are the ways out.
- Dead fish drop meat and come back after a while, away from you.
- **Secret fish maker:** typing `sporkfsh` while swimming opens it, like the cell stage's `sporkdv`. It has a list of fish (name, kind: Prey / Peer / Predator, Edit, Delete). Edit opens the fish editor in maker mode (DNA free). Fish are saved to `Resources/Fish.json`.
- **A starting set:** so the stage plays before the user makes their own, Claude ships one simple placeholder fish of each kind. The user can edit or delete them in the maker.

### The ending
- When the fish reaches the shore: the camera swings to the side, and the fish swims up into the shallows and pulls itself onto the sand with its fins (about 6 seconds).
- Then the fade, and a card: *"Your fish has crawled onto land. The creature stage comes next."* with a Main Menu button.

## Fish parts

Every part is open from the start. Cell parts carry over as shown.

| Fish part | Group | From cell part | Effect |
|---|---|---|---|
| Grazer lips | Mouth | Sieve mouth | Eats plants |
| Fang jaw | Mouth | Snapper jaw | Eats meat, strong bite |
| Snout mouth | Mouth | Siphon | Eats both, weaker bite |
| Tail fin | Fins | Flagellum | Top speed |
| Side fins | Fins | Cilia fringe | Turning, a little speed |
| Burst fin | Fins | Pulse jet | Faster, longer sprints (Shift) |
| Back fin | Fins | (new) | Steadier, tighter turns |
| Fin spines | Decoration | Barb spike | Looks only |
| Ink sack | Defence | Toxin gland | Q squirts a dark ink cloud. Chasers lose you for 4 s. Then it takes 8 s to refill. |
| Glow bulb | Decoration | Spark organ | Looks only (a softly glowing lure) |
| Blue eye / Brown eye | Eyes | Ocellus / Umber eye | See further. Without eyes the fish is blind (as in the cell stage). |
| Stalk eye | Eyes | Stalk eye | Only in the secret maker |

Parts are low-poly meshes made in code, in the same look as the cell parts. They snap onto the body surface anywhere along the spine, with mirror symmetry.

## Fish editor
- Uses the same look and layout as the cell editor: the part list with DNA costs on the left, a body colour, skin texture buttons and **Swim!**
- **Body:**
  - the fish's spine is a row of round sections from head to tail (starting with 5);
  - drag the head or tail end to make the spine longer or shorter, which adds or removes sections (3 to 9);
  - drag a section's edge up or down to make it fatter or thinner;
  - the body shape buttons (Normal, Eel, Round, Flat) set the sections in one go as a starting point.
- **Parts:** drag a part from the list onto the body; it sticks where you point, with its mirror twin on the other side. Scroll to resize it, right-click or drag it off to remove it.
- **Camera:** the fish turns on a stand. Drag empty space to spin it.

## Art

- **Made in code:** the fish, its parts, the water, the light shafts, the ink, the bubbles and the glows.
- **Drawn by the user:** they draw rough versions of these pictures, and Claude refines each one into a clean copy. The user's roughs are never overwritten. Until a picture is drawn, a placeholder made in code is used, so everything runs from the start.

| Picture | Rough (the user draws) | Refined (Claude makes) | Used for |
|---|---|---|---|
| Seabed sand | `Art/Fish/SandRough.png` | `Art/Fish/Sand.png` | Seabed texture (tiled) |
| Big rock | `Art/Fish/RockRough.png` | `Art/Fish/Rock.png` | Texture on the low-poly rocks |
| Cave | `Art/Fish/CaveRough.png` | `Art/Fish/Cave.png` | Texture on the cave rock |
| Shells and stones on the seabed | the cell stage's `Stone.png` and `Shell.png` | — | Laid flat into the sand |
| Seaweed | the cell stage's `Seaweed.png` | — | Standing upright, swaying |
| Meat | the cell stage's `Meat.png` | — | Food from dead fish |

## Sound

- **Effects**, made in code like `CellSounds`:
  - swim swish and bite;
  - ink squirt and dash whoosh;
  - brain-grows chime;
  - cave "home" chime;
  - intruder alert;
  - hurt;
  - the splash and crawl on the beach.

  The user picks among a few options for each on the sound picker page.
- **Music:** about 3 calm sea tunes for swimming, through the music volume. The user picks one on the sound picker page. The creature creator music ("Curious") plays in the fish editor too.

## Files (`Assets/Spork`)

### New scripts in `Scripts/Fish/` (the fish itself, shared by the player, friends, other fish and the editor)
- `FishDesign.cs`:
  - the spine sections (radius and height of each), colour, skin and parts;
  - `FishDesign.FromCell(CellDesign)`;
  - `FishPartCatalog` and `FishStats.From(design)`.
- `FishBody.cs`: builds the body mesh by lofting round rings along the spine, places the parts on its surface, and animates the swimming wave from head to tail.
- `FishPartFactory.cs`: the meshes for the fish parts.
- `FishLibrary.cs`: the user's fish for the maker, saved as JSON (like `CreatureLibrary`).

### New scripts in `Scripts/FishStage/` (running the stage)
- `FishStageGame.cs`:
  - the stage's runner: modes (Editing, Swimming, Transition, Ending), DNA, brain level, objectives, deaths, codes;
  - `Begin(handoff)`;
  - `Step(dt)` for the batch checks.
- `FishPlayer.cs`: controls, health, eating, bite, dash, ink.
- `FishCamera.cs`: the follow camera behind the fish, and mouse look.
- `Bay.cs`: builds the seabed (sloping up to the shore), rocks, the cave, embedded shells and stones, seaweed beds, the water surface, fog and light shafts; also keeps fish out of rocks and the seabed.
- `Objectives.cs`: the 4 objectives in order, with `Current`, `Progress` and `Complete()`, and what fills each segment.
- `FishCreatures.cs`: the other fish (prey, peer, predator), friends and the intruder: AI, spawner and respawns.
- `FishFood.cs`: seaweed and meat in 3D.
- `Ink.cs`: the ink cloud, and chasers losing track inside it.
- `FishMating.cs`: mate, egg and hatching in the cave.
- `ShoreCrawl.cs`: the ending scene and the "comes next" card.
- `FishSounds.cs`: effects and music made in code.

### New scripts in `Scripts/UI/`
- `FishHud.cs`: the brain-segment bar, the objective line and arrow, health, DNA, toasts and the fade.
- `FishEditor.cs`: the spine and parts editor.
- `FishMaker.cs`: the secret fish maker.

### Shared
`Scripts/Gameplay/StageHandoff.cs` (static). It carries the cell design and DNA from the cell stage into the fish stage. If the fish stage is played on its own, it falls back to a starter fish.

### Changed
- `CellStageGame.Advance`: saves the hand-off and loads `FishStage` (no more placeholder card).
- `Hud`: the placeholder card is removed.
- `PausePanel`: works in both stages.
- `CreatorMusic`: also plays in the fish editor.

### Scenes and builder
- `Scenes/FishStage.unity`, built by `SporkBuilder.BuildFishStage()`, which `BuildAll` also runs. It goes third in the build settings, after MainMenu and CellStage.
- `Editor/SporkBuilder.Fish.cs` holds the builder and the new checks, plus a `Spork > Refine Fish Art` menu that makes the refined pictures from the roughs.

## Later, as their own tasks (not in this build)

The user asked for these too. They are each big enough to be their own piece of work, so they come after the fish stage:

- **Saving the game** and a working Continue, for both stages.
- **The creature stage** on land. For now the fish stage ends on the "comes next" card.

## End-to-end check

New batch checks in `SporkBuilder.Fish.cs`, added to `CheckEverything` beside all the old ones:

- **`CheckFishDesign`:**
  - every cell part turns into the right fish part;
  - colour and skin carry over;
  - a cell with a sieve becomes a herbivore fish, with a jaw a carnivore, with a siphon an omnivore;
  - the spine stays within 3 to 9 sections;
  - the fish saves and loads (clone through JSON);
  - stats: tail fin adds speed, burst fin gives dash, ink sack gives ink, decoration parts add nothing.
- **`CheckFishHandoff`:**
  - with a full bar, `Advance` stores the cell design and DNA;
  - the fish stage begins in the fish editor with that fish and the DNA plus 40;
  - Swim! puts it in the water with the objective "Find a cave to call home".
- **`CheckFishSwimming`:**
  - stepping with forward held moves the fish forward, and turning the mouse turns it;
  - Space and Ctrl move it up and down;
  - it never goes below the seabed, into a rock or above the water;
  - the camera stays behind it;
  - a herbivore eats seaweed but not meat, a carnivore the reverse, an omnivore both;
  - eating heals and gives DNA.
- **`CheckFishObjectives`:**
  - entering the cave fills segment 1, grows the brain and the fish, and adds a friend;
  - 15 food fills segment 2;
  - the intruder spawns in the cave; biting it (carnivore) or inking or dashing it 3 times (herbivore) makes it leave, which fills segment 3;
  - then "go to the shore" appears, and reaching the shore starts the ending, which ends on the card;
  - E only calls a mate inside the home cave;
  - dying wakes the fish in the cave.
- **`CheckFishCreatures`:**
  - prey flee a carnivore; a predator chases and bites the player;
  - ink makes the predator lose track;
  - predators can't enter the cave;
  - a dead fish drops meat; friends follow;
  - the maker saves name and kind.
- **`CheckSounds`:** extended so every fish sound and tune has real sound in it and follows the volumes.
- **Previews in `Logs/previews`:**
  - `40-fish-editor.png` and `41-fish-swimming.png`;
  - `42-fish-cave.png` and `43-fish-brain-bar.png`;
  - `44-fish-predator.png` and `45-fish-ink.png`;
  - `46-fish-shore.png` and `47-fish-ending.png`.
- **By hand (the user):** play from the main menu in Unity:
  - in the cell stage, type `lvlup` until the bar is full, then press **!**;
  - design the fish and press Swim!;
  - find the cave, eat 15, see off the intruder, mate in the cave;
  - swim to the shore and watch the crawl.

## Look
- **Fish:** rounded bodies with scales, a pale belly, patterns and gills; ribbed fins, full lips, toothy jaws; glossy eyes that blink together. Meat eaters frown. Chunky and Blocky skins stay faceted. The skin is the creature one (`Shaders/CreatureSkin.shader`) with scales on (`FishSkins.cs`).
- **Sea:** rippling sunlight on everything, light beams, specks and bubbles, coral reefs and sea grass (`SeaGarden.cs`, only to look at, kept clear of the cave and the start). Above the surface: clear air, sky, clouds and foam along the beach (`SeaView.cs`).
- The drawings (seaweed, meat, shells) are the user's and stay as they are.
- **`CheckSeaLook`:** all looks load, plants keep out of the way, the air clears above the water, and both stages are quick to draw.

## Build order (small pieces, checked one at a time)
1. Fish design and body mesh, and the cell → fish conversion (check + editor preview picture).
2. The bay world and the swimming controls and camera (preview pictures). The user can try swimming.
3. Food, health, DNA and the HUD with the brain bar.
4. The cave and the objectives. The user tries them.
5. Other fish, friends, the intruder and ink. The fish maker.
6. Mating in the cave and the editor loop.
7. The hand-off from the cell stage, and the shore ending.
8. Sounds and music on the sound picker page. The user picks.
9. The user's drawings: blank roughs to draw on, then refining.
10. The whole run, by hand, by the user.
