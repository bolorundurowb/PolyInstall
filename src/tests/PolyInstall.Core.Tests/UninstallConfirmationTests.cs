using PolyInstall.Install;

namespace PolyInstall.Core.Tests;

public class UninstallConfirmationTests
{
    [Fact]
    public void Caption_ShouldUseProductName_WhenDisplayNameIsPresent()
    {
        UninstallConfirmation.Caption("SampleApp").Must().Be("SampleApp");
    }

    [Fact]
    public void Message_ShouldAskBeforeRemovingTheProduct_WhenDisplayNameIsPresent()
    {
        UninstallConfirmation.Message("SampleApp")
            .Must().Be("Are you sure you want to remove SampleApp from this computer?");
    }

    [Fact]
    public void Message_ShouldUseFallbackName_WhenDisplayNameIsBlank()
    {
        UninstallConfirmation.Caption("  ").Must().Be("Uninstall");
        UninstallConfirmation.Message("").Must().Contain("this application");
    }
}
