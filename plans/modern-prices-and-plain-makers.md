# Modern war: the falling car, plain makers, new prices

1. **Opening.** The little car drives over the end of the bench, tips, lands on the floor on its wheels and rolls on a little (Cart shot 4.4 -> 5.6 s). The bed is hidden where it lands.
2. **Plain makers.** The first page of each book and every "+ New" page is the plain body (`Design.Plain`) or one plain room (`HouseDesign.Plain`). The finished designs stay in the code for gifts and checks. A page that can't be built yet opens the maker when clicked.
3. **One body each** for land vehicles and boats (`DesignParts.Offered`). Aircraft keep their four. Other peoples keep all bodies, and so does what a player saved before.
4. **Prices.** Vehicle 2,000, boat 2,500, aircraft 5,000. Home and joy place 250, workshop and tower 500, yard, harbor, airfield and hall 1,000. Parts change the build time instead of the price.
5. **Income.** A workshop makes 500 shells a second times `CityMoney.Pace(content)` (0.4 to 1.6, 1 in the middle), the hall 100.
6. **Everything else in shells** goes up about 40 times to keep its proportion. The other peoples' own purses stay as they were (`CityMoney.Dearer`).
7. **Old games** (`ModernSave.Now = 2`): shells x 40, untouched ready-made pages become plain, own designs stay.

Checks: `CheckPlainDesigns` (new), the car's fall in `CheckModernOpening`, and all others in `CheckModern`.
