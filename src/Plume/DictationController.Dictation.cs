using Plume.Services;

namespace Plume;

/// <summary>Flux de dictée classique : arrêt de l'écoute, dispatch selon le mode, puis
/// transcription → nettoyage → règles de remplacement → insertion pour la dictée elle-même.</summary>
public partial class DictationController
{
    private async void StopAndProcess()
    {
        if (_state != State.Listening) return;
        // Micro encore en cours d'ouverture (2e appui très rapide) : reporter le traitement à OnMicOpened,
        // _audio n'est pas encore prête à être arrêtée (accès concurrent avec le thread d'ouverture).
        if (_micOpening) { _stopRequestedDuringOpen = true; ExplainSlowMic(); return; }
        _releaseTimer?.Stop(); // fin de l'écoute : plus besoin de surveiller le relâchement
        _state = State.Working;
        // Échap reste actif pendant le traitement : permet d'annuler la transcription/nettoyage en cours.

        var wav = _audio.Stop();
        if (wav.Length == 0)
        {
            _hotkey.UnregisterEscape();
            _commandSelection = null;
            _activeStyle = null;
            _state = State.Idle;
            // Silence sur une vraie durée = micro coupé ou mauvais périphérique : le dire. Un appui bref ou
            // accidentel (moins d'une seconde) reste muet.
            if (_micLost) ReportError("Micro déconnecté : rien n'a été capté.");
            else if (_audio.LastStopWasLongSilence) ReportError(NothingHeard);
            else SetVisual(DictationVisual.Idle);
            return;
        }
        if (_micLost) _notify("Plume", "Micro déconnecté : Plume transcrit ce qui a été capté.");

        if (_mode == Mode.Agent) { await ProcessAgent(wav); return; }
        if (_mode == Mode.Command) { await ProcessCommand(wav); return; }
        await ProcessDictation(wav);
    }

    /// <summary>Collage échoué : dit pourquoi et où récupérer le texte (LastText).</summary>
    private void ReportPasteFailure(PasteResult result)
        => ReportError(InsertionService.FailureReason(result)
                     + " Récupère-le via « Copier le dernier texte » (menu de la pastille ou de l'icône Plume).");

    /// <summary>« Réessayer la dernière dictée » : renvoie l'audio gardé après un échec de transcription. Le texte ira
    /// dans <paramref name="target"/>, la fenêtre active au moment du choix (aucune : celle active à la fin).
    /// Si l'essai échoue ou est annulé (Échap), l'audio reste disponible jusqu'à son échéance.</summary>
    public async Task RetryLastDictation(IntPtr target)
    {
        if (_state != State.Idle) return;
        if (_failed.Wav is not { } wav)
        {
            ReportError("L'audio de la dernière dictée n'est plus gardé : dicte de nouveau."); // échéance passée, menu ouvert
            return;
        }
        var cfg = _getConfig();
        if (_configService.MissingKeyMessage(cfg, cfg.CleanupModel) is string keyErr) { ReportError(keyErr); return; }

        _sessionId++; // un micro encore en cours d'ouverture (dictée annulée) se refermera sans toucher à cet essai
        _mode = Mode.Dictation;
        _activeStyle = null;
        _targetWindow = target;
        _targetAtEnd = target == IntPtr.Zero;
        _hotkey.RegisterEscape();
        _state = State.Working;
        await ProcessDictation(wav, retry: true);
    }

    /// <summary>Message d'échec, suivi du moyen de renvoyer la dictée si son audio est gardé.</summary>
    private string WithRetryHint(string message) => _failed.Wav is null ? message
        : message + " « Réessayer la dernière dictée » est dans le menu de Plume.";

    internal async Task ProcessDictation(byte[] wav, bool retry = false)
    {
        int session = _sessionId; // ce flux continue la session en cours ; Cancel() l'invalidera
        var cfg = _getConfig();
        var apiKey = _configService.ResolveApiKey(cfg) ?? ""; // vide si flux 100 % Groq (jamais utilisé alors)
        var groqKey = _configService.ResolveGroqKey(cfg); // utilisée pour la STT et le nettoyage « groq/… »
        var cts = _cts = new CancellationTokenSource(); // capture locale : jamais relu depuis le champ après un await

        try
        {
            SetVisual(DictationVisual.Processing);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string raw;
            try { raw = await _stt.TranscribeAsync(wav, cfg.SttModel, apiKey, groqKey, cfg.Vocabulary, cts.Token, TranscriptionService.TimeoutFor(wav.Length)); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Nouvel essai raté : ne pas regarder l'audio, son échéance de 10 minutes court depuis la dictée.
                if (!retry && session == _sessionId) _failed.Keep(wav);
                throw;
            }
            if (session == _sessionId) _failed.Forget(); // transcrit : l'audio ne sert plus
            var voie = string.IsNullOrWhiteSpace(groqKey) ? "OpenRouter" : "Groq direct";
            LogTiming($"Transcription : {sw.ElapsedMilliseconds} ms ({wav.Length / 1024} Ko, {voie}, {cfg.SttModel})");
            _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Transcription", $"{sw.ElapsedMilliseconds} ms ({voie}, {cfg.SttModel})");

            // Whisper peut renvoyer une chaîne vide sur un souffle/bruit : sans cette garde, elle partirait
            // quand même au nettoyage, qui peut alors inventer du contenu à partir de rien.
            if (string.IsNullOrWhiteSpace(raw))
            {
                ReportError(NothingHeard);
                return;
            }

            string finalText = raw;
            OpenRouterException? cleanupError = null; // échec du nettoyage : signalé après le collage du texte brut
            sw.Restart();
            try { finalText = await _cleanup.CleanAsync(raw, cfg.DictationPrompt, cfg.CleanupModel, apiKey, groqKey, cfg.Vocabulary, cts.Token, CleanupTimeout, temperature: cfg.DictationTemperature); }
            catch (OpenRouterException ex)
            {
                finalText = raw;
                cleanupError = ex;
                _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Correction — erreur", $"{ex.GetType().Name} : {ex.Message}");
            }
            var voieClean = cfg.CleanupModel.StartsWith(CleanupService.GroqPrefix, StringComparison.OrdinalIgnoreCase)
                ? "Groq direct" : "OpenRouter";
            LogTiming($"Correction : {sw.ElapsedMilliseconds} ms ({voieClean}, {cfg.CleanupModel})");
            _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Correction", $"{sw.ElapsedMilliseconds} ms ({voieClean}, {cfg.CleanupModel})");

            // Espaces parasites en fin de ligne (listes mises en forme par le nettoyage).
            finalText = ReplacementService.TrimLineEnds(finalText);

            // Commandes vocales de saut de ligne (« à la ligne », « nouveau paragraphe »…), avant les remplacements.
            if (cfg.LineBreakCommandsEnabled) finalText = ReplacementService.ApplyLineBreaks(finalText);

            // Substitutions exactes du dictionnaire, après le nettoyage.
            finalText = ReplacementService.Apply(finalText, cfg.Replacements);

            SetVisual(DictationVisual.Idle);
            if (finalText.Length == 0)
            {
                // Seules les règles peuvent vider le texte ici ; le dernier message copiable reste le précédent.
                ReportError("Une règle de remplacement a vidé le texte : rien à insérer.");
                return;
            }
            LastText = finalText; // mémoire seule : alimente « Copier le dernier texte »
            var target = _targetAtEnd ? AppWindowFinder.Current() : _targetWindow;
            // Lancée depuis l'icône et aucune application ouverte : ne pas envoyer Ctrl+V dans le vide.
            var pasted = _targetAtEnd && target == IntPtr.Zero ? PasteResult.TargetLost : _insertion.Paste(finalText, target);
            if (pasted == PasteResult.Pasted)
            {
                // Top sonore « insertion réussie » (V8-K), dictée classique uniquement ; absent si le nettoyage a
                // échoué (texte brut inséré) : la pastille rouge et la bulle prennent le relais.
                if (cleanupError is null && cfg.TickSoundsEnabled) TickSoundService.Play(cfg.EndTickSound);
                if (cleanupError is not null)
                {
                    ReportError(OpenRouterException.RawTextFallbackMessage(cleanupError));
                    if (cleanupError.IsUnauthorized) KeyRefused?.Invoke(cleanupError.IsGroqKey);
                }

                // Statistiques : compteurs cumulés en mémoire (thread UI), écritures disque en tâche de fond
                // (sérialisation + chiffrement DPAPI + écriture atomique : le thread UI ne s'y bloque plus).
                // Le verrou de ConfigService.Save garantit l'intégrité du fichier ; en mémoire, dernier écrivain gagne (au pire une dictée perdue sur course rare, jamais de corruption).
                int words = UsageStatsService.CountWords(finalText);
                cfg.Stats.DictationCount++;
                cfg.Stats.WordCount += words;
                var today = DateTime.Today;
                _ = Task.Run(() =>
                {
                    try { _configService.Save(cfg); } catch { /* jamais de crash sur l'écriture des stats */ }
                    // Agrégat journalier (fichier séparé, jamais lu au démarrage)
                    DailyUsageService.RecordDictation(today, words, _configService.DailyUsagePath);
                });
            }
            else
            {
                // Presse-papiers verrouillé, fenêtre cible fermée… : le texte reste récupérable en mémoire
                // (LastText, menu tray) mais rien n'a été collé — sans ce message, l'échec passait
                // totalement inaperçu (la dictée semblait avoir marché).
                ReportPasteFailure(pasted);
            }
        }
        catch (OperationCanceledException) { SetVisual(DictationVisual.Idle); }
        catch (OpenRouterException ex)
        {
            ReportError(WithRetryHint(ex.Message));
            if (ex.IsUnauthorized) KeyRefused?.Invoke(ex.IsGroqKey);
            _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Dictée — erreur", $"{ex.GetType().Name} : {ex.Message}");
        }
        catch (Exception ex)
        {
            ReportError(WithRetryHint("Une erreur est survenue, réessaie."));
            _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Dictée — erreur", $"{ex.GetType().Name} : {ex.Message}");
        }
        finally
        {
            // Uniquement si aucune session plus récente n'a pris le relais : sinon on écraserait l'état
            // (Échap, style, écoute en cours) de la nouvelle session avec la fin tardive de l'ancienne.
            if (session == _sessionId)
            {
                _hotkey.UnregisterEscape(); // fin du traitement : Échap n'a plus à annuler
                _activeStyle = null;
                _state = State.Idle;
            }
            // Décorrélé du test de session ci-dessus : si une session plus récente a déjà installé son propre
            // _cts, ne pas l'écraser (Cancel() de la nouvelle session ne l'annulerait plus). Sinon (personne
            // n'a pris le relais), le remettre à null pour qu'un futur Cancel() ne retombe pas sur ce cts-ci,
            // déjà disposé juste après.
            if (_cts == cts) _cts = null;
            cts.Dispose();
        }
    }
}
