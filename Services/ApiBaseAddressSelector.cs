namespace PantryPal.Services;

// picks which api web address the app talks to
// normally the real one on azure, but a debug build can point at a copy running on your computer

public static class ApiBaseAddressSelector
{
    // the real api on azure, used unless a debug address is set
    public const string ReleaseApiBaseAddress =
    "https://pantrypal-api-frgrbrbjcccbh3gn.westus-01.azurewebsites.net/";

    // gives back the address to use
    // debugOverride comes from the PANTRYPAL_API_BASE_URL setting, see MauiProgram
    public static Uri Select(
        bool isDebug,
        string platform,
        string? debugOverride = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(platform);

        // only debug builds can use a different address
        if (isDebug && !string.IsNullOrWhiteSpace(debugOverride))
        {
            var overrideAddress = ParseBaseAddress(debugOverride);
            if (string.Equals(platform, "Android", StringComparison.OrdinalIgnoreCase) &&
                overrideAddress.IsLoopback)
            {
                // on the android emulator localhost means the emulator itself
                // 10.0.2.2 is how the emulator reaches your computer instead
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

    // checks the debug address is a real http or https link, throws an error if not
    // also makes sure it ends with / so "api/..." gets added on correctly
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
