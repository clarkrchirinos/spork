# The weak town, peace and the squad (war stage, piece 5)

The user, 2026-12-23: *"continue making the war stage."* From the spec: the weak town stands on your own island and hates guns. Peace or beaten. A small squad comes along. Beaten, you wake up at home; the squad carries you, and some may die on the way.

## What you get
- **The town:** five huts round a square, a landmark, a flag, people without guns, a few guards and a chief with a crown. It belongs to the tribe you got on with best. Each camp you take means one guard fewer (2 to 5).
- **H puts your gun away** and takes it out again (a click does too). Come with the gun in your hands and they get afraid: a "?" first, and after 7 seconds they shoot. With it away they let you in. Your squad does as you do.
- **Making peace:** talk to the chief (E). It wants three things, one after the other: take the camp nearest to the town; bring back their drum, which lies in another camp; stand by them when raiders come. Done already counts. Then there is peace: two of them join your squad and you get two gun parts.
- **Shooting at them** ends the talks. When they have calmed down you can say sorry, once, by doing one thing more: standing by them in another attack. After a second time there is only war.
- **Beating it:** the guards, then the chief, who gives up. Raise your flag; two other parts are yours. People without guns can't be hurt; they run into the huts.
- **The squad:** four of your village, with names, each with one of your guns. **Tab**: follow me / stay here; looking at an enemy: attack that one. They hold their fire until somebody fights or you shoot, duck when you duck, and have half your aim. One that is beaten limps home and is well again there. **E** beside one near a workbench of yours gives it another type of gun.
- **Beaten yourself:** you fall, it gets dark, and for a moment you see the sky while they carry you. Each of those who were with you is lost with 1 in 4, never all of them. A camp or town you win brings a new one, up to four (six with peace).
- **On the screen:** a mark for the town on the strip; what to do next at the bottom right; the squad as small dots at the bottom left; talking in a box at the bottom, E to go on.
- **Saved:** the town, the drum, the squad.

## Building it
- `WarStage/Soldier.cs`: works for three sides (`Side`: raiders, town, yours) and shoots at any `IFoe` (you, or another soldier).
- `WarStage/Camps.cs`: `Camp` is a group with a place and a side; who is whose foe; the place for the town.
- `WarStage/Town.cs`: the model, people, being afraid, talking, tasks, the attack, peace and beating it.
- `WarStage/Squad.cs`: following, orders, guns, carrying you home, losses.
- `FirstPerson` (gun away, falling), `GunHands`, `WarHud` (talk box, dots, to do), `WarSave` (`town`, `squad`), `WarStageGame`.

## Check
`CheckTown`: its place on several islands; gun out frightens, gun away doesn't; the three tasks in order, also when done before; the attack; peace, new members, parts; shooting ends the talks, sorry once, then war; beating it; fewer guards for each camp; people without guns can't be hit; saved at every step. `CheckSquad`: following over the island, staying, attacking, holding fire; guns; limping home; carried home: over 4,000 times 1 in 4 is lost and never all; new ones; saved; what the biggest fight costs. Pictures 104a and on.

## Not in this piece
The boat, the other islands, the map. New sounds.
