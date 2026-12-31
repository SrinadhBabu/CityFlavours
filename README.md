# City Flavours (Beta) • 0.2.5

Follow a meal across your city, from a restaurant pickup to a resident’s home or a hotel. Watch delivery platforms compete on price, discounts and estimated travel time. See which orders arrive, which run late and why others get cancelled.

## Start here
Use a separate test save. Disable any local copy of City Flavours before enabling this code mod. Load a populated city, unpause and click the draggable City Flavours button. The simulation needs eligible households, staffed meal producers and available couriers. It may take time to find a match.

## Inside the dashboard
- Market, Companies and Offers show prices, promotions, market share, ratings and platform finances.
- Orders lets you filter late trips, inspect a route and follow a moving courier. Drivers shows travel status and estimated earnings. Restaurants shows staffing and workload.
- Tourism tracks eligible hotel households. Districts groups active and late orders by destination.
- Reviews, Activity and History show customer feedback, cancellation reasons, hourly arrivals and the latest 100 receipts.
- Settings lets you pause new orders, change vehicle checks, toggle live payments and Chirper, or reset the launcher.

## What counts as a delivery?
Preview is the default. Arrivals include preview trips. Paid meals count only verified live transfers. Preview trips can still change citizen travel and reserve a household car.

With live payments enabled, new orders require restaurant stock and funded accounts. The mod checks both trip stages and the presence of the customer and courier at the destination. At handoff it deducts one restaurant meal, adds one generic household resource unit and checks the account changes. There is no physical parcel or eating animation. Saving retains resource and money changes. Loading resets session statistics.

## Beta limitations
The game chooses routes. Couriers need access to a personal car or bicycle. The default vehicle check requires observed vehicle movement after pickup. Walk-only deliveries and missed short rides can be cancelled. There is no company fleet. Work trips and customers leaving can interrupt deliveries. Weather uses the game’s citywide climate.

This build has passed offline tests. In-game compatibility remains unverified. Keep your original save. To revert, disable the mod and reload the original save.

## Feedback
Please report your game version, mod version, other simulation mods, order number and the Activity message. A screenshot of the order or receipt helps reproduce issues. Remove personal details from logs.

## Building and reviewing
The DLL is compiled from Mod.cs and Market.cs. See BUILD.txt for the .NET 8 build and test steps. The csproj runs offline checks only. Use your own game libraries. No game binaries are distributed here. No third-party runtime dependencies are bundled.
