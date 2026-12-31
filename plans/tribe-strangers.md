# Tribe stage: cleaner first night, thinking stone building, new mouse, the strangers

The user asked for this on 2026-12-22. Follows `specs/tribal-stage.md` (build order 5); where they differ, this file counts.

## Asked for
- **First fire scene:** no headdress, no thinking stone, no heaps of goods. Headdress and goods are there when play begins.
- **Headdress:** far better: a beaded band that follows the head, two rows of feathers with coloured tips, a glowing stone.
- **Thinking stone is a building:** 5 stone, one per village, placed like the others. A click on the finished one opens its page. Older tribe saves get one for free, as they had it from the start.
- **Mouse:** left click picks, and with somebody picked sends them. Right drag turns the view (like the middle button). A short right click stops placing, or lets go of whoever is picked.
- **The four strangers** (below).
- **A place to draw** the huts and rafts: a page like the food drawing page (`Tools/tribe-drawing`).

## The strangers (`Strangers.cs`, `StrangerHuts.cs`, `UI/StrangerHud.cs`)
- Four from `TribeLibrary.Pick`, landing spots from `WayFinder.Landings`, nearest first. A copy of each is saved.
- First raft after 4 minutes; the next 12 minutes after the last landed, or 1 minute after its hearts are full.
- A raft sails in, they walk ashore, light a fire and put up huts of their own shape. 5, 6, 7, 8 members.
- Top middle: four round signs with the chief's face and hearts. A click flies there and opens the card.
- 4 hearts, from favours (bring goods, lead home somebody lost, help build a hut), each liked idea once, one gift of 10 shells (needs the Gifts idea).
- Test code `lvlup`: brings the next raft at once, or fills the newest tribe's hearts.

## Not in this piece
Favours about fierce creatures and the giant (piece 8), Attack, raids (6), the feast (7), sounds (10).

## Checks
`CheckStrangers`, `CheckStrangersIslands`, `CheckMouse`; `CheckFirstFire`, `CheckIdeas`, `CheckTribeSave`, `CheckTribeOrders` follow the changes. Pictures 84 to 86.

## Afterwards: drawings and colours
- The huts and the raft follow the drawings in `Assets/Spork/Art/Tribe/*Rough.png` and their notes: doors glow at night, the stilt house's dangles blow in the wind, the sail has a dot in the tribe's colour.
- Every tribe has a colour of its own (TribeColours): on houses, raft, headdress, sign and card. Yours is the one nearest to your creature; the strangers get the nearest that is free.
- Your raft is the same model in your colour. It lies at the beach once Rafts is found; sailing comes later.
- Check: `CheckTribeColours`.
