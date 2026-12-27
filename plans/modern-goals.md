# Modern war stage, piece 8: goals, lessons, the opening

From `specs/modern-war-stage.md`. ("8. Goals, lessons, the opening.")

## The opening (`ModernOpening.cs`, about 32 seconds, any key held skips it)

Six shots: hands of four colours put a wheel together on the workbench; a kettle whistles; a little cart drives off by itself; outside
the huts of the village give way to the hall, streets and lamps, year by year; in the evening the lookout rings a bell, and far out on
the sea twelve lights go on, each in the colour of one of the twelve; the chief looks at the cart, at the bench, at you.

- It happens in the real city, and what grows there is what you get: the hall, the last three huts, and two streets with lamps.
- Only in a new game (also when `modern` is typed). Saved as `opening` (1 to be seen, 2 at the first design, 0 over), so an older save
  never sees it. Skipping ends up exactly the same.
- Then the vehicle maker opens for **your first land vehicle**. "Done" works once it has all it needs. It drives out onto the square.
- Sounds: only those there are. Wanted: a kettle's whistle, a bell.

## Lessons (`UI/ModernLessons.cs`)

A small card under the city's panel, as in the war stage, Enter skips: look around, pick your vehicle, send it, a home, a workshop, a
yard, a second vehicle, ready. An arrow shows the button or the vehicle. The old beginner's news are silent meanwhile.
Saved as `lesson` (0: none), so older saves have none.

## The golden line (`ModernGoals.cs`)

At the top in the middle, one thing at a time, with how much of it is done and a golden mark over the place: a working city (three
homes, two workshops, a yard, two vehicles); across the water (a harbour, a boat, look at another island); the first city; in the air
(an airfield, an aircraft); a power (four cities); half the sea; the whole sea. Saved as `step`; it never goes back. Older saves pass
over what they have done already. If a city of yours is attacked, the line says so in red.

## The last three (`LastCities.cs`)

When only three cities or fewer are left that aren't yours, and nobody fights there: those who like you join you. The others band
together: one league, that founds nothing and quarrels with nobody any more. Win one of its cities in any of the three ways, and all
the rest join you, too. So the end is one last thing to do, not three.

## Checks (`Editor/SporkBuilder.Goals.cs`)

`CheckModernOpening`, `CheckModernLessons`, `CheckModernGoals` (somebody who only follows the golden line gets to the whole sea; one
step at a time; it survives saving; old saves), `CheckLastCities`, `RenderGoalPreviews`. In the checks the opening is only told where a
check asks for it.
