namespace OkBot.Core.Soegning;

/// <summary>
/// BM25-rangering af chunks ud fra deres ordstammer (ADR 0002). PostgreSQL laver stammerne,
/// denne klasse regner scoren.
/// </summary>
/// <param name="chunks">Chunk-id → ordstamme → antal forekomster i chunken.</param>
public class Bm25(IReadOnlyDictionary<int, IReadOnlyDictionary<string, int>> chunks)
{
    /// <summary>Hvor hurtigt flere forekomster af samme ord holder op med at give ekstra point.</summary>
    public const double K1 = 1.2;

    /// <summary>Hvor meget lange chunks straffes (0 = slet ikke, 1 = fuldt).</summary>
    public const double B = 0.75;

    /// <summary>
    /// Rangerer chunks efter BM25-score for <paramref name="termer"/> (spørgsmålets ordstammer).
    /// Chunks uden nogen af ordene er ikke med, fordi en score på 0 ikke er et fund.
    /// </summary>
    public IReadOnlyList<(int Id, double Score)> Ranger(IEnumerable<string> termer)
    {
        int n = chunks.Count;
        if (n == 0) return []; // intet indekseret endnu
        double gennemsnitsLængde = chunks.Values.Average(Længde);
        var scores = new Dictionary<int, double>();

        foreach (string term in termer.Distinct())
        {
            // IDF: jo færre chunks ordet står i, jo mere vejer det. "+ 1" holder IDF positiv,
            // også for ord, der står i mere end halvdelen af chunks.
            int medOrdet = chunks.Values.Count(c => c.ContainsKey(term));
            if (medOrdet == 0) continue;
            double idf = Math.Log(1 + (n - medOrdet + 0.5) / (medOrdet + 0.5));

            foreach (var (id, chunkTermer) in chunks)
            {
                if (!chunkTermer.TryGetValue(term, out int f)) continue;

                // Ordfrekvens med mætning: 2. forekomst giver mindre end 1., og scoren kan aldrig blive over (K1 + 1).
                // Længdenormalisering: i en chunk, der er længere end gennemsnittet, tæller hver forekomst mindre.
                double længdeFaktor = 1 - B + B * Længde(chunkTermer) / gennemsnitsLængde;
                double tf = f * (K1 + 1) / (f + K1 * længdeFaktor);
                scores[id] = scores.GetValueOrDefault(id) + idf * tf;
            }
        }

        return scores
            .OrderByDescending(s => s.Value)
            .Select(s => (s.Key, s.Value))
            .ToList();
    }

    /// <summary>En chunks længde i ord (uden stopord, som PostgreSQL allerede har fjernet).</summary>
    private static int Længde(IReadOnlyDictionary<string, int> termer) => termer.Values.Sum();
}
