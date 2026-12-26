namespace Plume.Services;

/// <summary>Erreur d'appel Groq ou OpenRouter ; clé refusée (401) : drapeaux pour ouvrir les Réglages sur sa ligne.</summary>
public class OpenRouterException : Exception
{
    public bool IsUnauthorized { get; }
    /// <summary>Clé refusée : vrai si c'est celle de Groq, faux si c'est celle d'OpenRouter.</summary>
    public bool IsGroqKey { get; }
    public OpenRouterException(string message, bool isUnauthorized = false, bool isGroqKey = false) : base(message)
        => (IsUnauthorized, IsGroqKey) = (isUnauthorized, isGroqKey);

    /// <summary>Clé refusée par le fournisseur (401).</summary>
    public static OpenRouterException InvalidKey(bool groq)
        => new($"Clé {(groq ? "Groq" : "OpenRouter")} invalide.", isUnauthorized: true, isGroqKey: groq);

    /// <summary>Complément de message (FR) pour un statut HTTP parlant : 400/404/410 = modèle retiré par le
    /// fournisseur (inévitable sur plusieurs années sans mise à jour de l'app), guidé vers les Réglages où le
    /// modèle se corrige sans réinstallation (saisie libre d'un id + bouton « Vérifier les modèles ») ;
    /// 429 = limite de requêtes. Chaîne vide pour tout autre statut.</summary>
    public static string StatusHint(int statusCode) => statusCode switch
    {
        400 or 404 or 410 => " Le modèle configuré n'existe peut-être plus : ouvre les Réglages → Connexion et IA et vérifie les modèles.",
        429 => " Trop de requêtes pour le moment (limite du fournisseur, fréquente avec une clé gratuite) : réessaie dans une minute.",
        _ => "",
    };

    /// <summary>Bulle affichée quand la correction échoue mais que le texte brut a été inséré quand même.</summary>
    public static string RawTextFallbackMessage(OpenRouterException ex)
        => "Correction indisponible, texte brut inséré. " + ex.Message;
}
