using Xunit;

namespace Plume.Tests;

public class DictationControllerTests
{
    [Theory]
    [InlineData(false, 0x20u, true)]  // bascule, lancée au raccourci
    [InlineData(false, 0u, true)]     // bascule, lancée au double-clic
    [InlineData(true, 0x20u, false)]  // maintien : l'arrêt se fait au relâchement
    [InlineData(true, 0u, true)]      // maintien, lancée au double-clic ou par le menu
    public void PressStopsListening_SelonModeEtOrigine(bool maintien, uint vk, bool attendu)
        => Assert.Equal(attendu, DictationController.PressStopsListening(maintien, vk));
}
