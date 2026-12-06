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
    /// "det kan jeg ikke finde". 0 = slået fra. Sættes ud fra testsættet i fase 6.
    /// </summary>
    public double MinScore { get; set; } = 0.0;

    /// <summary>Temperatur til modellen, når reasoning effort er "none".</summary>
    public float Temperature { get; set; } = 0f;

    /// <summary>Øvre grænse for svarets længde i tokens.</summary>
    public int MaxOutputTokens { get; set; } = 1500;
}
