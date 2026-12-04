namespace OkBot.Core.Chunking;

/// <summary>
/// Gør bestemmelser til chunks efter ADR 0001: én chunk pr. paragraf, men en paragraf
/// over <see cref="DefaultMaxChars"/> tegn deles, så hvert stykke bliver sin egen chunk.
/// </summary>
public static class Chunker
{
    public const int DefaultMaxChars = 1500;

    public static IReadOnlyList<Chunk> Chunk(IEnumerable<Bestemmelse> bestemmelser, int maxChars = DefaultMaxChars)
    {
        var chunks = new List<Chunk>();

        foreach (Bestemmelse b in bestemmelser)
        {
            bool forLang = b.Tekst.Length > maxChars && b.Stykker.Count > 1;

            if (!forLang)
            {
                chunks.Add(new Chunk(b.Bilag, b.Kapitel, b.Paragraf, null, b.Side, b.Overskrift, b.Tekst));
                continue;
            }

            // Overskriften følger med hvert stykke, så stykket giver mening alene.
            foreach (Stykke s in b.Stykker)
                chunks.Add(new Chunk(b.Bilag, b.Kapitel, b.Paragraf, s.Nummer, s.Side, b.Overskrift, s.Tekst));
        }
        return chunks;
    }
}
