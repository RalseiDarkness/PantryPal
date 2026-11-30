using PantryPal.Services;

namespace PantryPal.Tests;

/// Verifies deployed defaults and explicit local API overrides.
public class ApiBaseAddressSelectorTests
{
    [Theory]
    [InlineData(true, "WinUI")]
    [InlineData(true, "MacCatalyst")]
    [InlineData(true, "Android")]
    [InlineData(true, "iOS")]
    [InlineData(false, "WinUI")]
    [InlineData(false, "Android")]
    public void Select_UsesDeployedApiByDefault(
        bool isDebug,
        string platform)
    {
        var address = ApiBaseAddressSelector.Select(isDebug, platform);

        Assert.Equal(
            ApiBaseAddressSelector.ReleaseApiBaseAddress,
            address.AbsoluteUri);
    }

    [Fact]
    public void Select_UsesDebugOverrideAndNormalizesTrailingSlash()
    {
        var address = ApiBaseAddressSelector.Select(
            isDebug: true,
            platform: "Android",
            debugOverride: "http://192.168.1.25:5222");

        Assert.Equal(new Uri("http://192.168.1.25:5222/"), address);
    }

    [Theory]
    [InlineData("http://localhost:5222", "http://10.0.2.2:5222/")]
    [InlineData("http://127.0.0.1:5222", "http://10.0.2.2:5222/")]
    public void Select_MapsAndroidLoopbackOverrideToEmulatorHost(
        string overrideAddress,
        string expected)
    {
        var address = ApiBaseAddressSelector.Select(
            isDebug: true,
            platform: "Android",
            debugOverride: overrideAddress);

        Assert.Equal(new Uri(expected), address);
    }

    [Fact]
    public void Select_UsesDeployedApiForReleaseAndIgnoresDebugOverride()
    {
        var address = ApiBaseAddressSelector.Select(
            isDebug: false,
            platform: "WinUI",
            debugOverride: "http://localhost:5222/");

        Assert.Equal(
            ApiBaseAddressSelector.ReleaseApiBaseAddress,
            address.AbsoluteUri);
    }

    [Theory]
    [InlineData("not a URL")]
    [InlineData("ftp://pantrypal.example/")]
    [InlineData("http://localhost:5222/api?query=value")]
    public void Select_RejectsInvalidDebugOverride(string overrideAddress)
    {
        Assert.Throws<ArgumentException>(() =>
            ApiBaseAddressSelector.Select(
                isDebug: true,
                platform: "WinUI",
                debugOverride: overrideAddress));
    }
}
