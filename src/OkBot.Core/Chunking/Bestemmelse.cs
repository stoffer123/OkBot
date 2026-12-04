namespace OkBot.Core.Chunking;

/// <summary>Et stykke ("Stk. 2.") i en paragraf. Teksten før det første "Stk." er stykke 1.</summary>
public sealed record Stykke(string Nummer, int Side, string Tekst);

/// <summary>
/// En bestemmelse, som parseren har fundet i cirkulæret: en paragraf, et tillæg i Bilag 1
/// eller et bilags indledning. Chunkeren bestemmer bagefter, om den bliver én eller flere chunks.
/// </summary>
public sealed record Bestemmelse(
    string? Bilag,
    string? Kapitel,
    string? Paragraf,
    string? Overskrift,
    IReadOnlyList<Stykke> Stykker)
{
    public int Side => Stykker[0].Side;
    public string Tekst => string.Join("\n", Stykker.Select(s => s.Tekst));
}
