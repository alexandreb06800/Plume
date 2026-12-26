using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows.Controls;
using System.Windows.Threading;
using Plume.Models;
using Plume.Services;
using Plume.Views;
using Xunit;

namespace Plume.Tests;

/// <summary>Ticket 012 : micro qui ne répond jamais, modèle ajouté à la main, fenêtre ouverte en administrateur.
/// Vrai DictationController, faux micro, faux réseau : ni micro, ni Ctrl+C, ni Ctrl+V.
/// Exécutés à part : le micro bloqué occupe un fil du pool, dont d'autres tests attendent une réponse rapide.</summary>
[Collection(nameof(SolidityTests))]
[CollectionDefinition(nameof(SolidityTests), DisableParallelization = true)]
public class SolidityTests
{
    private const string ModelePerso = "groq/mon/modele-perso";

    /// <summary>Micro dont l'ouverture ne se termine pas tant que le test ne l'a pas libérée.</summary>
    private sealed class MicroBloque : AudioCaptureService
    {
        public readonly ManualResetEventSlim Libere = new(false);
        public int Ouvertures;
        internal override bool TryStart(string? deviceName, int maxSeconds, out string? error)
        {
            Interlocked.Increment(ref Ouvertures);
            Libere.Wait(TimeSpan.FromSeconds(15));
            error = null;
            return false;
        }
    }

    private sealed class ReseauMuet : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
    }

    private sealed class FenetreAdmin : InsertionService
    {
        public override bool IsBlockedByElevation(IntPtr window) => true;
        public override PasteResult Paste(string text, IntPtr targetWindow) => PasteResult.TargetElevated;
    }

    private sealed class RaccourcisMuets : HotkeyService
    {
        public override void RegisterEscape() { }
        public override void UnregisterEscape() { }
    }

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

    private static void AvecMicroBloque(string mode, TimeSpan delai,
        Func<DictationController, MicroBloque, List<string>, List<DictationVisual>, Task> scenario) => SurThreadUi(async () =>
    {
        var config = new AppConfig { GroqApiKey = "cle-de-test", CleanupModel = "groq/modele", DictationMode = mode };
        var bulles = new List<string>();
        var visuels = new List<DictationVisual>();
        var micro = new MicroBloque();
        using var raccourcis = new RaccourcisMuets();
        var controleur = new DictationController(new ConfigService(DossierTemporaire()), () => config,
            (_, message) => bulles.Add(message), raccourcis, new FenetreAdmin(), new ReseauMuet(), micro) { SlowMicDelay = delai };
        controleur.VisualChanged += visuels.Add;
        try { await scenario(controleur, micro, bulles, visuels); }
        finally { micro.Libere.Set(); controleur.Dispose(); }
    });

    private static string DossierTemporaire() => Path.Combine(Path.GetTempPath(), "plume-test-" + Guid.NewGuid().ToString("N"));

    private static async Task Attendre(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }

    private static readonly SelectionStyle Ecrit = new() { Id = "ecrit", Name = "Écrit", Prompt = "p" };
    private static readonly SelectionStyle AvecVoix = new() { Id = "voix", Name = "Voix", Prompt = "p", WithVoice = true };

    // --- Point 1 ---

    [Fact]
    public void MicroBloque_ApresEchap_ChaqueAppuiEstExpliqueSansSecondeCapture() => AvecMicroBloque("toggle", TimeSpan.Zero, async (c, micro, bulles, visuels) =>
    {
        c.ToggleDictation(0x20);
        await Attendre(() => micro.Ouvertures == 1);
        c.Cancel();
        Assert.Empty(bulles);

        c.ToggleDictation(0x20);
        c.StartAgent(0x41);
        c.ApplyStyle(AvecVoix, new IntPtr(42));

        Assert.Equal(3, bulles.Count);
        Assert.All(bulles, b => Assert.Contains("Le micro n'a pas fini de s'ouvrir", b));
        Assert.All(bulles, b => Assert.True(b.Length <= 255, "bulle coupée par Windows"));
        Assert.Equal(DictationVisual.Error, visuels[^1]);
        Assert.False(c.IsBusy);
        await Task.Delay(50);
        Assert.Equal(1, micro.Ouvertures); // jamais de seconde capture
    });

    [Theory]
    [InlineData("toggle")]
    [InlineData("hold")]
    public void MicroBloque_PendantLEcoute_LAppuiEstExpliqueEtLeSpinnerReste(string mode) => AvecMicroBloque(mode, TimeSpan.Zero, async (c, micro, bulles, visuels) =>
    {
        c.ToggleDictation(0x20);
        await Attendre(() => micro.Ouvertures == 1);

        c.ToggleDictation(0x20);
        c.StartAgent(0x41); // autre mode : n'arrête pas la dictée, mais dit pourquoi rien ne se passe
        c.StopListening();  // clic sur la pastille

        Assert.Equal(3, bulles.Count);
        Assert.All(bulles, b => Assert.Contains("Le micro ne répond pas encore", b));
        Assert.All(bulles, b => Assert.True(b.Length <= 255, "bulle coupée par Windows"));
        Assert.Equal(new[] { DictationVisual.Processing }, visuels);
        Assert.True(c.IsListening);
        Assert.Equal(1, micro.Ouvertures);
        c.Cancel();
    });

    [Fact]
    public void OuvertureNormale_SecondAppuiRapide_ResteMuet() => AvecMicroBloque("toggle", TimeSpan.FromSeconds(30), async (c, micro, bulles, _) =>
    {
        c.ToggleDictation(0x20);
        await Attendre(() => micro.Ouvertures == 1);
        c.ToggleDictation(0x20);
        Assert.Empty(bulles);
        c.Cancel();
    });

    // --- Point 2 ---

    private static T SurSta<T>(Func<T> lire)
    {
        T resultat = default!;
        SurThreadUi(() => { resultat = lire(); return Task.CompletedTask; });
        return resultat;
    }

    [Fact]
    public void ModelePersonnalise_SurvitALEnregistrementDesReglages()
    {
        var dossier = DossierTemporaire();
        try
        {
            var service = new ConfigService(dossier);
            var config = new AppConfig { AgentModel = ModelePerso };
            config.SelectionStyles.Add(new SelectionStyle { Id = "s", Name = "S", Prompt = "p", Model = ModelePerso });

            // Même chemin que l'assistant (BuildConfigFromUi) et que l'éditeur de style (ApplyEdit).
            config.AgentModel = SurSta(() => ParLaListe(config.AgentModel));
            var style = config.SelectionStyles[^1];
            Assert.Null(StyleService.ApplyEdit(style, "S", "autre prompt", null, false, 0.3, SurSta(() => ParLaListe(style.Model))));
            Assert.True(service.TrySave(config));

            var relue = new ConfigService(dossier).Load();
            Assert.Equal(ModelePerso, relue.AgentModel);
            Assert.Equal(ModelePerso, relue.SelectionStyles.Single(s => s.Id == "s").Model);
        }
        finally { try { Directory.Delete(dossier, recursive: true); } catch { /* jamais créé */ } }
    }

    private static string? ParLaListe(string? id)
    {
        var liste = new ComboBox();
        SettingsWindow.ShowModel(liste, id);
        return SettingsWindow.ChosenModel(liste);
    }

    [Fact]
    public void ModelePersonnalise_ParDefautPermetDeLAbandonner()
        => Assert.Null(SurSta(() =>
        {
            var liste = new ComboBox();
            SettingsWindow.ShowModel(liste, ModelePerso);
            liste.SelectedIndex = 0;
            return SettingsWindow.ChosenModel(liste);
        }));

    [Fact]
    public void ListeDesStyles_LeModelePersonnaliseNePassePasAuStyleSuivant()
    {
        var (choisi, libelles) = SurSta(() =>
        {
            var liste = new ComboBox();
            SettingsWindow.ShowModel(liste, ModelePerso);
            SettingsWindow.ShowModel(liste, null);
            return (SettingsWindow.ChosenModel(liste), liste.Items.Cast<object>().Select(i => i.ToString()!).ToList());
        });
        Assert.Null(choisi);
        Assert.DoesNotContain(libelles, l => l.Contains("personnalisé"));
    }

    [Fact]
    public void Choices_CatalogueInchangeEtEntreePersonnaliseeEnDernier()
    {
        var sans = ModelCatalog.Choices(null);
        Assert.Null(sans[0].Id);
        Assert.Equal("Par défaut (modèle de correction)", sans[0].ToString());
        Assert.Equal(ModelCatalog.Cleanup.Select(m => m.Id), sans.Skip(1).Select(c => c.Id!));

        Assert.Equal(sans, ModelCatalog.Choices(ModelCatalog.Cleanup[0].Id)); // connu : pas de doublon
        Assert.Equal(sans, ModelCatalog.Choices("  "));

        var avec = ModelCatalog.Choices(ModelePerso);
        Assert.Equal(sans.Count + 1, avec.Count);
        Assert.Equal(new ModelChoice(ModelePerso, ModelePerso + " (personnalisé)"), avec[^1]);
    }

    // --- Point 3 ---

    [Fact]
    public void FenetreAdministrateur_LeStyleDitLaVraieRaison() => AvecMicroBloque("toggle", TimeSpan.Zero, async (c, _, bulles, _) =>
    {
        c.ApplyStyle(Ecrit, new IntPtr(42));
        await Attendre(() => !c.IsBusy);
        var bulle = Assert.Single(bulles);
        Assert.Contains("administrateur", bulle);
        Assert.DoesNotContain("Aucun texte", bulle);
    });

    [Fact]
    public void IsBlockedByElevation_SansFenetre_Faux()
        => Assert.False(new InsertionService().IsBlockedByElevation(IntPtr.Zero));
}
