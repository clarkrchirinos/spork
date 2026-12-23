# The three endings of the tribe stage (piece 9)

When all four tribes are settled (friends, paying, gone or joined), the island is calm, and 12 seconds have passed, the ending starts by itself. The game is saved just before, so closing it during the ending comes back to it.

| How it was settled | Ending | What you see |
|---|---|---|
| All friends | The great gathering | Sunset. Your village's own fire burns huge, and all tribes dance round it in rings, chiefs innermost. No torches on the paths (the user's choice). |
| None are friends | The victory march | Dusk to night. Your tribe leaves the village with torches and drums, passes a dark village and climbs the hilltop, where it dances. Torches light up all round the coast. |
| A mix | The long night | Night. Your tribe and its friends dance round the huge fire in your village; your guards stand on the hilltop and watch the villages whose fires are out. |

Then the camera rises until the whole island is in view, and a card: name of the ending, "Your tribe fills the whole island.", "The war stage comes next.", with **Main menu** and **Keep playing** (not in the spec: the next stage isn't there yet, and nobody should lose their village).

- `TribeEnding.cs` (`game.ending`), `Mode.Ending`. Everybody is a puppet in it: their places are remembered, and put back when the card shows (from that high up nobody is seen). So saving and playing on are as if nothing happened.
- `TribeSave.ended`: the ending was seen; it doesn't start again.
- Holding any key skips to the card.
- Music: "Dancing embers". No new sounds (those go on the picker page first).
- Test words: `gather`, `march`, `watch` settle all four tribes that way and start the ending.
- Check `CheckTribeEnding`, pictures 99.
