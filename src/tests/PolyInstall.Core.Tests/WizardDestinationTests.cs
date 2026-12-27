using PolyInstall.Hosting;

namespace PolyInstall.Core.Tests;

public class WizardDestinationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryValidate_ShouldRejectEmptyDestination_WhenPathIsMissing(string? destination)
    {
        WizardDestination.TryValidate(destination, out var error).Must().BeFalse();
        error.Must().Be(WizardDestination.EmptyMessage);
    }

    [Fact]
    public void TryValidate_ShouldAcceptFolder_WhenPathIsPresent()
    {
        WizardDestination.TryValidate("C:/Apps/SampleApp", out var error).Must().BeTrue();
        error.Must().Be("");
    }
}
