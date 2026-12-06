using OkBot.Core;
using OkBot.Core.Indeksering;
using OkBot.Core.Soegning;

namespace OkBot.Tests;

/// <summary>
/// Hybrid search over det rigtige cirkulære i en rigtig PostgreSQL (Testcontainers).
/// Embeddings er falske, så testene styrer, hvad der ligner hvad semantisk.
/// </summary>
public class SoegerTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private const string Pdf = "data/C20260964109.pdf";

    private static readonly Cirkulaere Cirkulaere9641 =
        new("CIR1H nr. 9641", "https://www.retsinformation.dk/eli/retsinfo/2026/9641", new DateOnly(2026, 4, 1));

    private ChunkRepository Repository => new(db.DataSource);

    public Task InitializeAsync() => db.NulstilAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Soeger> IndekserOgOpretSoeger(FalskEmbeddingService embeddings, OkBotOptions? options = null)
    {
        await new Indekserer(embeddings, Repository).IndekserAsync(Pdf, Cirkulaere9641);
        return await Soeger.OpretAsync(embeddings, Repository, options ?? new OkBotOptions());
    }

    [Fact]
    public async Task Praecist_tillaegsnavn_findes_med_bm25()
    {
        Soeger soeger = await IndekserOgOpretSoeger(new FalskEmbeddingService());

        Soegeresultat resultat = await soeger.SoegAsync(FnTillaeg, Soegemetode.Bm25);

        Assert.Equal("Bilag 1, FN-tillæg (IP)", resultat.Fundne[0].Chunk.Henvisning);
    }

    [Fact]
    public async Task Semantisk_soegning_finder_chunk_uden_faelles_ord()
    {
        // "fyret" står ikke i cirkulæret, men de falske embeddings lader det ligne "Opsigelse og afskedigelse".
        Soeger soeger = await IndekserOgOpretSoeger(Ligner(Fyret, "Opsigelse og afskedigelse"));

        Soegeresultat resultat = await soeger.SoegAsync(Fyret, Soegemetode.Semantisk);

        Assert.Equal(4, resultat.Fundne.Count);
        Assert.All(resultat.Fundne, f => Assert.Equal("Opsigelse og afskedigelse", f.Chunk.Overskrift));
        Assert.Equal(0.7071, resultat.BedsteLighed, 4); // cos 45° mellem (1, 0) og (1, 1)
    }

    [Fact]
    public async Task Hybrid_laegger_begge_rangeringer_sammen()
    {
        // FN-tillægget står øverst både semantisk (falske embeddings) og med BM25 (ordet "FN").
        Soeger soeger = await IndekserOgOpretSoeger(Ligner(FnTillaeg, "FN-tillæg"));

        Soegeresultat resultat = await soeger.SoegAsync(FnTillaeg);

        Assert.Equal("Bilag 1, FN-tillæg (IP)", resultat.Fundne[0].Chunk.Henvisning);
        Assert.Equal(0.03279, resultat.Fundne[0].Score, 5); // 1/61 + 1/61: plads 1 i begge
    }

    [Fact]
    public async Task For_svagt_bedste_match_giver_ingen_fund()
    {
        // Bedste cosinus-lighed er 0,71, og tærsklen er 0,8: hellere ingen kontekst end irrelevant kontekst.
        Soeger soeger = await IndekserOgOpretSoeger(
            Ligner(Fyret, "Opsigelse og afskedigelse"), new OkBotOptions { MinScore = 0.8 });

        Soegeresultat resultat = await soeger.SoegAsync(Fyret);

        Assert.Empty(resultat.Fundne);
        Assert.Equal(0.7071, resultat.BedsteLighed, 4);
    }

    [Fact]
    public async Task Udloebet_cirkulaere_findes_ikke()
    {
        // Samme PDF som to versioner: teksterne og embeddings er identiske, så kun gyldigheden kan skille dem ad.
        // Uden filteret ville FN-tillægget stå på både plads 1 og 2 i den semantiske søgning.
        var embeddings = Ligner(FnTillaeg, "FN-tillæg");
        var gammelt = new Cirkulaere("CIR1H nr. 9011", "https://www.retsinformation.dk/eli/retsinfo/2025/9011", new DateOnly(2025, 4, 1));
        await new Indekserer(embeddings, Repository).IndekserAsync(Pdf, gammelt);
        Soeger soeger = await IndekserOgOpretSoeger(embeddings);

        Soegeresultat resultat = await soeger.SoegAsync(FnTillaeg, Soegemetode.Semantisk);

        Assert.Single(resultat.Fundne, f => f.Chunk.Henvisning == "Bilag 1, FN-tillæg (IP)");
    }

    [Fact]
    public async Task Henvisning_i_spoergsmaalet_slaas_op_direkte()
    {
        // BM25 kan ikke skelne "Bilag 6, § 8" fra "Bilag 8, § 6" (samme ord), så henvisningen slås op i kolonnerne.
        Soeger soeger = await IndekserOgOpretSoeger(new FalskEmbeddingService());

        Soegeresultat resultat = await soeger.SoegAsync("Hvad står der i Bilag 6, § 8?");

        Assert.Equal("Bilag 6, § 8", resultat.Fundne[0].Chunk.Henvisning);
        Assert.Equal(4, resultat.Fundne.Count);
    }

    [Theory]
    [InlineData("Hvad står der i § 13?", "§ 13, stk. 1|§ 13, stk. 2")] // delt paragraf: alle stykker i rækkefølge
    [InlineData("Hvad siger § 2 d?", "§ 2 d")]                          // bogstav: ikke § 2 a, b eller c
    [InlineData("Hvad står der i § 18, stk. 6?", "§ 18, stk. 6")]       // kun det nævnte stykke
    [InlineData("Hvad står der i § 5 i overenskomsten?", "§ 5")]        // "i" er et ord, ikke § 5 i
    [InlineData("Hvad er forskellen på § 7 og § 8?", "§ 7|§ 8")]        // flere henvisninger
    public async Task Henvisningens_chunks_staar_foerst(string spørgsmål, string forventede)
    {
        Soeger soeger = await IndekserOgOpretSoeger(new FalskEmbeddingService());

        Soegeresultat resultat = await soeger.SoegAsync(spørgsmål);

        string[] henvisninger = forventede.Split('|');
        Assert.Equal(henvisninger, resultat.Fundne.Take(henvisninger.Length).Select(f => f.Chunk.Henvisning));
    }

    [Fact]
    public async Task Opslag_afvises_ikke_af_taersklen()
    {
        // Spørgsmålet ligner ingen chunk semantisk (cosinus 0), men paragraffen er nævnt ved navn og findes.
        var embeddings = new FalskEmbeddingService(tekst =>
        {
            var v = new float[1536];
            v[tekst.StartsWith("Hvad står") ? 0 : 1] = 1;
            return v;
        });
        Soeger soeger = await IndekserOgOpretSoeger(embeddings, new OkBotOptions { MinScore = 0.5 });

        Soegeresultat resultat = await soeger.SoegAsync("Hvad står der i § 13?");

        Assert.Equal("§ 13, stk. 1", resultat.Fundne[0].Chunk.Henvisning);
    }

    private const string Fyret = "Hvornår kan jeg blive fyret?";
    private const string FnTillaeg = "Hvor meget er FN-tillægget?";

    /// <summary>
    /// Lader <paramref name="spørgsmål"/> ligne chunks, hvis overskrift starter med <paramref name="overskrift"/>.
    /// Spørgsmålet får vektoren (1, 0, …), de chunks (1, 1, …) og alle andre (0, 1, …).
    /// Så har de chunks cosinus-lighed 0,71 med spørgsmålet, og alle andre 0.
    /// </summary>
    private static FalskEmbeddingService Ligner(string spørgsmål, string overskrift) => new(tekst =>
    {
        var v = new float[1536];
        if (tekst == spørgsmål) v[0] = 1;
        else
        {
            v[1] = 1;
            if (tekst.StartsWith(overskrift)) v[0] = 1;
        }
        return v;
    });
}
