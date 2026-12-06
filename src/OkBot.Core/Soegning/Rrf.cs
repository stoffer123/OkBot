namespace OkBot.Core.Soegning;

/// <summary>
/// Reciprocal Rank Fusion: kombinerer flere rangeringer af samme chunks til én (ai-beslutninger 3.1).
/// </summary>
/// <remarks>
/// Cosinus-lighed (0-1) og BM25-score (0 til ca. 20) ligger på hver sin skala og kan ikke lægges sammen.
/// RRF bruger derfor kun pladsen: hver rangering giver en chunk 1 / (K + plads).
/// </remarks>
public static class Rrf
{
    /// <summary>
    /// Dæmper forskellen mellem pladserne, så plads 1 ikke vejer meget mere end plads 2.
    /// 60 er værdien fra den oprindelige artikel (Cormack m.fl., 2009) og bruges som standard.
    /// </summary>
    public const int K = 60;

    /// <summary>Kombinerer rangeringerne. Hver rangering er chunk-id'er med det bedste fund først.</summary>
    public static IReadOnlyList<(int Id, double Score)> Kombiner(params IReadOnlyList<int>[] rangeringer)
    {
        var scores = new Dictionary<int, double>();
        foreach (IReadOnlyList<int> rangering in rangeringer)
        {
            for (int i = 0; i < rangering.Count; i++)
            {
                int plads = i + 1;
                scores[rangering[i]] = scores.GetValueOrDefault(rangering[i]) + 1.0 / (K + plads);
            }
        }

        return scores
            .OrderByDescending(s => s.Value)
            .Select(s => (s.Key, s.Value))
            .ToList();
    }
}
