namespace PantryPal.Services;

// Selects the API host for the app's build configuration and runtime platform.
// Debug overrides allow local physical-device testing without changing code.

public static class ApiBaseAddressSelector
{
    // Deployed API used by default in every build configuration.
    public const string ReleaseApiBaseAddress =
    "https://pantrypal-api-frgrbrbjcccbh3gn.westus-01.azurewebsites.net/";

    // Returns a validated Debug override or the deployed API.
    public static Uri Select(
        bool isDebug,
        string platform,
        string? debugOverride = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(platform);

        if (isDebug && !string.IsNullOrWhiteSpace(debugOverride))
        {
            var overrideAddress = ParseBaseAddress(debugOverride);
            if (string.Equals(platform, "Android", StringComparison.OrdinalIgnoreCase) &&
                overrideAddress.IsLoopback)
            {
                // Android's emulator has its own loopback; 10.0.2.2 routes back to
                // the development machine where a local API is listening.
                var emulatorAddress = new UriBuilder(overrideAddress)
                {
                    Host = "10.0.2.2"
                };
                return emulatorAddress.Uri;
            }

            return overrideAddress;
        }

        return new Uri(ReleaseApiBaseAddress);
    }

    // Validates a Debug API URL and normalizes it for resolving relative endpoint paths.
    private static Uri ParseBaseAddress(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var address) ||
            (address.Scheme != Uri.UriSchemeHttp &&
             address.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(address.Query) ||
            !string.IsNullOrEmpty(address.Fragment))
        {
            throw new ArgumentException(
                "The Debug API base address must be an absolute HTTP or HTTPS URL.",
                nameof(value));
        }

        return new Uri(address.AbsoluteUri.TrimEnd('/') + "/");
    }
}
