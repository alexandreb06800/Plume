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
        if (_micOpening) { _stopRequestedDuringOpen = true; return; }
        _releaseTimer?.Stop(); // fin de l'écoute : plus besoin de surveiller le relâchement
        _state = State.Working;
        // Échap reste actif pendant le traitement : permet d'annuler la transcription/nettoyage en cours.

        var wav = _audio.Stop();
        if (wav.Length == 0)
        {
            _hotkey.UnregisterEscape();
            if (_mode == Mode.Command && _commandSelection is not null)
            {
                _selection.RestoreClipboard(_commandSelection);
                _commandSelection = null;
            }
            _activeStyle = null;
            _state = State.Idle;
            // Silence sur une vraie durée = micro coupé ou mauvais périphérique : le dire. Un appui bref ou
            // accidentel (moins d'une seconde) reste muet.
            if (_micLost) ReportError("Micro déconnecté : rien n'a été capté.");
            else if (_audio.LastStopWasLongSilence) ReportError(NothingHeard);
            else SetVisual(DictationVisual.Idle);
            return;
        }
        if (_micLost) _tray.ShowBalloon("Plume", "Micro déconnecté : Plume transcrit ce qui a été capté.");

        if (_mode == Mode.Agent) { await ProcessAgent(wav); return; }
        if (_mode == Mode.Command) { await ProcessCommand(wav); return; }
        await ProcessDictation(wav);
    }

    /// <summary>Collage échoué : dit pourquoi et où récupérer le texte (LastText).</summary>
    private void ReportPasteFailure(PasteResult result)
        => ReportError(InsertionService.FailureReason(result)
                     + " Récupère-le via « Copier le dernier message » (menu de la pastille ou de l'icône Plume).");

    private async Task ProcessDictation(byte[] wav)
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
            var raw = await _stt.TranscribeAsync(wav, cfg.SttModel, apiKey, groqKey, cfg.Vocabulary, cts.Token, TranscriptionService.TimeoutFor(wav.Length));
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
                _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Nettoyage — erreur", $"{ex.GetType().Name} : {ex.Message}");
            }
            var voieClean = cfg.CleanupModel.StartsWith(CleanupService.GroqPrefix, StringComparison.OrdinalIgnoreCase)
                ? "Groq direct" : "OpenRouter";
            LogTiming($"Nettoyage : {sw.ElapsedMilliseconds} ms ({voieClean}, {cfg.CleanupModel})");
            _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Nettoyage", $"{sw.ElapsedMilliseconds} ms ({voieClean}, {cfg.CleanupModel})");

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
                    if (cleanupError.IsUnauthorized) OpenSettingsRequested?.Invoke();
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
                    DailyUsageService.RecordDictation(today, words);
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
            ReportError(ex.Message);
            if (ex.IsUnauthorized) OpenSettingsRequested?.Invoke();
            _ = _diagLog.Log(cfg.DiagnosticsLogEnabled, "Dictée — erreur", $"{ex.GetType().Name} : {ex.Message}");
        }
        catch (Exception ex)
        {
            ReportError("Une erreur est survenue, réessaie.");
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
