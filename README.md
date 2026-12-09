# PantryPal

This application allows you to cook using the ingredients in your kitchen. It
identifies recipes you can cook, and provides AI-generated recipe information.
Developed by Devin Chalmers, Grant Hoffman, Roman Blazhko and Joey Perkowski.

## Download

See the
[Releases page](https://github.com/RalseiDarkness/PantryPal/releases) to
download the most recent version.

- Windows (64-bit): Unzip the Windows download and launch
  `PantryPal.exe`. If prompted by SmartScreen, click More info then Run
  anyway. As the application is not signed, this is expected behaviour.
- Apple Silicon Mac: Unzip the Mac download and launch
  `PantryPal.app`. macOS may flag that the app has been created by an
  unknown developer.

Internet access is required to search for ingredients and to obtain recipes and
their AI information. No account is needed.

## Features

- My Pantry: Ingredients can be searched (with auto-complete functionality) and
  brands, prices and dates can also be noted. The number of ingredients in your
  pantry is displayed in a tab badge.
- Find Recipes: As soon as this tab is opened, recipes are automatically
  searched for. Recipes that can be cooked immediately are prioritised. Cards
  either state Ready to cook! or specify ingredients still required. Common
  cooking ingredients such as salt, pepper, oil and water are not flagged as
  missing. Additionally, similar ingredient names are recognised (such as
  'chicken breast’ and 'chicken breasts’).
- Recipe information: This includes what ingredients are and are not present,
  alongside AI-generated content comprising summary, origin, meal type, potential
  allergens and alternative ingredients. Please verify the ingredients in
  recipes if you have allergies as AI information may not always be accurate.
- Cooking guidance and a recipe source website link.
- A star can be clicked to favourite a recipe.

## Privacy

Pantry and favourite data is stored locally. Only ingredient names are shared
with the PantryPal API for recipe searching. Brand, price and date
information remains on your computer.

## Database interaction

Whilst the MAUI application does not ever directly access Azure SQL, it
interacts with the live PantryPal API (`Services/RecipeApiService.cs`)
which in turn accesses the database.

1. My Pantry (`PageViews/PantryView`): Entering 2 or more characters
   causes a search (`GET /api/ingredients/search`) of the database for
   ingredients. Selected ingredients are stored locally within `pantry.json`.
2. Find Recipes (`PageViews/RecipesView`): For every ingredient in your
   pantry, the system translates this into corresponding database ingredient IDs.
   Similar names (for example singular and plural versions) are recognised
   (`Models/IngredientNames.cs`). These are then passed to
   `POST /api/recipes/recommendations`. The API generates a list of at most 100
   SQL-matched recipes and groups them by AI-assessed complexity. Common
   ingredients are then removed from each recipe's ‘still required’ list, and
   recipes are ordered by the number of ingredients still required.
3. Recipe detail (`PageViews/RecipeDetailView`): Initially, SQL-based recipe
   information is displayed. Further, the application requests comprehensive
   AI recipe analysis via `POST /api/recipes/{recipeId}/analysis`. Successful
   analyses are cached for one hour per recipe and per combination of pantry
   ingredients.

Both Debug and Release builds default to accessing the live API
(`Services/ApiBaseAddressSelector.cs`). To make a Debug build access a local
version of the API, define `PANTRYPAL_API_BASE_URL` within the Debug application
process (for example `http://localhost:5222/`). On Android emulators, the
`localhost` address is replaced with `10.0.2.2` so that the emulator can
communicate with your computer. For real hardware, either a LAN or live API
address can be used. Mobile device specific overrides for API addresses are not
included in this stage. The API service is registered via MAUI dependency
injection. Centralised API address selection occurs.

## Local Windows testing

Install the .NET 10 SDK and MAUI workload (Visual Studio with the .NET MAUI
workload and Windows App SDK is suggested). Within VS Code, also install the
.NET MAUI extension and define a Windows debug target.

1. To independently run the API:

   ```powershell
   dotnet run --project .\PantryPal.Api\PantryPal.Api.csproj --launch-profile http
   ```

   Its `http` launch profile uses port 5222. If using VS Code F5, there is no
   need to manually execute this command as the `PantryPal: Windows Desktop`
   configuration will automatically initiate the API task.
2. Within Visual Studio, designate PantryPal as the startup project and then
   run the Windows Machine target. Alternatively, within VS Code, run the
   Windows MAUI debug target. The application can additionally be compiled
   using:

   ```powershell
   dotnet build .\PantryPal.csproj -f net10.0-windows10.0.19041.0
   ```

3. Enter ingredients in My Pantry (type 2 or more characters to view database
   suggestions). Next, open Find Recipes to automatically search for recipes.
   See [PantryPal.Api.http](./PantryPal.Api/PantryPal.Api.http) for sample API
   requests. Execute `dotnet test PantryPal.Tests` to run application tests.

## Release compilation

The .NET SDK and workload versions are locked in `global.json`. If a compilation
error states that a workload version could not be found, execute
`dotnet workload restore` in an administrator terminal.

Prior to compiling for release, increment `ApplicationDisplayVersion` and
`ApplicationVersion` within `PantryPal.csproj`. Platform-specific release
information is already defined within the project file.

- Windows (on Windows): Compiles a standalone `PantryPal.exe`.
- Mac (on Mac with Xcode): Compiles an Apple Silicon `PantryPal.app`. Package
  this for release.

```powershell
dotnet publish .\PantryPal.csproj -f net10.0-windows10.0.19041.0 -c Release -o publish\win
```

```bash
dotnet publish PantryPal.csproj -f net10.0-maccatalyst -c Release
```

The app icon is derived from `Resources/AppIcon` (white chef hat on an orange
background) and the phone splash screen from `Resources/Splash`.

## Testing

Compile the API using `dotnet build PantryPal.Api/PantryPal.Api.csproj`. Compile
the Windows MAUI target on Windows using the aforementioned command. Confirm
that `GET /health/database` functions correctly. Then manually test auto-complete
and recommendations functionality using the API `.http` file. Note that a
successful compilation does not guarantee that Azure credentials, firewall
access, database schema and Foundry deployment are all correctly configured –
these must be tested within an active environment.
