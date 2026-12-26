using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using Plume.Models;
using Plume.Services;
using Xunit;

namespace Plume.Tests;

/// <summary>« Réessayer la dernière dictée » : vrai DictationController, faux serveur, faux collage. Aucun micro,
/// aucune icône, aucun Ctrl+V, et des réglages dans un dossier temporaire.</summary>
public class RetryDictationTests
{
    private static readonly byte[] Wav = { 1, 2, 3, 4 };
    private static readonly IntPtr Cible = new(42);

    /// <summary>Faux serveur : la transcription suit <see cref="Stt"/>, la correction renvoie un texte fixe.</summary>
    private sealed class Serveur : HttpMessageHandler
    {
        public Func<CancellationToken, Task<HttpResponseMessage>> Stt = _ => Echec();
        public readonly List<byte[]> Audios = new();

        public static Task<HttpResponseMessage> Echec(HttpStatusCode code = HttpStatusCode.TooManyRequests)
            => Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent("{}") });

        public static Task<HttpResponseMessage> Texte(string texte)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{{\"text\":\"{texte}\"}}") });

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsolutePath;
            if (url.EndsWith("/audio/transcriptions", StringComparison.Ordinal))
            {
                var fichier = ((MultipartFormDataContent)request.Content!).First();
                Audios.Add(await fichier.ReadAsByteArrayAsync(ct));
                return await Stt(ct);
            }
            var corps = url.EndsWith("/chat/completions", StringComparison.Ordinal)
                ? "{\"choices\":[{\"message\":{\"content\":\"Bonjour.\"},\"finish_reason\":\"stop\"}]}" : "{}";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(corps) };
        }
    }

    private sealed class FauxCollage : InsertionService
    {
        public readonly List<(string Texte, IntPtr Fenetre)> Colles = new();
        public override PasteResult Paste(string text, IntPtr targetWindow)
        {
            Colles.Add((text, targetWindow));
            return PasteResult.Pasted;
        }
    }

    private sealed class FauxRaccourcis : HotkeyService
    {
        public bool EchapActif;
        public override void RegisterEscape() => EchapActif = true;
        public override void UnregisterEscape() => EchapActif = false;
    }

    private sealed class Banc
    {
        public readonly Serveur Serveur = new();
        public readonly FauxCollage Collage = new();
        public readonly FauxRaccourcis Raccourcis = new();
        public readonly List<string> Bulles = new();
        public readonly AppConfig Config = new() { GroqApiKey = "cle-de-test", CleanupModel = "groq/modele", DictationPrompt = "p" };
        public required DictationController Controleur;

        /// <summary>Au repos : rien en cours, Échap rendu aux autres programmes.</summary>
        public void VerifieAuRepos()
        {
            Assert.False(Controleur.IsBusy);
            Assert.False(Raccourcis.EchapActif);
        }
    }

    /// <summary>Exécute le scénario sur un thread d'interface (STA, avec Dispatcher), comme dans Plume.</summary>
    private static void SurThreadUi(Func<Task> scenario)
    {
        Exception? erreur = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(async () =>
            {
                try { await scenario(); }
                catch (Exception ex) { erreur = ex; }
                finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "scénario bloqué");
        if (erreur is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(erreur).Throw();
    }

    private static void AvecBanc(Func<Banc, Task> scenario) => SurThreadUi(async () =>
    {
        var dossier = Path.Combine(Path.GetTempPath(), "plume-test-" + Guid.NewGuid().ToString("N"));
        var banc = new Banc { Controleur = null! };
        banc.Controleur = new DictationController(new ConfigService(dossier), () => banc.Config,
            (_, message) => banc.Bulles.Add(message), banc.Raccourcis, banc.Collage, banc.Serveur);
        try { await scenario(banc); }
        finally
        {
            banc.Controleur.Dispose();
            banc.Raccourcis.Dispose();
            await Task.Delay(100); // statistiques écrites en tâche de fond
            try { Directory.Delete(dossier, recursive: true); } catch { /* jamais créé, ou encore occupé */ }
        }
    });

    [Fact]
    public void EchecPuisReessayer_InsereLeTexteEtOublieLAudio() => AvecBanc(async b =>
    {
        Assert.False(b.Controleur.CanRetryDictation); // rien à renvoyer au départ
        await b.Controleur.ProcessDictation(Wav);

        Assert.Empty(b.Collage.Colles);
        Assert.True(b.Controleur.CanRetryDictation);
        Assert.Contains("« Réessayer la dernière dictée »", Assert.Single(b.Bulles));
        Assert.True(b.Bulles[0].Length <= 255, "bulle coupée par Windows");

        b.Serveur.Stt = _ => Serveur.Texte("bonjour");
        await b.Controleur.RetryLastDictation(Cible);

        Assert.Equal(("Bonjour.", Cible), Assert.Single(b.Collage.Colles));
        Assert.Equal(new[] { Wav, Wav }, b.Serveur.Audios); // le même audio, renvoyé tel quel
        Assert.False(b.Controleur.CanRetryDictation);
        b.VerifieAuRepos();
    });

    [Fact]
    public void DicteeReussie_NeGardeRien() => AvecBanc(async b =>
    {
        b.Serveur.Stt = _ => Serveur.Texte("bonjour");
        await b.Controleur.ProcessDictation(Wav);
        Assert.False(b.Controleur.CanRetryDictation);
    });

    [Fact]
    public void RienEntendu_NeGardeRien() => AvecBanc(async b =>
    {
        b.Serveur.Stt = _ => Serveur.Texte(""); // transcription réussie mais vide : la renvoyer ne changerait rien
        await b.Controleur.ProcessDictation(Wav);
        Assert.False(b.Controleur.CanRetryDictation);
        Assert.DoesNotContain("Réessayer la dernière", Assert.Single(b.Bulles));
    });

    [Fact]
    public void SecondEchec_LAudioResteEtLEtatEstLibre() => AvecBanc(async b =>
    {
        b.Serveur.Stt = _ => throw new HttpRequestException("pas de réseau");
        await b.Controleur.ProcessDictation(Wav);
        await b.Controleur.RetryLastDictation(Cible);

        Assert.Equal(2, b.Bulles.Count);
        b.VerifieAuRepos();
        Assert.True(b.Controleur.CanRetryDictation);

        b.Serveur.Stt = _ => Serveur.Texte("bonjour");
        await b.Controleur.RetryLastDictation(Cible);
        Assert.Single(b.Collage.Colles);
        Assert.False(b.Controleur.CanRetryDictation);
    });

    [Fact]
    public void EchapPendantLEssai_RienNEstColleEtOnPeutRecommencer() => AvecBanc(async b =>
    {
        await b.Controleur.ProcessDictation(Wav);
        b.Serveur.Stt = async ct => { await Task.Delay(Timeout.Infinite, ct); return null!; };

        var essai = b.Controleur.RetryLastDictation(Cible);
        Assert.True(b.Controleur.IsBusy);
        Assert.True(b.Raccourcis.EchapActif);
        Assert.False(b.Controleur.CanRetryDictation); // pas proposé pendant l'essai
        await b.Controleur.RetryLastDictation(Cible);  // second clic : ignoré
        b.Controleur.Cancel();
        await essai;

        Assert.Empty(b.Collage.Colles);
        Assert.Equal(2, b.Serveur.Audios.Count);
        b.VerifieAuRepos();
        Assert.True(b.Controleur.CanRetryDictation);
    });

    [Fact]
    public void CleRetireeEntreTemps_MessageEtAudioGarde() => AvecBanc(async b =>
    {
        await b.Controleur.ProcessDictation(Wav);
        b.Config.CleanupModel = "openai/x"; // passe par OpenRouter, dont la clé manque
        if (Environment.GetEnvironmentVariable("OPENROUTER_API_KEY") is { Length: > 0 }) return;
        await b.Controleur.RetryLastDictation(Cible);
        Assert.Single(b.Serveur.Audios); // rien n'est parti
        b.VerifieAuRepos();
        Assert.True(b.Controleur.CanRetryDictation);
    });

    [Fact]
    public void FailedDictation_OublieApresLeDelai() => SurThreadUi(async () =>
    {
        Assert.Equal(TimeSpan.FromMinutes(10), FailedDictation.Lifetime);
        var garde = new FailedDictation(TimeSpan.FromMilliseconds(100));
        var audio = Garder(garde);
        Assert.NotNull(garde.Wav);
        await Task.Delay(400);
        // Sans relire Wav : c'est bien le minuteur qui a libéré l'audio, pas la lecture.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(audio.IsAlive);
        Assert.Null(garde.Wav);
    });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Garder(FailedDictation garde)
    {
        var wav = new byte[1000];
        garde.Keep(wav);
        return new WeakReference(wav);
    }
}
