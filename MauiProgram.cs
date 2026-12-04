using Microsoft.Extensions.Logging;
using Microsoft.Maui.Devices;
using PantryPal.PageViews;
using PantryPal.Services;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Views;

namespace PantryPal;

// Configures the MAUI application, platform-specific API address, and services
// injected into the app's pages.
public static class MauiProgram
{
    // Builds and returns the configured MAUI application.
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkitMediaElement(isAndroidForegroundServiceEnabled: false)
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
			const bool isDebug = true;
			var debugApiOverride = Environment.GetEnvironmentVariable(
				"PANTRYPAL_API_BASE_URL");
#else
			const bool isDebug = false;
			string? debugApiOverride = null;
#endif
			// Debug builds may override the deployed API for local development.
			var apiBaseAddress = ApiBaseAddressSelector.Select(
				isDebug,
				DeviceInfo.Platform.ToString(),
				debugApiOverride);
			// Share the API configuration across pages; transient page registrations
			// keep view state separate, while one Shell owns the app's tab navigation.
			builder.Services.AddSingleton(serviceProvider =>
				new RecipeApiService(
					apiBaseAddress,
					serviceProvider.GetRequiredService<ILogger<RecipeApiService>>()));
			// A shared favorite service also shares the lock protecting its JSON file.
			builder.Services.AddSingleton<FavoriteService>();
			builder.Services.AddTransient<PantryView>();
			builder.Services.AddTransient<RecipesView>();
			builder.Services.AddTransient<FavoritesView>();
			builder.Services.AddSingleton<AppShell>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		var app = builder.Build();
#if DEBUG
		app.Services.GetRequiredService<ILoggerFactory>()
			.CreateLogger(nameof(MauiProgram))
			.LogInformation(
				"Selected API base address: {ApiBaseAddress}. " +
				"PANTRYPAL_API_BASE_URL override: {OverrideStatus}.",
				apiBaseAddress,
				string.IsNullOrWhiteSpace(debugApiOverride) ? "not set" : "set");
#endif
		return app;
	}
}
