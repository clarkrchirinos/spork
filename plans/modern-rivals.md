# Modern war stage, piece 6: the others live

From `specs/modern-war-stage.md`. ("6. The civilizations' minds: rivals, allies, expanding, feelings; trade and friendship.")

**Who they are** (`Civ.cs`, `CivDeal.cs`, `CityNames.cs`): twelve creatures, three of each character, everybody one ally and one or two rivals, and a
made-up name for every city. Saved with the game, creatures as copies. An old save keeps its peoples and is dealt the rest.

**What they do** (`CivMind.cs`, `Minds`): pure sums without pictures, so that a hundred games can play themselves in seconds. They earn, build up
strength, send settlers to the free places, trade with friends, raid rivals, take cities or buy them, help allies, quarrel and make up. At most four
cities each; whoever is large is disliked; whoever has only one city left defends it twice as hard. Your cities are not in these sums: those the raids want.

**In the world** (`Civs.cs`, `Travellers.cs`): their boats sail for real, but are seen only near something of yours. New cities rise and grow in steps.
A city under attack smokes (`Sieges.cs`); if something of yours is near, the attackers are really there, and beating them is a favour that is remembered.

**What they think of you** (`Civ.cs`): a list of deeds with a size, each fading; the sum is the feeling, the three largest are the reasons shown.

**War and peace:** only those at war with you are fought. Attacking a city of somebody you have peace with asks once more first. Raids come only from
those who are angry or at war. Peace costs shells.

**Three ways** (`Winning.cs`): force as before. Trade (`Errands.cs`): right click with a boat that has a deck on a city; it goes to and fro; after enough
trips the city can be bought. Friendship (`Errands.cs`, `Feast.cs`): horns and baskets on the square, feasts, help, lost boats; when delighted they join.

**You found cities** (`Errands.cs`): right click on a free place. **You build in every city of yours**: a won one keeps its houses and gets streets
and buildings of yours around them (`City` with `old`). The bar and the panel are about the city you are looking at.

**Screens:** a click on a city opens its card (`UI/CityCard.cs`): face, reasons, friends and rivals, the three ways, buttons. Over the flag of the
city in view the three ways. Space goes to the last thing that happened.

**Not in this piece:** ending the game when three are left (goals, piece 8); a squad on foot in each city; sounds for crowds.

**Checks:** `CheckCivDeal`, `CheckCivs`, `CheckCivsAlone`, `CheckThreeWays`, `CheckNewCities`; the old ones; `RenderRivalPreviews`.
