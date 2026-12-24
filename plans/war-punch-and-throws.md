# Punch, thrown spears, camps in your colour

The user asked for (2026-12-23): a camp takes on your colour when you raise your flag; V punches in front of you; the Rumblers can throw their spears.

- **Your colour.** When the flag is most of the way up, your colour runs outwards from it over everything painted in theirs (huts, little flags, bench). A camp or town that is already yours has it at once. Code: `Camp.Repaint`.
- **Punch (V).** With or without the gun in hand: 40 damage, up to 1.9 m, once every 0.6 s. Whoever it meets stumbles back, drops a shield for a moment, and whatever they were about to do is broken off. No shooting or loading while the hand is out. It counts as an attack on a peaceful town. Code: `Punch`, `GunHands`, `Soldier.Shove`.
- **Thrown spears.** From 6 to 17 m away they stop, draw back for 0.75 s and throw; 16 damage. Step aside and it misses and sticks in the ground. The next spear is in their hands after 2.6 s; until then they keep off. Code: `Soldier.Throw`, `ThrownSpear`.
- No sounds yet (they come with the other war sounds, picked by the user).

Check: `CheckPunch`; pictures 108a and on.
