using OkBot.Core.Soegning;

namespace OkBot.Tests;

/// <summary>
/// BM25-rangeringen med håndskrevne ordstammer, så formlen kan tjekkes uden database (ADR 0002).
/// </summary>
public class Bm25Tests
{
    private static Dictionary<string, int> Termer(params string[] ord) =>
        ord.GroupBy(o => o).ToDictionary(g => g.Key, g => g.Count());

    [Fact]
    public void Score_foelger_formlen_i_et_regneeksempel()
    {
        // N = 2, ordet "fn" står i 1 chunk: IDF = ln(1 + (2 - 1 + 0,5) / (1 + 0,5)) = ln 2.
        // Begge chunks har længde 1 = gennemsnittet, og ordet står 1 gang: 1 · 2,2 / (1 + 1,2 · 1) = 1.
        var bm25 = new Bm25(new Dictionary<int, IReadOnlyDictionary<string, int>>
        {
            [1] = Termer("fn"),
            [2] = Termer("løn"),
        });

        var fund = Assert.Single(bm25.Ranger(["fn"]));
        Assert.Equal(1, fund.Id);
        Assert.Equal(0.6931, fund.Score, 4);
    }

    [Fact]
    public void Kort_chunk_slaar_lang_chunk_med_samme_ord_en_gang()
    {
        // Står ordet én gang i en kort og én gang i en lang chunk, handler den korte mere om ordet.
        var bm25 = new Bm25(new Dictionary<int, IReadOnlyDictionary<string, int>>
        {
            [1] = Termer("opsig", "varsel", "prøvetid", "måned", "udgang", "dag"),
            [2] = Termer("opsig", "varsel"),
            [3] = Termer("løn"),
        });

        Assert.Equal([2, 1], bm25.Ranger(["opsig"]).Select(f => f.Id));
    }

    [Fact]
    public void Sjaeldent_ord_vejer_mere_end_almindeligt_ord()
    {
        // "løn" står i alle tre chunks, "fn" kun i én. Chunk 1 har "fn", chunk 2 har "løn" to gange.
        var bm25 = new Bm25(new Dictionary<int, IReadOnlyDictionary<string, int>>
        {
            [1] = Termer("fn", "tillæg"),
            [2] = Termer("løn", "løn"),
            [3] = Termer("løn", "tillæg"),
            [4] = Termer("løn", "pension"),
        });

        Assert.Equal(1, bm25.Ranger(["fn", "løn"])[0].Id);
    }
}
