using Plume.Services;
using Xunit;

namespace Plume.Tests;

public class AudioCaptureServiceTests
{
    // Audit du 2026-12-22, n° 14 : un micro enregistré mais débranché reste proposé.
    [Fact]
    public void InputChoices_MicroDebranche_ResteProposeSousSonVraiNom()
    {
        var choices = AudioCaptureService.InputChoices(new[] { "Webcam" }, "Casque");
        Assert.Equal(3, choices.Count);
        Assert.Null(choices[0].Name);
        Assert.Equal(("Webcam", "Webcam"), choices[1]);
        Assert.Equal(("Casque", "Casque (débranché)"), choices[2]);
    }

    [Theory]
    [InlineData("Webcam")]
    [InlineData(null)]
    [InlineData("")]
    public void InputChoices_MicroPresentOuParDefaut_AucuneEntreeEnPlus(string? saved)
        => Assert.Equal(2, AudioCaptureService.InputChoices(new[] { "Webcam" }, saved).Count);
}
