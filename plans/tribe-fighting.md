# Tribe stage: fighting, raids and the dream

The user asked for this on 2026-12-22 ("build the next part, fighting and raids"). Build order 6 of `specs/tribal-stage.md`; where they differ, this file counts.

## Decided while planning
- **Starting a fight:** the mouse changed since the spec (left click sends). A left click on a peaceful village still opens its card, so nobody starts a war by accident. The card has an **Attack** button, pressed twice. Once a tribe is angry (or raiding), a click on one of them with somebody picked attacks at once.
- Attacking costs all their hearts. They stay angry until 3 minutes after the last blow, then ask for favours again.
- Tribes with four hearts never raid. The more hearts, the longer until the next raid. Nobody raids a tribe of fewer than three.
- A beaten chief rests **by the fire** (not inside a hut), so you see how it is doing, and there is a place before the first hut.
- The wall is a ring round the village with two gates. Raiders walk to a gate; they don't break through.
- What a beaten raider took lies on the ground, and your members carry it home.
- No horn yet: sounds go through the sound picker first (build order 10). A toast and an arrow warn instead.
- The pack doesn't fight yet (build order 8).

## Files
- `TribeStage/MemberFight.cs` (part of `Member`): health, hitting, being hit, dying, the chief limping and healing, raiders' and payers' trips.
- `TribeStage/Fights.cs`: who fights whom, the three tricks, gravestones, dropped goods, the fall and the dream.
- `TribeStage/StrangerFights.cs` (part of `Strangers`): anger, raids, begging, the three choices, new young ones, paying.
- `TribeStage/VillageWall.cs`: the ring, its gates and model.
- `UI/FightHud.cs`: tricks, health bars, the arrow, the begging card, the fallen card and the dream's words.
- Changed: `Orders`, `StrangerHud`, `TribeHud`, `Strangers`, `Buildings`, `Village*`, `WayFinder` (quick test for walls), `Ideas`, `Worksites`, `TribeSave`, `SaveGame`, `TribeStageGame`.

## Numbers
Health 16 × size (chief × 1.6). A hit 1 + 0.5 × attack parts, every 0.9 s; guard × 1.3, chief × 1.5, spears × 1.5, war cry × 1.5, hungry × 0.5. Shields: guards take 2/3.

## Checks
`CheckTribeFights`, `CheckRaids`, `CheckTribeWall`, `CheckDream`; pictures 88 and 90. `CheckIdeas` changes: only Rafts has "no use yet".
Run in the scratch copies: `CheckTribe`, then the other groups.
