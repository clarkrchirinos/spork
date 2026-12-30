# Space stage, piece 6: the peoples, talking, trading, wishes, pirates and fights in space

## Who they are (`PeopleDesigns.cs`, `Peoples.cs`)
- 24 peoples by Claude: each its own body, way of greeting, way of building, great ship, and one thing it makes. Their colors are dealt anew in every game.
- The player's finished creatures from the hall take the first places, near home, under their own names (never the one played now). They are written
  into the saved game, so a people never changes while a game goes on. They are never pirates.
- Out of 24: 10 friendly, 7 careful, 5 proud, 2 pirate bands. Dealt so that the first ones near home are friendly and careful, and a band is within reach.
- Each of the about 60 stars with a people has one world of theirs. Never two neighbors with the same people.

## In space (`Skies.cs`, `ShipFight.cs`)
- Two or three of their ships fly round their world, each with a thin ring of light: green friendly, yellow careful, orange proud, red pirates.
  The first time, one comes to meet you.
- E near a ship: talk. Left mouse button: two bolts of light. Red ones fire back. Your shield comes back after a quiet moment, your hull does not
  until you land or are towed.
- Pirates fight in waves of 1 to 6. At their own star they come at once; elsewhere a band may lie in wait, never twice in ten minutes, and with a warning.
  Friends send ships to help. Beaten ships go out, tumble, and their crew floats off in a bubble.
- Beaten yourself: it gets dark, and you are towed to the nearest friendly town (or home). A small repair is paid. Never game over.
- Shooting a people that did you no harm: they ask you to stop, then they are wronged and defend themselves. Gifts and wishes mend it.

## Talking (`Talk.cs`, `UI/TalkPanel.cs`)
- A quiet panel below: their face (alive, moving), what they say, three or four choices. They have no voice until the player picks sounds.
- Greet, give shells, trade, wish, ask what they know; proud ones: a duel for honor; pirates: pay to be left alone.

## Trade (`Trade.cs`)
- Eight goods. Each people makes one and wants another. Your hold takes 20. What they want pays about double. Friends give better prices.
- "Ask what they know" tells who makes what is wanted, where a treasure, a wonder or a band is; it marks the star on the map.

## Wishes
- Bring some of what they want; look at a world far off; carry a letter to another people; drive off a band. Up to three at a time. Pays shells and friendship.

## Their town (`Village.cs`)
- Flat ground near your landing place, made with the land itself: ten to fourteen houses in their style, a hall, lamps, stalls, and their people walking
  about. Talk with E. Careful ones let you land after a greeting, proud ones once they respect you, pirates when their ships are beaten.
- From space the town is a few warm lights.

## Golden line
… leap → **meet a people** → **grant a wish** → **beat a pirate band** → see five suns → free.

## Map
A small ring in the people's color of feeling beside a star, for those you have met or heard of; pale for those your engine could reach but you don't know.

## Saved (version 3)
Feelings, goods, wishes, bands, heard stars, your own creatures who live out there. Older games go on.

## Left for later pieces
Special ship parts from friends, engines and ship weapons (harbor, piece 7); asking them to join you against the Smother (piece 8). Sounds: after the player's pick.

## Checks
`CheckPeoples` (24 bodies stand and are unlike each other, tempers, a hundred games have enough near home, hall first, colors differ, towns can be walked),
`CheckTalk` (every temper, every choice, trade both ways, each kind of wish, wronged and forgiven, saving), `CheckSpaceFight` (won and lost, 1 to 6 ships,
friends help, towed, never in the sun or a planet), `CheckFlight` with the longer golden line, `CheckSpaceSaves`, `CheckStars`, speed with 12 ships.
