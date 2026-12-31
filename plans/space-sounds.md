# The sounds of the space stage

Every sound was picked by the user on the sound picker page. Nothing else is played. `SpaceSounds.cs` plays them, the files lie in
`Resources/Sounds/Space` (tunes in `Music`). What isn't there is silent. Several of one kind (`Find1`, `Find2`, ...) take turns.

| Sound | Picked | When |
|---|---|---|
| Music: flying, fight | 1, 1 | in space; in a fight, in space or in your town's streets, and 6 seconds longer |
| Music: Smother, ending | 2, 2 | ready, for when those are built |
| Engine | 2 | all the time you fly, a little louder and higher when you hurry |
| Leap, landing | 1, 2 | the landing begins with the dive: it is loudest when the ship sets down |
| Cannon, burst, seeker, net | 3, 2, 2, 2 | your own shots |
| Hurt, beaten, horn | 3, 1, 1 | your ship is hit; a pirate ship falls apart; pirates set out for your town |
| Lance, bubbles, drum, stars | 1, 3, 1, 3 | your weapons on foot |
| Scan, find | 2, 1+2+3 | the ring; when it is done and something was new, and for treasures |
| Voices | small 1+2+3, big 1+2+3, flute 1+2, clicks 1+2+3, jelly 1+2, pirates 2 | when somebody you talk to says something new; pirates also when they attack |
| Air | bare 1+2+3, ice 6, living 5 | on the ground; each bare planet keeps one of the three; thin air is quieter |
| Rain, tree, mirror, ice rock | 1, 2, 1, 3 | waking a planet |
| New part | 1+2 | bought in the harbor |
| Smother, shrinks, guard, heart | 3, 6, 3, 2 | ready, for when the Smother is built: `smotherFar`, `heartFar`, `Once("Felt")`, `Once("Warden")` |

The heart gets louder the nearer you are: nothing from 90 meters, and as loud as it gets at 5 (`HeartLoud`).

On a planet's ground there is no music, only its air. In the pause only the music goes on.

Check: `CheckSpaceSounds`.
