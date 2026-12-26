using Plume.Services;
using Xunit;

namespace Plume.Tests;

public class OpenRouterExceptionTests
{
    // Les Réglages s'ouvrent sur la ligne de la clé refusée : chaque service doit dire laquelle c'est.
    [Theory]
    [InlineData(null, "m", false)]
    [InlineData("gsk", "groq/m", true)]
    public async Task CleRefusee_DitLaquelle(string? cleGroq, string modele, bool groq)
    {
        System.Net.Http.HttpClient Refus() => new(new FakeHttpHandler(System.Net.HttpStatusCode.Unauthorized, "no"));
        var erreurs = new[]
        {
            await Assert.ThrowsAsync<OpenRouterException>(() => new TranscriptionService(Refus())
                .TranscribeAsync(new byte[] { 1 }, "m", "sk", cleGroq, null, CancellationToken.None)),
            await Assert.ThrowsAsync<OpenRouterException>(() => new CleanupService(Refus())
                .CleanAsync("x", "p", modele, "sk", cleGroq, null, CancellationToken.None)),
            await Assert.ThrowsAsync<OpenRouterException>(() => new AgentChatService(Refus())
                .AskAsync(new Models.AgentSession(), "q", DateTime.Now, modele, "sk", cleGroq, null, CancellationToken.None)),
        };
        Assert.All(erreurs, e =>
        {
            Assert.True(e.IsUnauthorized);
            Assert.Equal(groq, e.IsGroqKey);
            Assert.Equal(groq ? "Clé Groq invalide." : "Clé OpenRouter invalide.", e.Message);
        });
    }

    [Theory]
    [InlineData(400)]
    [InlineData(404)]
    [InlineData(410)]
    public void StatusHint_ModeleRetire_GuideVersLesReglages(int status)
        => Assert.Contains("Réglages → Connexion et IA", OpenRouterException.StatusHint(status));

    [Fact]
    public void StatusHint_429_ParleDeLaLimite()
        => Assert.Contains("réessaie dans une minute", OpenRouterException.StatusHint(429));

    [Theory]
    [InlineData(401)]
    [InlineData(500)]
    public void StatusHint_AutreStatut_Vide(int status)
        => Assert.Equal("", OpenRouterException.StatusHint(status));

    [Fact]
    public void RawTextFallbackMessage_DitQueLeTexteEstBrutEtPourquoi()
    {
        var raison = "Échec de la correction (404)." + OpenRouterException.StatusHint(404);
        var msg = OpenRouterException.RawTextFallbackMessage(new OpenRouterException(raison));
        Assert.StartsWith("Correction indisponible, texte brut inséré. ", msg);
        Assert.EndsWith(raison, msg);
        Assert.True(msg.Length <= 255); // limite des bulles (TrayIcon.ShowBalloon tronque au-delà)
    }
}
