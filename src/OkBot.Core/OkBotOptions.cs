using AiToolkit.Contracts;

namespace OkBot.Core;

/// <summary>
/// Indstillinger for OkBot, læst fra sektionen "OkBot" i appsettings.json.
/// </summary>
/// <remarks>
/// Hemmeligheder (API-nøgle og database-password) hører ikke hjemme her.
/// De ligger i user secrets lokalt og i miljøvariabler i drift.
/// </remarks>
public class OkBotOptions
{
    /// <summary>Navnet på konfigurationssektionen.</summary>
    public const string Section = "OkBot";

    /// <summary>Modellen, der skriver forklaringen, fx "gpt-6-luna".</summary>
    public string ChatModel { get; set; } = "gpt-6-luna";

    /// <summary>Modellen, der laver embeddings. Skal passe til vector(1536) i db/schema.sql.</summary>
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";

    /// <summary>Hvor mange chunks hybrid search sender videre til modellen.</summary>
    public int TopK { get; set; } = 4;

    /// <summary>
    /// Laveste cosinus-lighed mellem spørgsmålet og den nærmeste chunk. Er den lavere, svarer OkBot
    /// "det kan jeg ikke finde". 0 = slået fra. Den bliver på 0: tærsklen kan ikke skille spørgsmål, der ikke står
    /// i cirkulæret, fra hverdagssprog, så afvisningen kommer fra prompten (ai-beslutninger 3.6).
    /// </summary>
    public double MinScore { get; set; } = 0.0;

    /// <summary>Gengive, ikke ræsonnere: None (ai-beslutninger 4.5). Eksperiment 4 sætter den til Low.</summary>
    public ReasoningEffort ReasoningEffort { get; set; } = ReasoningEffort.None;

    /// <summary>
    /// Temperatur til modellen. Bruges kun, når <see cref="ReasoningEffort"/> er None, fordi modellen ikke tager
    /// temperatur ved andre værdier (ai-beslutninger 4.5, eksperiment 4).
    /// </summary>
    public float Temperature { get; set; } = 0f;

    /// <summary>Om prompten har de tre few-shot eksempler med (ai-beslutninger 4.4). Eksperiment 3 slår dem fra.</summary>
    public bool BrugFewShot { get; set; } = true;

    /// <summary>Øvre grænse for svarets længde i tokens.</summary>
    public int MaxOutputTokens { get; set; } = 1500;
}
