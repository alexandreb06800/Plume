using Xunit;

namespace Plume.Tests;

public class TrayIconTests
{
    [Fact]
    public void WindowParameters_FenetreOrdinaireEtInvisible()
    {
        // Une fenêtre message-only (parent -3) ne reçoit pas « TaskbarCreated » : l'icône ne reviendrait pas.
        const int WS_VISIBLE = 0x10000000;
        var p = TrayIcon.WindowParameters();
        Assert.Equal(IntPtr.Zero, p.ParentWindow);
        Assert.Equal(0, p.WindowStyle & WS_VISIBLE);
    }
}
