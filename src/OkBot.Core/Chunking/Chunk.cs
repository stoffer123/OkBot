namespace OkBot.Core.Chunking;

/// <summary>
/// Én chunk, som den gemmes i tabellen <c>chunks</c>. Navnene følger cirkulæret (ubiquitous language).
/// </summary>
/// <param name="Bilag">Bilagsnummer, fx "6". NULL for selve overenskomstaftalen.</param>
/// <param name="Kapitel">Kapitelnummer i overenskomstaftalen, fx "2". NULL i bilagene.</param>
/// <param name="Paragraf">Paragrafnummer, fx "2 a". NULL for tillæg i Bilag 1 og for et bilags indledning.</param>
/// <param name="Stk">Stykke, fx "2". Kun sat, når en lang paragraf er delt op (se ADR 0001).</param>
/// <param name="Side">Sidetal i PDF'en, hvor chunken starter.</param>
/// <param name="Overskrift">Paragraffens overskrift, tillæggets navn eller bilagets titel.</param>
/// <param name="Tekst">Den ordrette tekst, der citeres.</param>
public sealed record Chunk(
    string? Bilag,
    string? Kapitel,
    string? Paragraf,
    string? Stk,
    int Side,
    string? Overskrift,
    string Tekst)
{
    /// <summary>Kildehenvisning bygget af kolonnerne, fx "Bilag 6, § 8, stk. 2".</summary>
    public string Henvisning
    {
        get
        {
            var dele = new List<string>();
            if (Bilag is not null) dele.Add($"Bilag {Bilag}");
            if (Paragraf is not null) dele.Add(Stk is null ? $"§ {Paragraf}" : $"§ {Paragraf}, stk. {Stk}");
            else if (Overskrift is not null && Bilag is not null) dele.Add(Overskrift);
            return dele.Count == 0 ? "Overenskomstaftalen" : string.Join(", ", dele);
        }
    }
}
