using System.Text.Json;
using AiToolkit.Builders;
using AiToolkit.Contracts;
using OkBot.Core.Chunking;
using OkBot.Core.Soegning;

namespace OkBot.Core.Generering;

/// <summary>Bottens svar på ét spørgsmål.</summary>
/// <param name="Citater">De chunks, modellen pegede på, citeret ordret. Tom ved en afvisning.</param>
/// <param name="Forklaring">Modellens forklaring. Null ved en afvisning.</param>
/// <param name="Eksempel">Et eksempel med tal og betingelser fra citaterne. Null, hvis der ikke er et meningsfuldt.</param>
/// <param name="Soegning">Søgeresultatet, som konteksten blev bygget af.</param>
/// <param name="Kald">Model, tokens og tid. Null, hvis modellen ikke blev spurgt, fordi søgningen intet fandt.</param>
/// <param name="SelvstaendigtSpoergsmaal">
/// Opfølgningen skrevet om, som der blev søgt på (ADR 0005). Null, hvis spørgsmålet ikke var en opfølgning.
/// </param>
public sealed record Svar(
    IReadOnlyList<Chunk> Citater,
    string? Forklaring,
    string? Eksempel,
    Soegeresultat Soegning,
    AiResult? Kald,
    string? SelvstaendigtSpoergsmaal = null)
{
    /// <summary>Den faste afvisning. Koden skriver den, ikke modellen, så den aldrig bliver til et gæt (ADR 0004).</summary>
    public const string Afvisningstekst = "Det kan jeg ikke finde i cirkulæret.";

    /// <summary>Står under hvert svar, også afvisninger: botten fortolker ikke, det gør TR og HR.</summary>
    public const string SpoergTrHr = "Spørg din tillidsrepræsentant (TR) eller HR, hvis du er i tvivl om, hvad der gælder for dig.";

    /// <summary>En afvisning er et svar uden citater.</summary>
    public bool Afvist => Citater.Count == 0;
}

/// <summary>Én tur i en samtale: det selvstændige spørgsmål, der blev søgt på, og svaret (ADR 0005).</summary>
public sealed record Tur(string Spoergsmaal, Svar Svar);

/// <summary>Svarer på et spørgsmål ud fra cirkulæret (ADR 0004). En opfølgning skrives først om (ADR 0005).</summary>
public class RagService(IAiService ai, Soeger soeger, OkBotOptions options)
{
    /// <summary>Hvor mange af samtalens sidste ture omskrivningen ser. Et kvalificeret gæt (ADR 0005).</summary>
    public const int SamtaleTure = 3;

    // Modellens JSON: kilde-id'er (1 til k), forklaring og valgfrit eksempel.
    private sealed record ModelSvar(List<int> Kilder, string? Forklaring, string? Eksempel);

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <param name="spørgsmål">Brugerens spørgsmål, som brugeren skrev det.</param>
    /// <param name="samtale">De tidligere ture. Tom eller null ved samtalens første spørgsmål.</param>
    public async Task<Svar> SvarAsync(string spørgsmål, IReadOnlyList<Tur>? samtale = null, CancellationToken ct = default)
    {
        // En opfølgning skrives om til et selvstændigt spørgsmål, og det er det, der søges og svares på (ADR 0005).
        // Svarkaldet ser ikke samtalen, så forklaringen kun kan bygge på citaterne under den.
        string? selvstaendigt = samtale is { Count: > 0 } ? await OmskrivAsync(spørgsmål, samtale, ct) : null;
        spørgsmål = selvstaendigt ?? spørgsmål;

        Soegeresultat soegning = await soeger.SoegAsync(spørgsmål);

        // Har tærsklen afvist søgningen, er der ingen kontekst at svare ud fra. Så spørges modellen ikke.
        if (soegning.Fundne.Count == 0)
            return new Svar([], null, null, soegning, null, selvstaendigt);

        // Gengive, ikke ræsonnere: effort None og lav temperatur giver samme svar på samme spørgsmål (ai-beslutninger 4.5).
        var prompt = new PromptBuilder(options.ChatModel)
            .WithInstructions(RagPrompt.Instruktioner)
            .WithReasoningEffort(options.ReasoningEffort)
            .WithMaxOutputTokens(options.MaxOutputTokens);
        // Modellen tager kun temperatur ved effort None. Ved Low bruges modellens standard (eksperiment 4).
        if (options.ReasoningEffort == ReasoningEffort.None)
            prompt.WithTemperature(options.Temperature);
        // Few-shot kan slås fra, så eksperiment 3 kan måle, hvad eksemplerne gør.
        if (options.BrugFewShot)
            foreach (var (bruger, model) in RagPrompt.FewShot)
                prompt.AddUserMessage(bruger).AddAssistantMessage(model);
        AiRequest request = prompt
            .AddUserMessage(RagPrompt.Brugerbesked(soegning.Fundne, spørgsmål))
            .AddDeveloperMessage(RagPrompt.Paamindelse)
            .Build();
        AiResult kald = await ai.GetResultAsync(request, ct);

        ModelSvar modelSvar = Parse(kald.Text, soegning.Fundne.Count);
        // Koden citerer hele chunken ud fra kilde-id'et; modellen skriver aldrig selv citatet (ADR 0004).
        // Samme kilde to gange skader ikke, så dubletter fjernes i stedet for at give en fejl.
        List<Chunk> citater = modelSvar.Kilder.Distinct().Select(id => soegning.Fundne[id - 1].Chunk).ToList();

        // En tom kildeliste er en afvisning. Modellens tekst smides væk, så afvisningen aldrig bliver til gode råd.
        if (citater.Count == 0)
            return new Svar([], null, null, soegning, kald, selvstaendigt);
        return new Svar(citater, modelSvar.Forklaring, modelSvar.Eksempel, soegning, kald, selvstaendigt);
    }

    /// <summary>
    /// Skriver en opfølgning om, så den kan forstås uden samtalen (ADR 0005). Ser de sidste <see cref="SamtaleTure"/> ture.
    /// Altid effort None og temperatur 0, uanset eksperimentets indstillinger: det er en gengivelse, ikke et svar.
    /// </summary>
    private async Task<string> OmskrivAsync(string opfølgning, IReadOnlyList<Tur> samtale, CancellationToken ct)
    {
        AiRequest request = new PromptBuilder(options.ChatModel)
            .WithInstructions(RagPrompt.OmskrivningsInstruktioner)
            .WithReasoningEffort(ReasoningEffort.None)
            .WithTemperature(0f)
            .WithMaxOutputTokens(200)
            .AddUserMessage(RagPrompt.OmskrivningsBesked(samtale.TakeLast(SamtaleTure).ToList(), opfølgning))
            .Build();
        string omskrevet = (await ai.GetResultAsync(request, ct)).Text.Trim();

        // En tom omskrivning er en fejl, ligesom et ugyldigt svar (ADR 0004): så søges der ikke på ingenting.
        return omskrevet.Length > 0 ? omskrevet : throw new InvalidOperationException("Modellens omskrivning af opfølgningen var tom.");
    }

    /// <summary>
    /// Læser modellens JSON. Et ugyldigt svar er en fejl, ikke en afvisning, så det bliver synligt i evalueringen
    /// og ikke prøves igen (ADR 0004).
    /// </summary>
    private static ModelSvar Parse(string json, int antalKilder)
    {
        ModelSvar? svar;
        try
        {
            svar = JsonSerializer.Deserialize<ModelSvar>(json, JsonOptions);
        }
        catch (JsonException e)
        {
            throw new InvalidOperationException($"Modellens svar er ikke gyldigt JSON: {json}", e);
        }

        if (svar?.Kilder is null)
            throw new InvalidOperationException($"Modellens svar mangler \"kilder\": {json}");
        if (svar.Kilder.Any(id => id < 1 || id > antalKilder))
            throw new InvalidOperationException($"Modellen pegede på en kilde, der ikke findes (1 til {antalKilder}): {json}");
        return svar;
    }
}
