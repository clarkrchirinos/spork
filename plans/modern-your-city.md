# Modern war stage, piece 3: the way in, and your city

From `specs/modern-war-stage.md`. The user tries it afterwards.

**The way in.** The war's last card gets a new first button, "Many years later"; the pause panel has the same button once the ending was seen.
Both hand the whole game over (`StageHandoff.StoreModern`) and Continue leads there from then on. The test word `modern` still saves nothing.

**Saving.** `ModernSave` in `SaveData.modern` (version 0: never been there): shells, time of day, the view, and the cities with their streets,
buildings and contentment. It saves itself like the other stages. (Saves at dawn and the three mornings come with losing, piece 5.)

**Your city** (`City`, the same code for the others later):
- The old fire in the middle of a square, the city hall and three of the old huts round it.
- `Streets`: pulled out of the square or a street, one bend at a time, joining what they end at. On dry land, not too steep, not through things.
- `CityBuildings`: the seven one can build, each with its shape. They snap beside the nearest street and face it; the harbour goes to the shore.
  They grow piece by piece in 14 to 26 seconds.
- `CityMoney`: prices, shells a day, contentment. A workshop makes 60 a day and 60 more for each home near it (3 at most), but nobody likes one
  next door. The hall makes 60. Gloomy: half. Half the price comes back when something is taken away.
- `CityTools` and the bar at the bottom: Street, Buildings, Take away. (Vehicles joins the bar in piece 4.)
- `Townsfolk`: a few of your creatures walk about in the streets.

**Not yet:** what the yard, harbour, airfield and tower are for (pieces 4, 5, 7); the opening story (8); the others' cities stay stand-ins (6).

**Checks:** `CheckModernStart`, `CheckCityWork`, `CheckModernSaves`; `CheckHomecoming` for the new card; speed with a full city of yours.
