using AiToolkit.Contracts;
using OkBot.Core.Indeksering;

namespace OkBot.Tests;

/// <summary>
/// Indekseringen af cirkulæret mod en rigtig PostgreSQL (Testcontainers). Kun embeddings er falske,
/// fordi OpenAI er en ekstern tjeneste.
/// </summary>
public class IndekseringTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private const string Pdf = "data/C20260964109.pdf";

    private static readonly Cirkulaere Cirkulaere9641 =
        new("CIR1H nr. 9641", "https://www.retsinformation.dk/eli/retsinfo/2026/9641", new DateOnly(2026, 4, 1));

    private readonly FalskEmbeddingService _embeddings = new();

    private ChunkRepository Repository => new(db.DataSource);
    private Indekserer Indekserer => new(_embeddings, Repository);

    public Task InitializeAsync() => db.NulstilAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Cirkulaeret_indekseres_som_139_gyldige_chunks()
    {
        await Indekserer.IndekserAsync(Pdf, Cirkulaere9641);

        var chunks = await Repository.HentGyldigeChunksAsync();
        Assert.Equal(139, chunks.Count);
        Assert.Contains(chunks, c => c.Henvisning == "§ 13, stk. 2");
    }

    [Fact]
    public async Task Overskrift_og_tekst_embeddes_uden_henvisning()
    {
        await Indekserer.IndekserAsync(Pdf, Cirkulaere9641);

        Assert.Equal(139, _embeddings.Tekster.Count);
        Assert.Equal(
            "Dækningsområde\n§ 1. Overenskomstaftalen omfatter konstabelelever, ansatte på værnepligtslignende vilkår, konstabler, overkonstabler og korporaler i Hæren.",
            _embeddings.Tekster[0]);
    }

    [Fact]
    public async Task Samme_cirkulaere_indekseret_igen_erstatter_det_gamle()
    {
        await Indekserer.IndekserAsync(Pdf, Cirkulaere9641);
        await Indekserer.IndekserAsync(Pdf, Cirkulaere9641);

        Assert.Equal(139, (await Repository.HentGyldigeChunksAsync()).Count);
    }

    [Fact]
    public async Task Nyt_cirkulaere_goer_det_gamle_ugyldigt()
    {
        // Samme PDF som to versioner: teksterne er identiske, så kun gyldigheden kan skille dem ad.
        var gammelt = new Cirkulaere("CIR1H nr. 9011", "https://www.retsinformation.dk/eli/retsinfo/2025/9011", new DateOnly(2025, 4, 1));
        await Indekserer.IndekserAsync(Pdf, gammelt);
        await Indekserer.IndekserAsync(Pdf, Cirkulaere9641);

        var cirkulaerer = await Repository.HentCirkulaererAsync();
        Assert.Equal(new DateOnly(2026, 3, 31), cirkulaerer.Single(c => c.Cirkulaere == gammelt).GyldigTil);
        Assert.Null(cirkulaerer.Single(c => c.Cirkulaere == Cirkulaere9641).GyldigTil);
        Assert.Equal(139, (await Repository.HentGyldigeChunksAsync()).Count);
    }

    [Fact]
    public async Task Gammelt_cirkulaere_indekseret_igen_forbliver_ugyldigt()
    {
        var gammelt = new Cirkulaere("CIR1H nr. 9011", "https://www.retsinformation.dk/eli/retsinfo/2025/9011", new DateOnly(2025, 4, 1));
        await Indekserer.IndekserAsync(Pdf, gammelt);
        await Indekserer.IndekserAsync(Pdf, Cirkulaere9641);
        await Indekserer.IndekserAsync(Pdf, gammelt);

        var cirkulaerer = await Repository.HentCirkulaererAsync();
        Assert.Equal(new DateOnly(2026, 3, 31), cirkulaerer.Single(c => c.Cirkulaere == gammelt).GyldigTil);
        Assert.Equal(139, (await Repository.HentGyldigeChunksAsync()).Count);
    }

    /// <summary>Returnerer den samme vektor for alle tekster og husker, hvilke tekster den fik.</summary>
    private sealed class FalskEmbeddingService : IEmbeddingService
    {
        public List<string> Tekster { get; } = [];
        public string Model => "falsk";
        public int Dimensions => 1536;

        public Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
        {
            Tekster.Add(text);
            return Task.FromResult(Enumerable.Repeat(0.1f, Dimensions).ToArray());
        }

        public async Task<IReadOnlyList<float[]>> EmbedManyAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
        {
            var vektorer = new List<float[]>();
            foreach (string tekst in texts)
                vektorer.Add(await EmbedAsync(tekst, ct));
            return vektorer;
        }
    }
}
