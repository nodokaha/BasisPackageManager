using BasisPM.Core.Services;
using Xunit;

namespace BasisPM.Core.Tests;

public sealed class UnityHubServiceTests
{
    [Fact]
    public void IsLicenseActivationFailure_detects_unity_batchmode_license_errors()
    {
        const string log = """
            BatchMode: Unity has not been activated with a valid License. Could be a new activation or renewal.
            Cancelling DisplayDialog: Failed to activate/update license Missing or bad username or password.
            """;

        Assert.True(UnityHubService.IsLicenseActivationFailure(log));
    }

    [Fact]
    public void IsLicenseActivationFailure_ignores_non_license_errors()
    {
        Assert.False(UnityHubService.IsLicenseActivationFailure("Compiler error CS1002: ; expected"));
    }
}
