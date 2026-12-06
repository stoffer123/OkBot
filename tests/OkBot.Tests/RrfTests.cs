using OkBot.Core.Soegning;

namespace OkBot.Tests;

/// <summary>Reciprocal Rank Fusion: to rangeringer lægges sammen ud fra pladser, ikke scorer.</summary>
public class RrfTests
{
    [Fact]
    public void Chunk_hoejt_i_begge_rangeringer_slaar_chunk_hoejt_i_kun_den_ene()
    {
        // Semantisk: 1, 2, 3. BM25: 3, 1.
        // Chunk 1: 1/61 + 1/62 = 0,03252. Chunk 3: 1/63 + 1/61 = 0,03227. Chunk 2: 1/62 = 0,01613.
        var fund = Rrf.Kombiner([1, 2, 3], [3, 1]);

        Assert.Equal([1, 3, 2], fund.Select(f => f.Id));
        Assert.Equal(0.03252, fund[0].Score, 5);
        Assert.Equal(0.01613, fund[2].Score, 5);
    }
}
