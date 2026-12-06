using System.Text.RegularExpressions;
using OkBot.Core.Chunking;

namespace OkBot.Core.Soegning;

/// <summary>
/// Direkte opslag af henvisninger i spørgsmålet, fx "Bilag 6, § 8" eller "§ 2 d" (ai-beslutninger 3.7).
/// </summary>
/// <remarks>
/// BM25 ser kun en pose ord: "Bilag 6, § 8" og "Bilag 8, § 6" giver de samme ord (bilag, 6, 8), og begge
/// paragraffer findes. En henvisning er derfor et opslag i kolonnerne bilag, paragraf og stk, ikke en søgning.
/// </remarks>
public static partial class Paragrafopslag
{
    // [Bilag N,] § X [bogstav] [, stk. N], fx "Bilag 6, § 8", "§ 2 d", "§ 18, stk. 6".
    [GeneratedRegex(@"(?:bilag\s+(?<bilag>\d+)\s*,?\s*)?§\s*(?<paragraf>\d+)(?:\s*(?<bogstav>[a-zæøå])\b)?(?:\s*,?\s*stk\.?\s*(?<stk>\d+))?",
        RegexOptions.IgnoreCase)]
    private static partial Regex Henvisning();

    /// <summary>
    /// Finder de chunks, spørgsmålet henviser til, i cirkulærets rækkefølge. Tom, hvis spørgsmålet ikke nævner en paragraf.
    /// </summary>
    public static IReadOnlyList<int> SlaaOp(string spørgsmål, IReadOnlyDictionary<int, Chunk> chunks)
    {
        var fundne = new List<int>();
        foreach (Match m in Henvisning().Matches(spørgsmål))
        {
            // Uden "Bilag" menes selve overenskomstaftalen, hvor Bilag er null.
            string? bilag = m.Groups["bilag"].Success ? m.Groups["bilag"].Value : null;
            string paragraf = m.Groups["paragraf"].Value;
            var iParagraffen = chunks.Where(c => c.Value.Bilag == bilag).ToList();

            // "§ 2 d" er en paragraf for sig. Men i "§ 5 i overenskomsten" er "i" et ord, så prøv uden bogstav, hvis der ingen er.
            var træffere = m.Groups["bogstav"].Success
                ? iParagraffen.Where(c => c.Value.Paragraf == $"{paragraf} {m.Groups["bogstav"].Value.ToLowerInvariant()}").ToList()
                : [];
            if (træffere.Count == 0)
                træffere = iParagraffen.Where(c => c.Value.Paragraf == paragraf).ToList();

            // Er stykket nævnt, og er paragraffen delt på stykker, er det kun det stykke.
            if (m.Groups["stk"].Success && træffere.Any(c => c.Value.Stk == m.Groups["stk"].Value))
                træffere = træffere.Where(c => c.Value.Stk == m.Groups["stk"].Value).ToList();

            fundne.AddRange(træffere.Select(c => c.Key));
        }
        return fundne.Distinct().Order().ToList();
    }
}
