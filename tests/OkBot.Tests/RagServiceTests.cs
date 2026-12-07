using System.Text.Json;
using AiToolkit.Contracts;
using OkBot.Core;
using OkBot.Core.Chunking;
using OkBot.Core.Generering;
using OkBot.Core.Indeksering;
using OkBot.Core.Soegning;

namespace OkBot.Tests;

/// <summary>
/// Generering over det rigtige cirkulære i en rigtig PostgreSQL (Testcontainers). Modellen er falsk og svarer
/// med fast JSON, så testene viser, hvad koden gør med svaret, ikke om den rigtige model følger prompten.
/// </summary>
public class RagServiceTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private const string Pdf = "data/C20260964109.pdf";

    private static readonly Cirkulaere Cirkulaere9641 =
        new("CIR1H nr. 9641", "https://www.retsinformation.dk/eli/retsinfo/2026/9641", new DateOnly(2026, 4, 1));

    public Task InitializeAsync() => db.NulstilAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<RagService> OpretRagService(
        FalskAiService ai, OkBotOptions? options = null, FalskEmbeddingService? embeddings = null)
    {
        options ??= new OkBotOptions();
        embeddings ??= new FalskEmbeddingService();
        var repository = new ChunkRepository(db.DataSource);
        await new Indekserer(embeddings, repository).IndekserAsync(Pdf, Cirkulaere9641);
        return new RagService(ai, await Soeger.OpretAsync(embeddings, repository, options), options);
    }

    // "§ 13" slås op direkte, så kilde 1 og 2 er altid § 13, stk. 1 og stk. 2 (ai-beslutninger 3.7).
    private const string Paragraf13 = "Hvad står der i § 13?";

    [Fact]
    public async Task Kilde_id_citerer_chunken_ordret()
    {
        var ai = new FalskAiService("""{"kilder": [2], "forklaring": "Stk. 2 handler om øvelser.", "eksempel": null}""");
        RagService rag = await OpretRagService(ai);

        Svar svar = await rag.SvarAsync(Paragraf13);

        Chunk citat = Assert.Single(svar.Citater);
        Assert.Equal("§ 13, stk. 2", citat.Henvisning);
        Assert.Same(svar.Soegning.Fundne[1].Chunk, citat); // præcis den hentede chunk, ikke modellens tekst
        Assert.Equal("Stk. 2 handler om øvelser.", svar.Forklaring);
        Assert.Null(svar.Eksempel);
        Assert.False(svar.Afvist);
    }

    [Fact]
    public async Task Tom_kildeliste_er_en_afvisning_uden_modellens_tekst()
    {
        // Modellen afviser, men skriver alligevel et godt råd. Det må ikke nå brugeren (ADR 0004).
        var ai = new FalskAiService("""{"kilder": [], "forklaring": "Normalt dækker arbejdsgiveren tandlæge.", "eksempel": "Fx 50 kr."}""");
        RagService rag = await OpretRagService(ai);

        Svar svar = await rag.SvarAsync("Kan jeg få kørsel til tandlægen refunderet?");

        Assert.True(svar.Afvist);
        Assert.Empty(svar.Citater);
        Assert.Null(svar.Forklaring);
        Assert.Null(svar.Eksempel);
        Assert.NotNull(svar.Kald); // modellen blev spurgt: det er den, der afviste
    }

    [Fact]
    public async Task Ingen_fund_springer_modellen_over()
    {
        // Spørgsmålet ligner ingen chunk (cosinus 0), og tærsklen er 0,5: der er ingen kontekst at svare ud fra.
        const string spørgsmål = "Må jeg have skæg?";
        var embeddings = new FalskEmbeddingService(tekst =>
        {
            var v = new float[1536];
            v[tekst == spørgsmål ? 0 : 1] = 1;
            return v;
        });
        var ai = new FalskAiService("""{"kilder": [1], "forklaring": "Skal ikke bruges.", "eksempel": null}""");
        RagService rag = await OpretRagService(ai, new OkBotOptions { MinScore = 0.5 }, embeddings);

        Svar svar = await rag.SvarAsync(spørgsmål);

        Assert.True(svar.Afvist);
        Assert.Null(svar.Kald);
        Assert.Empty(ai.Requests);
    }

    [Theory]
    [InlineData("""{"kilder": [5], "forklaring": "…", "eksempel": null}""")] // der er kun 4 kilder
    [InlineData("""{"kilder": [0], "forklaring": "…", "eksempel": null}""")] // id'erne starter ved 1
    [InlineData("Det står i § 13.")]                                          // ikke JSON
    [InlineData("""{"forklaring": "…"}""")]                                   // ingen kildeliste
    public async Task Ugyldigt_modelsvar_er_en_fejl(string modelSvar)
    {
        // En fejl tælles som fejl i fase 6 i stedet for at gemme sig som en afvisning (ADR 0004).
        RagService rag = await OpretRagService(new FalskAiService(modelSvar), new OkBotOptions { TopK = 4 });

        await Assert.ThrowsAsync<InvalidOperationException>(() => rag.SvarAsync(Paragraf13));
    }

    [Fact]
    public async Task Flere_kilder_citeres_i_modellens_raekkefoelge_uden_dubletter()
    {
        var ai = new FalskAiService("""{"kilder": [2, 1, 2], "forklaring": "Begge stykker.", "eksempel": null}""");
        RagService rag = await OpretRagService(ai);

        Svar svar = await rag.SvarAsync(Paragraf13);

        Assert.Equal(["§ 13, stk. 2", "§ 13, stk. 1"], svar.Citater.Select(c => c.Henvisning));
    }

    [Fact]
    public async Task Prompten_nummererer_kilderne_og_slutter_med_en_paamindelse()
    {
        var ai = new FalskAiService("""{"kilder": [1], "forklaring": "…", "eksempel": null}""");
        var options = new OkBotOptions { Temperature = 0.1f, MaxOutputTokens = 999 };
        RagService rag = await OpretRagService(ai, options);

        Svar svar = await rag.SvarAsync(Paragraf13);

        AiRequest request = Assert.Single(ai.Requests);
        Assert.Equal(options.ChatModel, request.Model);
        Assert.Equal(ReasoningEffort.None, request.ReasoningEffort);
        Assert.Equal(0.1f, request.Temperature);
        Assert.Equal(999, request.MaxOutputTokens);
        Assert.False(string.IsNullOrWhiteSpace(request.Instructions));

        // Spørgsmålet med kilderne nummereret 1 til k, og til sidst påmindelsen fra udvikleren (ai-beslutninger 4.2).
        ChatMessage spørgsmål = request.Messages[^2];
        Assert.Equal(ChatRole.User, spørgsmål.Role);
        Assert.Contains(Paragraf13, spørgsmål.Content);
        for (int i = 0; i < svar.Soegning.Fundne.Count; i++)
        {
            Chunk chunk = svar.Soegning.Fundne[i].Chunk;
            Assert.Contains($"<kilde id=\"{i + 1}\" henvisning=\"{chunk.Henvisning}\">\n{chunk.Tekst}\n</kilde>", spørgsmål.Content);
        }
        Assert.Equal(ChatRole.Developer, request.Messages[^1].Role);
    }

    [Fact]
    public async Task Few_shot_viser_to_svar_og_en_afvisning_i_kontraktens_format()
    {
        var ai = new FalskAiService("""{"kilder": [1], "forklaring": "…", "eksempel": null}""");
        RagService rag = await OpretRagService(ai);

        await rag.SvarAsync(Paragraf13);

        // Eksemplerne står før spørgsmålet som par af brugerbesked og modelsvar (ai-beslutninger 4.4).
        List<ChatMessage> eksempler = ai.Requests[0].Messages.SkipLast(2).ToList();
        Assert.Equal([ChatRole.User, ChatRole.Assistant, ChatRole.User, ChatRole.Assistant, ChatRole.User, ChatRole.Assistant],
            eksempler.Select(m => m.Role));
        int[] antalKilder = eksempler.Where(m => m.Role == ChatRole.Assistant)
            .Select(m => JsonDocument.Parse(m.Content).RootElement.GetProperty("kilder").GetArrayLength())
            .ToArray();
        Assert.Equal([1, 1, 0], antalKilder);
    }

    [Fact]
    public async Task Effort_low_sender_ingen_temperatur()
    {
        // Modellen tager kun temperatur ved effort None, så eksperiment 4 kører Low uden (ai-beslutninger 4.5).
        var ai = new FalskAiService("""{"kilder": [1], "forklaring": "…", "eksempel": null}""");
        RagService rag = await OpretRagService(ai, new OkBotOptions { ReasoningEffort = ReasoningEffort.Low, Temperature = 0f });

        await rag.SvarAsync(Paragraf13);

        AiRequest request = Assert.Single(ai.Requests);
        Assert.Equal(ReasoningEffort.Low, request.ReasoningEffort);
        Assert.Null(request.Temperature);
    }

    // En tidligere tur, som omskrivningen kan se (ADR 0005).
    private static Tur TidligereTur(string spørgsmål, string henvisning) =>
        new(spørgsmål, new Svar([new Chunk(null, "5", henvisning, null, 1, null, "…")], $"Forklaring om § {henvisning}.", null,
            new Soegeresultat([], 0), null));

    [Fact]
    public async Task Opfoelgning_omskrives_og_der_soeges_og_svares_paa_det_selvstaendige_spoergsmaal()
    {
        // Modellen omskriver først (kald 1) og svarer så (kald 2).
        var ai = new FalskAiService(Paragraf13, """{"kilder": [1], "forklaring": "…", "eksempel": null}""");
        RagService rag = await OpretRagService(ai);

        Svar svar = await rag.SvarAsync("Hvad med arbejdstiden?", [TidligereTur("Hvad står der i § 18?", "18")]);

        Assert.Equal(Paragraf13, svar.SelvstaendigtSpoergsmaal);
        Assert.Equal("§ 13, stk. 1", svar.Soegning.Fundne[0].Chunk.Henvisning); // søgt på "§ 13", ikke på opfølgningen

        // Omskrivningen ser samtalen med henvisning og forklaring, og opfølgningen. Den gengiver: None og temperatur 0.
        AiRequest omskrivning = ai.Requests[0];
        Assert.Equal(RagPrompt.OmskrivningsInstruktioner, omskrivning.Instructions);
        Assert.Equal(ReasoningEffort.None, omskrivning.ReasoningEffort);
        Assert.Equal(0f, omskrivning.Temperature);
        string besked = Assert.Single(omskrivning.Messages).Content;
        Assert.Contains("<spørgsmål>Hvad står der i § 18?</spørgsmål>", besked);
        Assert.Contains("henvisninger=\"§ 18\"", besked);
        Assert.Contains("<nyt_spørgsmål>Hvad med arbejdstiden?</nyt_spørgsmål>", besked);

        // Svarkaldet ser kun det selvstændige spørgsmål, ikke samtalen eller opfølgningen.
        string svarBesked = ai.Requests[1].Messages[^2].Content;
        Assert.Contains($"<spørgsmål>{Paragraf13}</spørgsmål>", svarBesked);
        Assert.DoesNotContain("Hvad med arbejdstiden?", svarBesked);
        Assert.DoesNotContain("<samtale>", svarBesked);
        Assert.All(ai.Requests[1].Messages, m => Assert.DoesNotContain("Hvad står der i § 18?", m.Content));
    }

    [Fact]
    public async Task Foerste_spoergsmaal_omskrives_ikke()
    {
        var ai = new FalskAiService("""{"kilder": [1], "forklaring": "…", "eksempel": null}""");
        RagService rag = await OpretRagService(ai);

        Svar svar = await rag.SvarAsync(Paragraf13, []);

        Assert.Null(svar.SelvstaendigtSpoergsmaal);
        Assert.Single(ai.Requests);
    }

    [Fact]
    public async Task Omskrivningen_ser_kun_de_sidste_tre_ture()
    {
        var ai = new FalskAiService(Paragraf13, """{"kilder": [1], "forklaring": "…", "eksempel": null}""");
        RagService rag = await OpretRagService(ai);
        Tur[] samtale = [TidligereTur("Første?", "1"), TidligereTur("Anden?", "2"), TidligereTur("Tredje?", "3"), TidligereTur("Fjerde?", "4")];

        await rag.SvarAsync("Og så?", samtale);

        string besked = ai.Requests[0].Messages[0].Content;
        Assert.DoesNotContain("Første?", besked);
        Assert.Contains("Anden?", besked);
        Assert.Contains("Fjerde?", besked);
    }

    [Fact]
    public async Task Tom_omskrivning_er_en_fejl()
    {
        RagService rag = await OpretRagService(new FalskAiService("  "));

        await Assert.ThrowsAsync<InvalidOperationException>(() => rag.SvarAsync("Og så?", [TidligereTur("Første?", "1")]));
    }

    [Fact]
    public async Task Uden_few_shot_er_der_kun_spoergsmaalet_og_paamindelsen()
    {
        // Eksperiment 3 slår eksemplerne fra og holder resten af prompten fast.
        var ai = new FalskAiService("""{"kilder": [1], "forklaring": "…", "eksempel": null}""");
        RagService rag = await OpretRagService(ai, new OkBotOptions { BrugFewShot = false });

        await rag.SvarAsync(Paragraf13);

        Assert.Equal([ChatRole.User, ChatRole.Developer], ai.Requests[0].Messages.Select(m => m.Role));
    }
}
