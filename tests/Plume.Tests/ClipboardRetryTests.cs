using Plume.Models;
using Xunit;

namespace Plume.Tests;

public class ClipboardRetryTests
{
    [Fact]
    public void WithRetry_SuccesImmediat_UneSeuleExecution()
    {
        int appels = 0;
        ClipboardSnapshot.WithRetry(() => appels++);
        Assert.Equal(1, appels);
    }

    [Fact]
    public void WithRetry_EchecPuisSucces_ReessaieEtReussit()
    {
        int appels = 0;
        ClipboardSnapshot.WithRetry(() =>
        {
            appels++;
            if (appels < 3) throw new InvalidOperationException("presse-papiers occupé");
        });
        Assert.Equal(3, appels);
    }

    [Fact]
    public void WithRetry_EchecPersistant_RelaieLaDerniereException()
    {
        int appels = 0;
        Assert.Throws<InvalidOperationException>(() =>
            ClipboardSnapshot.WithRetry(() => { appels++; throw new InvalidOperationException(); }));
        Assert.Equal(3, appels);
    }

    [Fact]
    public void WithRetry_EchecLent_NeRecommencePas()
    {
        // WPF attend déjà ~1 s en interne sur un presse-papiers verrouillé : pas de 2e essai.
        int appels = 0;
        Assert.Throws<InvalidOperationException>(() => ClipboardSnapshot.WithRetry(() =>
        {
            appels++;
            Thread.Sleep(ClipboardSnapshot.MaxWaitMs + 50);
            throw new InvalidOperationException();
        }));
        Assert.Equal(1, appels);
    }

    [Fact]
    public void WaitUntil_LibreToutDeSuite_UnSeulEssai()
    {
        int essais = 0;
        Assert.True(ClipboardSnapshot.WaitUntil(() => { essais++; return true; }, 0));
        Assert.Equal(1, essais);
    }

    [Fact]
    public void WaitUntil_LibereEnCoursDeRoute_Reussit()
    {
        int essais = 0;
        Assert.True(ClipboardSnapshot.WaitUntil(() => ++essais == 3, 5000));
    }

    [Fact]
    public void WaitUntil_ToujoursVerrouille_RenonceApresLeDelai()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Assert.False(ClipboardSnapshot.WaitUntil(() => false, 60));
        Assert.InRange(sw.ElapsedMilliseconds, 60, 1000);
    }
}
