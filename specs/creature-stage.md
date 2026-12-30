# Creature stage

The third of Spork's stages: cell → fish → **creature** → tribe → war → space.

The fish has crawled out of the sea onto a big island. It grows legs and becomes a land creature. It walks, jumps and glides around the island, eats fruit or hunts, makes friends with other species or beats them, finds new parts in bone piles, and grows its brain until it is ready for the tribe stage.

## Decisions (from the interview)

| Question | Answer |
|---|---|
| View and movement | Camera behind the creature, like the fish. W/A/S/D walks and the mouse turns. **Also** click-to-walk: press Tab to show the pointer, then click the ground to walk there (or click a creature to walk up to it). |
| Extra moves | **Space** jump. **Shift** sprint (stamina bar, like the fish). **Wings:** hold Space in the air to glide. |
| Goal | A **brain bar of 8 segments** that fills with **XP**. XP comes from the things you do (below). Under the bar stands **one goal at a time** (what, how far along, and how far away and which way, in words), with a golden marker over the place; no arrow. |
| XP from | Befriending a whole species, beating a whole species, each single creature befriended or beaten, eating, and finding new places. |
| Food | **Fruit trees and hunting.** Plant-eaters shake fruit off trees and eat it. Meat-eaters must hunt: no meat lies around, only what drops from creatures you beat. Omnivores do both. The mouth decides, as in the fish stage. |
| Making friends | **Social moves:** Sing, Dance and Pose. The other creature does a move and you **copy it** in time. Fill its friendship bar to make it a friend. |
| Beating | **Fight them:** bite, claw, horn-charge and tail-club them until they are beaten. |
| Pack | Befriended creatures can **join you, up to 3**. They follow you and help in fights. |
| Nests | Your **home nest is ready at the beach** where the fish crawled out. **Every other species has its own nest** too, where you go to befriend or fight them. |
| Mating | Like the fish cave: **E at your nest** calls a mate → egg → creature editor → hatch. This is the only way into the editor after the start. |
| World | **One big island**, a few minutes to walk across, with **mixed colours**: purple grass in the plains by the beach, slightly blue grass in the forest, slightly orange grass in the hills. |
| Species | **20 species**, designed by the user in a secret maker, plus **a couple of giants**. |
| Giants | Huge and very strong. They **can't be befriended**, but they **can be fought** (very hard, best with your pack) for huge XP. |
| Creature editor | **Keeps the fish's body** (the bendy spine, colour and skin); fins become legs. **Bendy legs:** drag a leg on, then pull its hip, knee and foot to shape it. |
| Parts | Mouths, eyes, legs, attack parts, social parts and wings. **Only a mouth is required**; everything else is a choice. |
| Getting parts | Parts are **locked until found**. Befriending a species gives a random part; so does beating one. **Bone piles** around the island can be dug through for parts. A found part still costs **DNA** to place. |
| DNA | Earned by eating and by befriending or beating creatures. |
| Start | The fish's mouth and eyes carry over, its fins become a pair of plain legs, **plus a few free extras** to try: a claw, a crest, small wings, green eyes and arms. |
| Death | You wake at your nest with full health and **lose some DNA** (a tenth). |
| End | When the bar is full: a short scene, then a card *"The tribe stage comes next."* with a Main Menu button. |
| Sound | New land effects and land music as options on the sound picker page. The user picks. |

## Player experience

### Start: from the fish stage
1. The fish crawls onto the beach (the existing shore scene). The screen fades and the creature creator opens straight away (no card, no buttons).
2. **Go on** fades out and loads the **CreatureStage** scene.
3. The creature editor opens at once, with the fish turned into a land creature:
   - the spine sections, colour and skin are kept;
   - each fish part becomes its land part (table below), in about the same place;
   - the fins become a pair of plain starter legs (two pairs if the fish had side fins and a tail fin);
   - the free extras (claw, crest, small wings) are unlocked, ready in the list;
   - the leftover DNA carries over, plus 30 to get started.
4. **Walk!** closes the editor. The creature stands at its nest on the beach, with a hint: *"Explore the island. Make friends or fight to grow your brain."*

### Walking
- **Camera:** behind and a little above the creature, as in the fish stage. It never lets a tree or a rock hide the creature. Scroll wheel zooms. `Esc` frees the pointer and opens the pause panel.
- **Keys:**
  - W forward, S back, A/D step sideways, mouse turns;
  - Space jump (longer legs and spring feet jump higher);
  - hold Shift to sprint, using the stamina bar (bottom middle, as in the fish stage);
  - with wings: hold Space in the air to glide down slowly; big wings also give one flap upward;
  - left click: bite (or claw, horn, tail club: whichever attack parts you have);
  - 1 Sing, 2 Dance, 3 Pose (social moves);
  - E: call a mate at your nest, dig a bone pile, invite a friend to your pack (context shown on screen);
  - Q: stink cloud (with a stink gland, like the fish's ink);
  - Tab: pointer mode. The pointer shows; click the ground to walk there, click a creature to walk up to it. Tab again (or W/A/S/D) goes back.
- **No legs:** the creature can still slither slowly on its belly, like an eel on land.
- **Limits:** the sea round the island is shallow at the edge and then too deep: walking into it turns you back. Steep cliffs can't be climbed, only jumped or glided down.
- **Health:** a health meter, red flash when hurt, slow healing.

### Food
- **Fruit trees:** walk up to a tree and press left click to shake it; 2–4 fruit drop and lie on the ground for a while. Each tree regrows its fruit after a minute. Low bushes have berries you can eat straight off them.
- **Meat:** only from creatures you beat (the fish stage's meat chunk).
- Each bite heals a little and gives DNA and a tiny bit of XP.
- Each area has its own fruit: purple beach plums, blue forest pods, orange hill gourds.

### One goal at a time, and what happens by itself
- Goals, one after the other: eat 3 things, find a place, meet a nest, make a friend or win a fight, dig up bones, go home and change the creature, take a friend along, win over a whole nest, find every place, beat a giant, fill the brain. Each is worth 10 DNA. What is done already is passed over; the goal is saved.
- News stands in small words at the left.
- Every few minutes of walking something happens, never next to a nest, and never while fighting, making friends or mating:
  - **Meteor shower:** shooting stars first, then rocks. A glowing circle shows for 2.7 seconds where each will land. Some bring a star shard: 8 DNA for picking it up.
  - **Fire:** it breaks out by a tree and spreads through the grass. Landing on a flame from a jump stamps it out (3 DNA each, 20 more for putting the whole fire out). Left alone it burns itself out. The black ground grows over again.
  - Both hurt, but never leave the creature with less than 15% health. Creatures near run away. Nothing of it is saved.

### The brain bar and XP
- At the top of the screen, a bar of **8 brain-shaped segments**. Each needs 100 XP (shown as a thin fill inside the segment).
- When a segment fills: it glows, a chime and *"Your brain grew!"*, and the creature gets a little stronger: faster, a higher jump and harder hits. It stays the same size for the whole stage.
- XP (suggested numbers, easy to change):

| Doing | XP |
|---|---|
| Eat a fruit or meat | 6 |
| Find a new place (a lake, a cave, a hilltop, each area's first visit) | 15 |
| Befriend one creature | 20 |
| Beat one creature | 20 |
| Befriend a whole species | 65 |
| Beat a whole species | 65 |
| Beat a giant | 155 |

  800 XP fills the bar (every reward was raised by 5, at the user's request): for example 6 species won over plus the creatures in them, and some exploring.

### Other species and their nests
- **20 species**, each living at its own nest (a ring of sticks or a burrow) somewhere on the island, 3 to 5 creatures each.
- What a species does depends on its mouth and its kind (set in the maker):
  - **Shy** plant-eaters run away only if you run (sprint) at them or attack them. Walking up, or running past, is fine.
  - **Calm** plant-eaters and omnivores ignore you unless you fight them.
  - **Fierce** meat-eaters attack you if you come close to their nest, and hunt smaller creatures.
- Walking up to a creature shows two choices over its head: **Make friends** (a heart) or **Fight** (a fist). Biting means Fight; doing a social move means Make friends.

#### Making friends: copy their moves
1. Walk up to a creature and press 1, 2 or 3. It turns to you and a **friendship bar** appears over it.
2. It does a move: a Sing, Dance or Pose icon appears and it acts it out. You copy it by pressing the same key before the icon's ring closes.
3. A right copy fills the bar (more with good parts: a singing mouth for Sing, long legs or a tail plume for Dance, a crest or frill for Pose). A wrong key or a miss lowers it.
4. Full bar: **friend!** (hearts, chime, XP). Empty bar or walking away: it loses interest and needs 30 seconds before it will try again.
5. Each creature at a nest is befriended one by one. **When all of a nest's creatures are friends, the whole species is your friend**: big XP and a random part found.
6. Fighting a species stops you befriending it (and the other way round).
   Once any creature at a nest is your friend, that species can't be fought.
7. **Fierce guards:** a guard coming at you (one you haven't hurt) calms down when you do a move, and starts making friends. While you make friends with one of a nest, the rest of it leaves you be.

#### Fighting
- Left click attacks with your best attack part: bite (mouth), claw (on a foot), horn (a charge: sprint into them), tail club (a swing behind you), spikes (hurt whoever bites you).
- A creature at zero health is **beaten**: it falls down, drops meat and later goes back to its nest.
- **Eating what you beat:** a mouth that eats meat can also eat the body itself, bite by bite, by walking into it (2 to 6 bites by size, 12 in a giant). Each bite counts as eating meat. The body shrinks, and nothing is left after the last bite. Friends can't be eaten.
- **When all of a nest's creatures are beaten, the whole species is beaten**: big XP and a random part found. Its nest is left empty after that.
- A beaten creature lies there for about 25 seconds, then gets up at its nest with full health. Each creature gives its XP only the first time it is beaten.
- Your attacks stay on the creature you are fighting while it is in reach. Its name and health show in a bar under the brain bar.
- Fierce nests: only the **2 nearest** creatures come after you at once, so there is time to run. Go far enough from the nest and they give up.
- Nests sit on open, gentle ground, so the creatures can walk about.

#### Your pack
- At a befriended species' nest, press **E** next to a friend to invite it (up to 3). It follows you, keeps up, and attacks what you attack. Press E next to it again to send it home.
- A pack friend that gets beaten goes back to its nest; you can invite it again later.
- Your pack joins in social moves too: each pack friend makes every right copy fill a little more.
- Any friend can be invited (it doesn't have to be at its nest). Pack friends walk in a line behind you, run to keep up, and jump to you if left more than 40 m behind. They attack whatever you attack, or whoever bites you. A creature chasing you bites the nearest of you and your pack. The top bar shows "Pack 2/3".

#### Giants
- **2 giants** roam the island, about 4 times your size. They chase you if you get close and hit very hard, but they are slow: you can walk away from one.
- They can't be befriended (social moves do nothing). They can be fought: they have a lot of health and take a long time, so a full pack helps. Beating one gives 155 XP and a part. A beaten giant comes back after a few minutes.

### Hunger
- A hunger bar sits beside the health bar. A full belly lasts about 5 minutes of walking (less when sprinting); each bite fills a fifth.
- Low (under 30%): the stomach growls now and then. Empty: health drains slowly (about a minute from full) and doesn't heal by itself.
- Fainting wakes you at the nest with the belly at least half full. A new creature starts full.

### Bone piles
- About 12 piles of old bones around the island. Stand at one and **hold E** for 2 seconds to dig through it. A dug pile disappears.
- It gives a random part you haven't found yet (a toast and a sound), or some DNA if you have them all. Each pile can be dug once.
- 4 piles in each area, at least 30 m apart and away from nests. Letting go of E stops the dig. With every part found, a pile gives 25 DNA. A dug pile lies flat and grey.

### Your nest
- Ready on the beach where the fish crawled out, with a soft glow and a marker.
- **E at your nest** calls a mate, as in the fish cave: a creature like yours walks in with hearts, lays an egg in the nest, the camera moves to the egg, the creature editor opens, and closing it hatches your new creature. A hint says so the first time.
- When you die you wake at the nest with full health, but lose a tenth of your DNA.
- The mate comes from up the beach. If it can't reach you within 25 seconds, it comes straight to you. Being beaten while it's coming calls it off. E with a friend next to you still goes to the friend (the pack) first.

### Finding your way, the creature book and the time of day
- Coming within 20 m of a nest for the first time "meets" the species and says how it acts.
- **B** opens the creature book: every species (??? until met), its kind, friends and beaten counts, and places, bone piles and parts found. The game stands still while it's open.
- Now and then a fierce creature hunts a shy or calm one nearby. The prey runs; if caught it leaves meat. Friends and species with a friend in them are never hunted, and the player gets no XP for it.
- Fierce creatures leave you alone once you have a friend in their nest.
- Hits show a number, squash the creature for a moment and push it back a little (not giants). The screen edge glows red below 30% health.
- A day lasts 13 minutes: a long day, golden evening, moonlit night with fireflies, dawn. The editor always has daylight, and the ending is at sunset.

### The ending
- When the 5th segment fills: the creature walks up onto the nearest hilltop, its pack gathers round, and the camera rises and turns slowly (about 6 seconds).
- As built: a quick fade, then the creature stands on the island's hilltop (it doesn't walk there, so it can't get stuck on the way), looking out, with the pack in a half ring behind it.
- Then the fade, and a card: *"Your creature is getting clever.\nThe tribe stage comes next."* with a Main Menu button.

## The island

- **One island**, about 500 m across, a few minutes to walk across. Sea all round it.
- **Three areas**, each its own colour:
  - **Purple beach** (south): sand and the fish stage's purple grass, purple plum trees, your nest.
  - **Blue forest** (middle and east): tall blue-leaved trees, a lake, shade.
  - **Orange hills** (north and west): rolling orange grass, rocks, cliffs, a few caves, gourd bushes.
- The grass colour blends softly where two areas meet.
- Species nests are spread over all three areas. Giants roam the forest and hills.
- Far things are hidden past a render distance (as in the cell stage) so it stays smooth with ~80 creatures.

## Creature parts

Parts are locked until found, except the starter ones. A part that comes in a mirrored pair costs the same as one.

| Part | Group | From fish part | Effect |
|---|---|---|---|
| Grazer beak | Mouth | Grazer lips | Eats plants |
| Fang maw | Mouth | Fang jaw | Eats meat, strong bite |
| Snout mouth | Mouth | Snout mouth | Eats both, weaker bite |
| Song beak / Howler jaws / Crooner snout | Mouth | (found) | Better mouths: eat like the plain ones and also **sing** better |
| Grabby arms | Arms | (starter extra) | Left click next to a ripe tree picks one fruit and eats it (no shaking) |
| Plain leg | Legs | Side fins / tail fin | Walking. Longer legs are faster and jump higher |
| Hoof foot | Legs | (found) | Faster |
| Spring foot | Legs | Burst fin | Jumps higher |
| Claw foot | Legs / Attack | (starter extra) | Claw attack |
| Horn | Attack | (found) | Charge attack (sprint into them) |
| Back spikes | Attack | Fin spines | Hurt whoever bites you |
| Tail club | Attack | (found) | Swing attack behind you |
| Crest | Social | Back fin (also starter extra) | Better Pose |
| Frill | Social | (found) | Better Pose |
| Tail plume | Social | (found) | Better Dance |
| Small wings | Wings | (starter extra) | Glide |
| Big wings | Wings | (found) | Glide farther, one flap upward |
| Stink gland | Defence | Ink sack | Q puffs a stink cloud; chasers lose you for 4 s, refills in 8 s |
| Glow bulb | Decoration | Glow bulb | Looks only |
| Blue eye / Brown eye | Eyes | Blue / Brown eye | See further. Without eyes the creature is blind (as in the fish stage) |
| Green eye | Eyes | (starter extra) | Like the blue eye |
| Reptile eye | Eyes | (found) | Slit pupil; like the blue eye |
| Stalk eye | Eyes | Stalk eye | Eyes on stalks |

Parts are low-poly meshes made in code, in the same look as the fish parts, snapped onto the body with mirror symmetry.

## Creature editor

- **Its own look, not the fish editor's:** the creature stands in a small meadow with light cream panels round it and very little text. Parts not found yet are dark with a padlock; each part shows its DNA cost; **Walk!** is the big button at the top right.
- **Three modes** at the top:
  - **Build:** parts and shape (below);
  - **Paint:** body colour, a second colour (Auto picks one that goes with the body), a pattern (plain, spots, stripes, patches, dark back, tail bands) and the skin (shiny, soft, chunky, blocky);
  - **Try it:** Walk, Sing, Dance and Pose.
- **Undo and Redo:** buttons, or Ctrl+Z and Ctrl+Y. DNA goes back too. The name isn't undone.
- **It feels alive:** the creature watches the cursor, blinks, and does a little bounce when a part goes on. The part you point at lights up.
- **Folders:** the parts are in round picture tabs on the left: Mouths, Eyes, Legs (legs and feet), Arms, Attack, Social, More (wings, defence, decoration, noses). Each folder has room for 21 parts, so none go off the screen. Pointing at a part shows a small card with its name, cost and what it does.
- **Placing:** a part dragged out of a folder sticks to the cursor until you let go. Over the body it snaps onto the skin right where the cursor is: **every part can go anywhere on the body** (with Mirror on, a part off the middle line gets a twin on the other side). Let go off the body to put it back. Drag a part on the body to move it.
- **Body:** the fish's spine of round sections (3 to 9). **Click and hold the body anywhere and drag** to pull that part of the spine up, down, forward or back; the rest follows like a rope (never tearing, folding sharply or going through the floor) and the feet stay on the ground. **Scroll** on the body to make it thicker or thinner there. Dots on the spine sit in the skin and only show when the cursor comes near. The arrows at the ends make the body longer or shorter, and the arrow above the back makes the whole creature stand higher or lower. A part sitting over the spine comes before its dots, so it can always be picked up or taken off.
- **Height:** drag the arrow above the back up or down to make the creature stand taller or lower. The feet stay on the floor, so the legs get longer or shorter.
- **Legs (bendy):**
  1. drag a leg from the list onto the underside or side of the body; it sticks there with its mirror twin;
  2. three round handles appear when the cursor is near the leg: **hip**, **knee** and **foot**. Drag them to make the leg longer, shorter or bent differently;
  3. drag a foot (plain, hoof, spring, claw) from the Legs folder onto a leg: both legs of that pair get it;
  4. up to 4 pairs of legs.
  Feet always stand on the ground. Dragging a foot up lifts it off the floor (it stays lifted); dragging it back down stands it on the floor again.
- **Camera:** drag empty space to go round the creature; scroll to zoom.
- **Stats panel:** speed, jump, bite, sing, dance, pose, glide, shown as small bars.

## Secret species maker

- Typing `sporklnd` while walking opens it (like `sporkfsh`).
- A list of species: name, kind (Shy / Calm / Fierce / Giant), Edit, Delete (press twice).
- Edit opens the creature editor in maker mode (all parts, DNA free).
- Saved to `Resources/Creatures3D.json`.
- **A starting set:** so the stage plays before the user makes their own, Claude ships 20 simple placeholder species and 2 giants. The user can edit or delete them.

## Art

- **Creatures:** smooth, rounded bodies with a light belly, a second colour and a pattern; legs with thighs and calves, feet with toes, glossy eyes that blink and look about, mouths with teeth and a tongue. Meat eaters frown. The Chunky and Blocky skins stay faceted. One skin material per creature (`Shaders/CreatureSkin.shader`), shapes built in `Sculpt.cs` and `CreaturePartFactory.cs`.
- **Made in code:** the creatures and parts, the island's shape, the sea, fruit, nests, bone piles, the stink cloud.
- **Drawn by the user:** rough versions; Claude refines each into a clean copy. The roughs are never overwritten. Until a picture is drawn, a placeholder made in code is used.

| Picture | Rough (the user draws) | Refined (Claude makes) | Used for |
|---|---|---|---|
| Purple beach grass | the fish stage's beach grass | — | Purple beach ground |
| Blue forest floor | `Art/Land/ForestRough.png` | `Art/Land/Forest.png` | Forest ground (tiled) |
| Orange hill grass | `Art/Land/HillsRough.png` | `Art/Land/Hills.png` | Hills ground (tiled) |
| Tree bark | `Art/Land/BarkRough.png` | `Art/Land/Bark.png` | Tree trunks |
| Fruit (3 kinds) | `Art/Land/FruitRough.png` | `Art/Land/Fruit.png` | Plums, pods, gourds |
| Bone pile | `Art/Land/BonesRough.png` | `Art/Land/Bones.png` | Bone piles |
| Nest | `Art/Land/NestRough.png` | `Art/Land/Nest.png` | Nests |
| Meat | the user's `Food/Meat.png` | — | Meat from beaten creatures |

## Sound

- **Effects**, made in code like `FishSounds`, a few options each on the sound picker page (a new "Creature stage" tab):
  - footsteps, jump and landing, glide whoosh;
  - bite, claw, horn hit;
  - sing, dance and pose sounds (yours, and the other creatures');
  - right copy / wrong copy blips, friend made, species won over, species beaten;
  - brain grows chime;
  - bone dig and part found;
  - giant stomp and roar;
  - hurt;
  - mating call.
- **Picked and in the game** (`CreatureSounds.cs`): footsteps = Soft pad, jump = Hup!, friend made or part found = Warm hum, bite in a fight = Jaw snap, digging = Scrape, longer and dampened (stops if E is let go), calling a mate = Gentle howl.
- **Music:** the user picked "Meadow breeze" for the whole island, through the music volume. "Curious" plays in the creature editor.

## Saving

- Save (pause panel) and Continue (main menu) cover the new stage, using the same one save file. The game also saves itself (`AutoSave`): a few seconds in, every 2 minutes, after hatching, and on leaving; the save before is kept as a backup.
- Species are saved by nest and place ("4.2"). A beaten species loads with its nest empty. The pack is invited again and stands next to you. A spot in deep water or off the island loads at the nest instead.
- `SaveData.stage = "CreatureStage"`, plus: the creature design, DNA, XP, found parts, befriended and beaten species, dug bone piles, places found, pack members, position and facing, health, hunger.

## Files (`Assets/Spork`)

### New scripts in `Scripts/Creature/` (the creature itself, shared by the player, pack, other species and the editor)
- `CreatureDesign.cs`: spine sections, colour, skin, parts, **legs (hip, knee, foot, foot type)**; `CreatureDesign.FromFish(FishDesign)`; `CreaturePartCatalog`; `CreatureStats.From(design)`.
- `CreatureBody.cs`: builds the body (reusing the fish's spine loft), places the parts, and animates the legs (each foot steps to the ground and bends the knee to reach it).
- `CreaturePartFactory.cs`: the meshes for the new parts.
- `SpeciesLibrary.cs`: the user's species for the maker, saved as JSON.

### New scripts in `Scripts/CreatureStage/` (running the stage)
- `CreatureStageGame.cs`: modes (Editing, Walking, Transition, Ending), DNA, XP, brain level, deaths, codes; `Begin(handoff)`; `Step(dt)` for the checks; `Save()`/`LoadSave()`.
- `LandPlayer.cs`: walking, jumping, gliding, sprint, attacks, eating, click-to-walk.
- `LandCamera.cs`: the follow camera.
- `Island.cs`: the island's height map, areas and colours, trees, rocks, cliffs, lake, caves, places, the sea edge; keeps creatures on the ground.
- `Species.cs`: the other species, nests, their AI, giants, respawns.
- `Social.cs`: the copy-the-move game and the friendship bar.
- `Pack.cs`: inviting, following, helping.
- `LandFood.cs`: fruit trees, berry bushes, fallen fruit, meat.
- `BonePiles.cs`: digging and part finds.
- `LandMating.cs`: mate, egg and hatching at the nest.
- `HilltopEnding.cs`: the ending scene and the card.
- `LandSounds.cs`: effects and music made in code.

### New scripts in `Scripts/UI/`
- `LandHud.cs`: the 5-segment brain bar with XP fill, health, stamina, DNA, context hint (E …), hunger, toasts, the friendship bar and move icons.
- `CreatureEditor.cs`: the body, parts and bendy-legs editor.
- `SpeciesMaker.cs`: the secret maker.

### Changed
- `ShoreCrawl`: stores the fish in `StageHandoff` and loads `CreatureStage` when its fade ends.
- `StageHandoff`: also carries a fish design.
- `SaveGame`: creature-stage fields; Continue opens `CreatureStage`.
- `PausePanel`, `CreatorMusic`, `MainMenu.FreeMouse`: work in the new stage too.

### Scenes and builder
- `Scenes/CreatureStage.unity`, built by `SporkBuilder.BuildCreatureStage()`, which `BuildAll` also runs. Fourth in the build settings.
- `Editor/SporkBuilder.Creature.cs` holds the builder, the checks and the previews, plus a `Spork > Refine Land Art` menu.

## End-to-end check

New batch checks in `SporkBuilder.Creature.cs`, added to `CheckEverything`:

- **`CheckCreatureDesign`:** every fish part becomes the right land part; fins become legs; colour, skin and spine carry over; diet comes from the mouth; a creature with only a mouth is allowed; legs keep their hip/knee/foot through save and load; stats (longer legs faster, spring foot jumps higher, wings glide, social parts raise their move).
- **`CheckCreatureHandoff`:** the end of the shore scene stores the fish and loads the stage; it begins in the editor with that creature, the free extras unlocked, DNA + 30; Walk! puts it at the nest.
- **`CheckCreatureWalking`:** W walks forward on the ground, the mouse turns, it follows hills up and down; jump leaves the ground and lands; wings glide slower than falling; no legs = slow slither; sprint uses stamina; it can't walk into deep sea or up cliffs; click-to-walk reaches the clicked spot; the camera stays behind it and is never hidden.
- **`CheckCreatureFood`:** shaking a tree drops fruit; a plant-eater eats fruit but not meat, a meat-eater the reverse, an omnivore both; eating heals and gives DNA and XP.
- **`CheckLandEvents`:** each goal leads to the next and says where; the goal is saved; meteor showers and fires come only now and then, are told in time, can be got out of, never beat the creature, and leave nothing behind.
- **`CheckCreatureSocial`:** a right copy fills the friendship bar, a wrong one lowers it; social parts and pack friends make it fill faster; befriending every creature at a nest befriends the species, gives XP and a part; giants can't be befriended.
- **`CheckCreatureSpeed`:** at four spots on the island, a step of the game stays under 4 ms and fewer than 1,200 separate things are drawn (trees, rocks and grass are joined into big meshes to keep it so).
- **`CheckCreatureFighting`:** shy creatures run only from a sprint at them or an attack; giants are slower than walking; beaten creatures can be eaten; biting lowers health; a beaten creature drops meat; beating a whole nest beats the species; fighting a species blocks befriending it; a fierce species attacks near its nest; a giant takes many hits and gives 155 XP.
- **`CheckCreaturePack`:** inviting works only with friends and stops at 3; the pack follows and attacks your target; a beaten pack friend goes home.
- **`CheckCreatureBrain`:** 100 XP fills a segment and makes the creature stronger, but no bigger; 800 XP starts the ending, which ends on the card.
- **`CheckCreatureNest`:** E at the nest calls a mate → egg → editor → hatch; dying wakes you at the nest with a tenth less DNA; bone piles give a new part once each.
- **`CheckCreatureEditor`:** folders (each part in one, a full folder fits), a dragged part follows the cursor and snaps onto the skin, parts and eyes anywhere, mirroring, body height with feet on the floor, lifting a foot, spine dots (show near the cursor, scroll thicker, drag bends), arms, locked parts, DNA costs.
- **`CheckSpineDrag`:** holding the body and dragging pulls that part along with the cursor in every direction; the rest follows whole, parts and legs stay on, the floor stops it; pulled about at random it never breaks; strange shapes save and walk.
- **`CheckSpeciesMaker`:** the code opens it; 20 placeholder species and 2 giants; New, Edit and Delete (asks twice); saves name and kind (to a scratch file in the check).
- **`CheckSaving`:** extended: a creature-stage save loads back with everything above.
- **`CheckSounds`:** extended to every creature sound and tune.
- **Previews in `Logs/previews`:** `60-creature-editor`, `61-creature-legs`, `62-creature-walking`, `63-island-areas`, `64-creature-fruit`, `65-creature-social`, `66-creature-fight`, `67-creature-pack`, `68-creature-giant`, `69-creature-bones`, `70-creature-nest`, `71-creature-ending`.
- **By hand (the user):** from the main menu, play the fish stage to the shore, build the creature, walk, make friends, fight, dig bones, mate at the nest, fill the bar.

## Build order (small pieces, checked one at a time)
1. Creature design, body with legs, and the fish → creature conversion (check + preview pictures).
2. The island (height map, three areas, sea edge) and walking, jumping, gliding and the camera. The user can try walking.
3. Fruit trees, food, health, DNA and the HUD with the 5-segment brain bar and XP.
4. The creature editor with bendy legs. The user tries it.
5. Species, nests and fighting. The species maker and the 20 placeholder species.
6. Social moves and making friends. The user tries them.
7. The pack and the giants.
8. Bone piles and finding parts; your nest and mating.
9. The hand-off from the fish stage, Save/Continue, and the hilltop ending.
10. Sounds and music on the sound picker page. The user picks.
11. The user's drawings: blank roughs to draw on, then refining.
12. The whole run, by hand, by the user.
