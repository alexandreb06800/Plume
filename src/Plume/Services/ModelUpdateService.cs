using System.Globalization;
using System.Text.RegularExpressions;
using Plume.Models;

namespace Plume.Services;

/// <summary>
/// Détecte si un modèle « plus récent » existe dans la même famille, par heuristique
/// nom/version (ex. whisper-large-v3-turbo → whisper-large-v4-turbo).
/// Logique pure, sans réseau : on lui passe les ids bruts renvoyés par l'API Groq.
///
/// Limite assumée : la détection repose sur le nommage régulier d'une famille
/// (mêmes déclinaisons, numéro de version qui monte). Un changement de nommage
/// entre générations (ex. « llama-3.3-70b » → « meta-llama/llama-4-scout ») n'est
/// pas reconnu. Voir roadmap V3.5-I.
/// </summary>
public static class ModelUpdateService
{
    // Un token de version : « v3 », « 3 », « 3.3 », « 3.1.2 »… (un éventuel « v » suivi de nombres séparés par des points).
    // Volontairement strict : « 70b » ou « 120b » (la taille du modèle) n'est PAS une version.
    private static readonly Regex VersionToken = new(@"^v?\d+(\.\d+)*$", RegexOptions.Compiled);

    // Version collée au nom de famille (« qwen3.8 », « k2 ») : lettres, puis version.
    private static readonly Regex GluedVersionToken = new(@"^(?<famille>[a-z]+)(?<version>\d+(\.\d+)*)$", RegexOptions.Compiled);

    /// <summary>
    /// Renvoie les ids plus récents que <paramref name="currentId"/> trouvés dans
    /// <paramref name="availableBareIds"/> (ids Groq bruts), même famille et même déclinaison,
    /// triés du plus récent au moins récent. Le préfixe d'origine (« groq/ », « openai/ ») est conservé.
    /// Ne lève jamais ; renvoie une liste vide en cas d'entrée invalide.
    /// </summary>
    public static IReadOnlyList<string> FindNewer(string currentId, IEnumerable<string> availableBareIds)
    {
        if (string.IsNullOrWhiteSpace(currentId) || availableBareIds is null)
            return Array.Empty<string>();

        var (prefix, bare) = SplitPrefix(currentId.Trim());
        var current = Parse(bare);
        if (current is null) return Array.Empty<string>(); // pas de version comparable → rien à proposer

        var results = new List<(string Id, int[] Version)>();
        foreach (var raw in availableBareIds)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var candidate = Parse(raw.Trim());
            if (candidate is null) continue;
            if (!string.Equals(candidate.Signature, current.Signature, StringComparison.OrdinalIgnoreCase)) continue;
            if (Compare(candidate.Version, current.Version) <= 0) continue; // strictement plus récent uniquement

            results.Add((prefix + raw.Trim(), candidate.Version));
        }

        return results
            .OrderByDescending(r => r.Version, Comparer<int[]>.Create(Compare))
            .Select(r => r.Id)
            .ToList();
    }

    private sealed record Parsed(string Signature, int[] Version);

    /// <summary>Sépare le préfixe fournisseur (« groq/ », « openai/ »…) du nom de modèle.</summary>
    private static (string Prefix, string Bare) SplitPrefix(string id)
    {
        var slash = id.IndexOf('/');
        return slash < 0 ? ("", id) : (id[..(slash + 1)], id[(slash + 1)..]);
    }

    /// <summary>
    /// Décompose un id en (signature, version). La signature est le nom avec le token de version
    /// remplacé par un marqueur, pour que deux ids ne « matchent » que s'ils partagent exactement
    /// les mêmes autres tokens (famille, taille, déclinaison). Null si aucun token de version.
    /// </summary>
    private static Parsed? Parse(string bare)
    {
        var lower = bare.ToLowerInvariant();
        var slash = lower.LastIndexOf('/');
        var org = slash >= 0 ? lower[..(slash + 1)] : ""; // « qwen/ » : même organisation exigée
        var tokens = lower[(slash + 1)..].Split('-', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < tokens.Length; i++)
        {
            string texte, marqueur;
            if (VersionToken.IsMatch(tokens[i])) { texte = tokens[i].TrimStart('v'); marqueur = " "; }
            else if (GluedVersionToken.Match(tokens[i]) is { Success: true } m)
            {
                texte = m.Groups["version"].Value;
                marqueur = m.Groups["famille"].Value + " ";
            }
            else continue;
            if (ParseVersion(texte) is not { } version) continue; // nombre géant (date, empreinte) : pas une version
            tokens[i] = marqueur;
            return new Parsed(org + string.Join('-', tokens), version);
        }
        return null;
    }

    /// <summary>« 3.1 » → [3, 1] ; null si un nombre dépasse la capacité d'un entier.</summary>
    private static int[]? ParseVersion(string texte)
    {
        var parts = texte.Split('.');
        var version = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out version[i])) return null;
        return version;
    }

    /// <summary>Modèles propres à l'assistant vocal (s'il est activé) et aux styles, regroupés par id, avec le
    /// libellé de ce qui les utilise. Ceux qui suivent le modèle de nettoyage global n'y figurent pas.</summary>
    public static IReadOnlyList<(string Id, string UsedBy)> AssistantAndStyleUses(AppConfig config)
    {
        var uses = new List<(string Id, string Label)>();
        if (config.AgentEnabled && !string.IsNullOrWhiteSpace(config.AgentModel))
            uses.Add((config.AgentModel, "assistant vocal"));
        foreach (var s in config.SelectionStyles)
            if (!string.IsNullOrWhiteSpace(s.Model)) uses.Add((s.Model, $"style « {s.Name} »"));

        return uses.GroupBy(u => u.Id).Select(g =>
        {
            var label = string.Join(", ", g.Select(u => u.Label));
            return (g.Key, char.ToUpperInvariant(label[0]) + label[1..]);
        }).ToList();
    }

    /// <summary>Id tel que Groq le liste, pour un modèle configuré. Transcription : tout ce qui suit le premier
    /// « / » (ou l'id entier sans « / »). Nettoyage : l'id sans le préfixe « groq/ », ou null s'il ne passe pas
    /// par Groq (rien à vérifier chez Groq).</summary>
    public static string? GroqBareId(string configuredId, bool isStt)
    {
        if (string.IsNullOrWhiteSpace(configuredId)) return null;
        var id = configuredId.Trim();
        if (isStt)
        {
            var slash = id.IndexOf('/');
            return slash < 0 ? id : id[(slash + 1)..];
        }
        return id.StartsWith(CleanupService.GroqPrefix, StringComparison.OrdinalIgnoreCase)
            ? id[CleanupService.GroqPrefix.Length..] : null;
    }

    /// <summary>Vrai si l'id Groq brut figure dans la liste renvoyée par Groq (comparaison insensible à la casse).</summary>
    public static bool IsAvailable(string bareId, IEnumerable<string> availableIds)
        => availableIds.Any(a => string.Equals(a?.Trim(), bareId.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Compare deux versions composant par composant ; à préfixe égal, la plus longue gagne.</summary>
    private static int Compare(int[] a, int[] b)
    {
        int len = Math.Max(a.Length, b.Length);
        for (int i = 0; i < len; i++)
        {
            int va = i < a.Length ? a[i] : 0;
            int vb = i < b.Length ? b[i] : 0;
            if (va != vb) return va.CompareTo(vb);
        }
        return a.Length.CompareTo(b.Length);
    }
}
