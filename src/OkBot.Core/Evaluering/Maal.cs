namespace OkBot.Core.Evaluering;

/// <summary>Søgemålene for ét spørgsmål med én søgemetode (ai-beslutninger, Evaluering).</summary>
/// <param name="Hit">Mindst én facit-henvisning er blandt fundene.</param>
/// <param name="Recall">Andelen af facit, der er blandt fundene.</param>
/// <param name="Plads">Pladsen (1 til k) for det første fund, der rammer facit. Null, hvis intet rammer.</param>
public sealed record Soegemaal(bool Hit, double Recall, int? Plads);

/// <summary>Svarmålene for ét svar (ai-beslutninger, Evaluering).</summary>
/// <param name="CitaterIFacit">Andelen af citaterne, der er facit. Et irrelevant citat er den værste fejl. Null ved en afvisning.</param>
/// <param name="FacitCiteret">Andelen af facit, der er citeret. Null, hvis spørgsmålet ikke har facit.</param>
/// <param name="KorrektAfvisning">Botten afviste, hvis og kun hvis den skulle.</param>
public sealed record Svarmaal(double? CitaterIFacit, double? FacitCiteret, bool KorrektAfvisning);

/// <summary>
/// Beregner målene i fase 6. Rene funktioner over henvisninger, så de kan testes uden database og model.
/// </summary>
public static class Maal
{
    /// <summary>Hit, recall og plads for én søgning.</summary>
    /// <param name="fundne">
    /// For hvert fund i rækkefølge: de henvisninger, det rører. En chunk rører sin egen henvisning; en blok rører
    /// henvisningerne på de chunks, den har mindst ét tegn fælles med (eksperiment 2).
    /// </param>
    /// <param name="facit">Spørgsmålets facit.</param>
    /// <returns>Null, hvis spørgsmålet ikke har facit: så er der intet at finde.</returns>
    public static Soegemaal? Soegning(IReadOnlyList<IReadOnlyCollection<string>> fundne, IReadOnlyCollection<string> facit)
    {
        if (facit.Count == 0)
            return null;

        int? plads = fundne
            .Select((henvisninger, i) => (Rammer: henvisninger.Any(facit.Contains), Plads: i + 1))
            .Where(f => f.Rammer)
            .Select(f => (int?)f.Plads)
            .FirstOrDefault();
        double recall = facit.Count(h => fundne.Any(f => f.Contains(h))) / (double)facit.Count;
        return new Soegemaal(plads is not null, recall, plads);
    }

    /// <summary>Målene for ét svar.</summary>
    /// <param name="citater">Henvisningerne på svarets citater. Tom = afvisning. Null = fejl (ugyldigt modelsvar, ADR 0004).</param>
    /// <param name="facit">Spørgsmålets facit.</param>
    /// <param name="forventAfvisning">Om spørgsmålet ikke står i cirkulæret.</param>
    public static Svarmaal Svar(IReadOnlyCollection<string>? citater, IReadOnlyCollection<string> facit, bool forventAfvisning)
    {
        // En fejl tæller som forkert i alle mål.
        if (citater is null)
            return new Svarmaal(0, facit.Count == 0 ? null : 0, false);

        bool afvist = citater.Count == 0;
        double? citaterIFacit = afvist ? null : citater.Count(facit.Contains) / (double)citater.Count;
        double? facitCiteret = facit.Count == 0 ? null : facit.Count(citater.Contains) / (double)facit.Count;
        return new Svarmaal(citaterIFacit, facitCiteret, afvist == forventAfvisning);
    }

    /// <summary>
    /// Stabil = alle svar har de samme citater (i vilkårlig rækkefølge). En afvisning har ingen citater, så det dækker
    /// også "samme afvist". Forklaringen tæller ikke med. En fejl gør spørgsmålet ustabilt.
    /// </summary>
    /// <param name="svar">Citaternes henvisninger for hvert af de gentagne svar. Null = fejl.</param>
    public static bool Stabil(IReadOnlyList<IReadOnlyCollection<string>?> svar) =>
        svar.All(s => s is not null) && svar.All(s => s!.ToHashSet().SetEquals(svar[0]!));
}
