using AiToolkit.Contracts;
using OkBot.Core.Chunking;
using OkBot.Core.Indeksering;

namespace OkBot.Core.Soegning;

/// <summary>Hvordan der søges. Alle tre findes, så eksperiment 1 kan sammenligne dem (ai-beslutninger 3.1).</summary>
public enum Soegemetode { Semantisk, Bm25, Hybrid }

/// <summary>Én fundet chunk med scoren fra søgemetoden (cosinus-lighed, BM25-score eller RRF-score).</summary>
public sealed record Fund(Chunk Chunk, double Score);

/// <summary>Resultatet af en søgning.</summary>
/// <param name="Fundne">De bedste top-k chunks, bedste først. Tom, når søgningen er afvist af tærsklen.</param>
/// <param name="BedsteLighed">Cosinus-lighed mellem spørgsmålet og den nærmeste chunk. Det er den, tærsklen måler på.</param>
public sealed record Soegeresultat(IReadOnlyList<Fund> Fundne, double BedsteLighed);

/// <summary>
/// Hybrid search: semantisk søgning (pgvector) og BM25 (i C#) kombineret med RRF (ai-beslutninger 3.1-3.6).
/// </summary>
/// <remarks>
/// BM25-indekset bygges, når søgeren oprettes (ADR 0002). Indekseres et nyt cirkulære, skal søgeren oprettes igen.
/// </remarks>
public class Soeger
{
    private readonly IEmbeddingService _embeddings;
    private readonly ChunkRepository _repository;
    private readonly OkBotOptions _options;
    private readonly Dictionary<int, Chunk> _chunks;
    private readonly Bm25 _bm25;

    private Soeger(IEmbeddingService embeddings, ChunkRepository repository, OkBotOptions options,
        IReadOnlyList<(int Id, Chunk Chunk, IReadOnlyDictionary<string, int> Termer)> chunks)
    {
        _embeddings = embeddings;
        _repository = repository;
        _options = options;
        _chunks = chunks.ToDictionary(c => c.Id, c => c.Chunk);
        _bm25 = new Bm25(chunks.ToDictionary(c => c.Id, c => c.Termer));
    }

    /// <summary>Henter de gyldige chunks og bygger BM25-indekset over dem.</summary>
    public static async Task<Soeger> OpretAsync(IEmbeddingService embeddings, ChunkRepository repository, OkBotOptions options) =>
        new(embeddings, repository, options, await repository.HentGyldigeChunksMedTermerAsync());

    /// <summary>Finder de top-k chunks, der bedst svarer på <paramref name="spørgsmål"/>.</summary>
    public async Task<Soegeresultat> SoegAsync(string spørgsmål, Soegemetode metode = Soegemetode.Hybrid)
    {
        // Nævner spørgsmålet en paragraf, slås den op og står først (ai-beslutninger 3.7).
        IReadOnlyList<int> opslag = Paragrafopslag.SlaaOp(spørgsmål, _chunks);

        // Den semantiske rangering laves altid, fordi tærsklen måler på bedste cosinus-lighed (ai-beslutninger 3.6).
        float[] vektor = await _embeddings.EmbedAsync(spørgsmål);
        IReadOnlyList<(int Id, double Lighed)> semantisk = await _repository.RangerSemantiskAsync(vektor);
        double bedsteLighed = semantisk.Count == 0 ? 0 : semantisk[0].Lighed;

        // Er selv det nærmeste match for svagt, gives ingen kontekst, så botten afviser i stedet for at gætte.
        // Et opslag afvises ikke: paragraffen er nævnt ved navn og findes.
        if (opslag.Count == 0 && bedsteLighed < _options.MinScore)
            return new Soegeresultat([], bedsteLighed);

        IReadOnlyList<(int Id, double Score)> rangering = metode switch
        {
            Soegemetode.Semantisk => semantisk,
            Soegemetode.Bm25 => await Bm25Async(spørgsmål),
            Soegemetode.Hybrid => Rrf.Kombiner(
                semantisk.Select(s => s.Id).ToList(),
                (await Bm25Async(spørgsmål)).Select(b => b.Id).ToList()),
            _ => throw new ArgumentOutOfRangeException(nameof(metode)),
        };

        // Opslagets chunks får scoren ∞, så de står først og kan kendes fra søgningens fund. Søgningen fylder resten.
        var fundne = opslag.Select(id => (Id: id, Score: double.PositiveInfinity))
            .Concat(rangering.Where(r => !opslag.Contains(r.Id)))
            .Take(_options.TopK)
            .Select(r => new Fund(_chunks[r.Id], r.Score))
            .ToList();
        return new Soegeresultat(fundne, bedsteLighed);
    }

    /// <summary>BM25 over spørgsmålets ordstammer, stemmet af PostgreSQL ligesom chunks (ADR 0002).</summary>
    private async Task<IReadOnlyList<(int Id, double Score)>> Bm25Async(string spørgsmål) =>
        _bm25.Ranger(await _repository.StemAsync(spørgsmål));
}
