using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Plume.Models;

namespace Plume.Services;

/// <summary>Charge et sauvegarde la config dans %APPDATA%\Plume\config.json.</summary>
public class ConfigService
{
    private readonly string _dir;
    private readonly object _saveLock = new();
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public ConfigService() : this(DefaultDir()) { }

    /// <summary>Constructeur testable avec dossier explicite.</summary>
    public ConfigService(string dir) => _dir = dir;

    private static string DefaultDir() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Plume");

    public string ConfigPath => Path.Combine(_dir, "config.json");

    /// <summary>Agrégats journaliers, à côté de config.json (voir <see cref="DailyUsageService"/>).</summary>
    public string DailyUsagePath => Path.Combine(_dir, "usage-daily.json");

    /// <summary>Copie faite au dernier <see cref="Load"/> d'un config.json illisible (JSON cassé), sinon null.</summary>
    public string? RecoveryBackupPath { get; private set; }

    /// <summary>Vrai si config.json existe mais n'a pas pu être lu (occupé par un antivirus, une
    /// synchronisation…), ou s'il est cassé et impossible à copier : <see cref="Save"/> ne fait alors plus rien
    /// jusqu'au redémarrage.</summary>
    public bool SavesSuspended { get; private set; }

    // Clés chiffrées que Windows n'a pas su déchiffrer au dernier Load : réécrites telles quelles par Save tant
    // qu'aucune nouvelle clé n'est saisie.
    private string? _unreadableOpenRouterKey;
    private string? _unreadableGroqKey;

    /// <summary>Message FR si une clé enregistrée n'a pas pu être déchiffrée au dernier <see cref="Load"/>, sinon null.</summary>
    public string? UnreadableKeyMessage
    {
        get
        {
            var noms = (_unreadableGroqKey, _unreadableOpenRouterKey) switch
            {
                (null, null) => null,
                (_, null) => "Clé Groq illisible",
                (null, _) => "Clé OpenRouter illisible",
                _ => "Clés Groq et OpenRouter illisibles"
            };
            return noms is null ? null : noms + " sur ce PC : à ressaisir dans les Réglages (Connexion et IA).";
        }
    }

    public AppConfig Load()
    {
        RecoveryBackupPath = null;
        SavesSuspended = false;
        var cfg = AppConfig.CreateDefault();
        bool? legacyCleanup = null;
        string? json = null;
        try
        {
            if (File.Exists(ConfigPath)) json = ReadTextWithRetry(ConfigPath);
        }
        catch
        {
            // Fichier occupé : son contenu est sans doute sain. Défauts en mémoire seulement, jamais sur le disque.
            SavesSuspended = true;
        }

        if (json is not null)
        {
            try
            {
                cfg = JsonSerializer.Deserialize<AppConfig>(json, JsonOpts) ?? throw new JsonException("config.json vide");
                legacyCleanup = ReadLegacyCleanupEnabled(json);
            }
            catch
            {
                // JSON cassé : on repart des défauts, jamais de crash.
                cfg = AppConfig.CreateDefault();
                KeepUnreadableCopy();
            }
        }

        cfg.OpenRouterApiKey = Unprotect(cfg.OpenRouterApiKey, out _unreadableOpenRouterKey);
        cfg.GroqApiKey = Unprotect(cfg.GroqApiKey, out _unreadableGroqKey);
        RemoveNullEntries(cfg);
        StyleService.Normalize(cfg, legacyCleanup);
        MigrateRetiredModels(cfg);
        MigrateBadgePosition(cfg);
        return cfg;
    }

    private const int ReadAttempts = 5;
    private const int ReadRetryDelayMs = 100;

    /// <summary>Lit un fichier en réessayant s'il est occupé (5 essais, 0,4 s au pire ; aucun délai si le premier
    /// réussit). Lève la dernière exception si le fichier reste occupé.</summary>
    internal static string ReadTextWithRetry(string path)
    {
        for (int essai = 1; ; essai++)
        {
            try { return File.ReadAllText(path); }
            catch (Exception ex) when (essai < ReadAttempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(ReadRetryDelayMs);
            }
        }
    }

    /// <summary>Retire les listes et éléments <c>null</c> d'un config.json modifié à la main : ils feraient échouer
    /// la suite du chargement, puis la dictée.</summary>
    private static void RemoveNullEntries(AppConfig cfg)
    {
        (cfg.SelectionStyles ??= new()).RemoveAll(s => s is null);
        (cfg.Profiles ??= new()).RemoveAll(p => p is null);
        (cfg.Vocabulary ??= new()).RemoveAll(v => v is null);
        (cfg.Replacements ??= new()).RemoveAll(r => r is null);
        cfg.BadgePositions ??= new();
        foreach (var ecran in cfg.BadgePositions.Where(p => p.Value is null).Select(p => p.Key).ToList())
            cfg.BadgePositions.Remove(ecran);
        if (cfg.Hotkey is not null) (cfg.Hotkey.Modifiers ??= new()).RemoveAll(m => m is null);
        if (cfg.AgentHotkey is not null) (cfg.AgentHotkey.Modifiers ??= new()).RemoveAll(m => m is null);
    }

    /// <summary>Garde une copie du config.json illisible avant que les défauts ne l'écrasent (la première
    /// sauvegarde venue, ex. les statistiques après la dictée suivante, effacerait sinon styles, vocabulaire et
    /// règles). Si la copie échoue (disque plein, fichier verrouillé), les sauvegardes sont suspendues jusqu'au
    /// redémarrage : l'original ne doit jamais être écrasé par des défauts.</summary>
    private void KeepUnreadableCopy()
    {
        try
        {
            var copy = Path.Combine(_dir,
                "config.illisible-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".json");
            File.Copy(ConfigPath, copy, overwrite: true);
            RecoveryBackupPath = copy;
        }
        catch { SavesSuspended = true; }
    }

    /// <summary>Remplace les modèles retirés par leur fournisseur (404 constaté) par leur successeur : réglage
    /// global, assistant et modèle propre à chaque style. Migration statique au chargement, pas une bascule
    /// sur erreur (routage statique). Un modèle personnalisé n'est jamais touché.</summary>
    private static void MigrateRetiredModels(AppConfig cfg)
    {
        cfg.CleanupModel = ModelCatalog.ReplacementFor(cfg.CleanupModel) ?? cfg.CleanupModel;
        if (cfg.AgentModel is not null) cfg.AgentModel = ModelCatalog.ReplacementFor(cfg.AgentModel) ?? cfg.AgentModel;
        foreach (var style in cfg.SelectionStyles)
            if (style.Model is not null) style.Model = ModelCatalog.ReplacementFor(style.Model) ?? style.Model;
    }

    /// <summary>V8-H1 : déchiffre une clé API stockée (préfixe <c>enc:</c>). Une valeur sans préfixe est
    /// une ancienne config en clair (migration transparente) et est retournée telle quelle. Un blob
    /// illisible (autre machine/profil Windows, ou corrompu) rend la clé considérée absente — jamais de crash —
    /// et ressort dans <paramref name="unreadable"/> pour ne pas être effacé du disque.</summary>
    private static string? Unprotect(string? stored, out string? unreadable)
    {
        unreadable = null;
        if (stored is null || !stored.StartsWith("enc:", StringComparison.Ordinal)) return stored;
        try
        {
            var bytes = Convert.FromBase64String(stored["enc:".Length..]);
            var clear = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(clear);
        }
        catch
        {
            unreadable = stored;
            return null;
        }
    }

    /// <summary>V8-H1 : chiffre une clé API pour le stockage (portée utilisateur Windows, DPAPI).</summary>
    private static string? Protect(string? clear)
    {
        if (string.IsNullOrEmpty(clear)) return clear;
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(clear), null, DataProtectionScope.CurrentUser);
        return "enc:" + Convert.ToBase64String(bytes);
    }

    /// <summary>Migration V8-J : l'ancien champ unique <see cref="AppConfig.BadgePosition"/> devient une
    /// entrée de <see cref="AppConfig.BadgePositions"/> pour l'écran principal, puis est mis à null
    /// (ne sera plus jamais réécrit une fois migré).</summary>
    private static void MigrateBadgePosition(AppConfig cfg)
    {
        if (cfg.BadgePosition is null) return;
        var primaryId = Win32Screens.Primary()?.DeviceName;
        if (string.IsNullOrEmpty(primaryId)) return; // écran principal indéterminable : on retentera au prochain lancement
        if (!cfg.BadgePositions.ContainsKey(primaryId))
            cfg.BadgePositions[primaryId] = cfg.BadgePosition;
        cfg.BadgePosition = null;
    }

    /// <summary>Lit de façon tolérante l'ancien champ « cleanupEnabled » (V2.5) pour la migration des profils.</summary>
    private static bool? ReadLegacyCleanupEnabled(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("cleanupEnabled", out var v)
                && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False))
                return v.GetBoolean();
        }
        catch { /* ignore : pas de champ legacy */ }
        return null;
    }

    /// <summary>Comme <see cref="Save"/>, sans jamais lever : faux si rien n'a été écrit (sauvegardes suspendues,
    /// disque plein, fichier verrouillé), pour que l'écran puisse le dire.</summary>
    public bool TrySave(AppConfig config)
    {
        if (SavesSuspended) return false;
        try { Save(config); return true; }
        catch { return false; }
    }

    public void Save(AppConfig config)
    {
        // Le fichier d'origine, illisible et non copié, ne doit jamais être écrasé par des défauts.
        if (SavesSuspended) return;
        lock (_saveLock)
        {
            Directory.CreateDirectory(_dir);
            var json = JsonSerializer.Serialize(config, JsonOpts);
            // V8-H1 : les clés API sont chiffrées sur disque ; l'objet en mémoire (config) n'est jamais
            // muté, les services qui le tiennent continuent de voir les clés en clair.
            var node = JsonNode.Parse(json)!.AsObject();
            node["openRouterApiKey"] = string.IsNullOrEmpty(config.OpenRouterApiKey) ? _unreadableOpenRouterKey : Protect(config.OpenRouterApiKey);
            node["groqApiKey"] = string.IsNullOrEmpty(config.GroqApiKey) ? _unreadableGroqKey : Protect(config.GroqApiKey);
            // Écriture atomique : jamais de config.json tronqué si le process est tué en pleine écriture
            // (Load repartirait silencieusement des défauts, clés API comprises).
            var tmp = ConfigPath + ".tmp";
            File.WriteAllText(tmp, node.ToJsonString(JsonOpts));
            File.Move(tmp, ConfigPath, overwrite: true);
        }
    }

    /// <summary>Clé API : config d'abord, sinon variable d'env OPENROUTER_API_KEY.</summary>
    public string? ResolveApiKey(AppConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.OpenRouterApiKey)) return config.OpenRouterApiKey;
        var env = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
        return string.IsNullOrWhiteSpace(env) ? null : env;
    }

    /// <summary>Clé Groq (transcription rapide) : config d'abord, sinon variable d'env GROQ_API_KEY ; null si absente.</summary>
    public string? ResolveGroqKey(AppConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.GroqApiKey)) return config.GroqApiKey;
        var env = Environment.GetEnvironmentVariable("GROQ_API_KEY");
        return string.IsNullOrWhiteSpace(env) ? null : env;
    }

    /// <summary>Modèle de nettoyage garanti utilisable avec les clés disponibles. Sans clé OpenRouter,
    /// un modèle non préfixé « groq/ » (ex. le défaut openai/gpt-4o-mini) bloquerait la dictée dès
    /// MissingKeyMessage — cas typique : onboarding où seule la clé Groq du guide a été saisie.
    /// Renvoie alors le premier modèle Groq du catalogue ; sinon le modèle inchangé. Pur et testable
    /// (la présence des clés est résolue par l'appelant).</summary>
    public static string CleanupModelUtilisable(string cleanupModel, bool hasOpenRouterKey)
    {
        if (hasOpenRouterKey) return cleanupModel;
        if (cleanupModel.StartsWith(CleanupService.GroqPrefix, StringComparison.OrdinalIgnoreCase)) return cleanupModel;
        return ModelCatalog.DefaultGroqCleanupId;
    }

    /// <summary>Message d'erreur FR si une clé nécessaire au flux manque, sinon null. Règles de routage
    /// (statiques, voir TranscriptionService/CleanupService) : la STT passe par Groq si une clé Groq est
    /// présente, sinon par OpenRouter ; le nettoyage passe par Groq si le modèle est préfixé « groq/ »,
    /// sinon par OpenRouter. Une configuration 100 % Groq ne doit PAS exiger de clé OpenRouter.</summary>
    public string? MissingKeyMessage(AppConfig config, string cleanupModel)
    {
        bool hasOpenRouter = ResolveApiKey(config) is not null;
        bool hasGroq = ResolveGroqKey(config) is not null;
        bool cleanupOnGroq = cleanupModel.StartsWith(CleanupService.GroqPrefix, StringComparison.OrdinalIgnoreCase);

        if (!hasGroq && !hasOpenRouter)
            return "Renseigne une clé API (Groq ou OpenRouter) dans les Réglages (Connexion et IA).";
        if (cleanupOnGroq && !hasGroq)
            return "Le modèle choisi tourne sur Groq : renseigne ta clé Groq dans les Réglages (Connexion et IA).";
        if (!cleanupOnGroq && !hasOpenRouter)
            return "Le modèle choisi passe par OpenRouter : renseigne ta clé OpenRouter dans les Réglages (Connexion et IA).";
        return null;
    }

    /// <summary>Indication affichée dans les Réglages, sous le modèle de nettoyage, quand la clé de son
    /// fournisseur manque — pour la demander au moment du choix, pas à l'échec de la dictée suivante.
    /// Null si le modèle est utilisable tel quel. Même routage que <see cref="MissingKeyMessage"/>.</summary>
    public string? CleanupKeyHint(AppConfig config, string cleanupModel)
    {
        bool cleanupOnGroq = cleanupModel.StartsWith(CleanupService.GroqPrefix, StringComparison.OrdinalIgnoreCase);
        if (cleanupOnGroq)
            return ResolveGroqKey(config) is null ? "Ce modèle tourne sur Groq : renseigne ta clé Groq ci-dessus." : null;
        return ResolveApiKey(config) is null ? "Ce modèle passe par OpenRouter : renseigne ta clé OpenRouter ci-dessus." : null;
    }
}
