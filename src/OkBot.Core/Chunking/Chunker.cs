using System.Text;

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

    /// <summary>Blokkenes størrelse i eksperiment 2 (ai-beslutninger, Evaluering).</summary>
    public const int BlokStoerrelse = 500;

    /// <summary>
    /// Skærer teksten i faste blokke uden overlap og uden hensyn til bestemmelserne. Findes kun til eksperiment 2,
    /// hvor blokke sammenlignes med chunks; botten bruger aldrig blokke.
    /// </summary>
    /// <remarks>
    /// Blokkene skæres af chunkenes tekst i samme rækkefølge, så programmet ved, hvilke chunks hver blok rører.
    /// En blok har ingen henvisning, og det er netop dens svaghed.
    /// </remarks>
    public static IReadOnlyList<Blok> Blokke(IReadOnlyList<Chunk> chunks, int stoerrelse = BlokStoerrelse)
    {
        // Al teksten i ét stykke, med hver chunks start og slut.
        var tekst = new StringBuilder();
        var placeringer = new List<(int Start, int Slut, Chunk Chunk)>();
        foreach (Chunk c in chunks)
        {
            if (tekst.Length > 0)
                tekst.Append('\n');
            placeringer.Add((tekst.Length, tekst.Length + c.Tekst.Length, c));
            tekst.Append(c.Tekst);
        }
        string alt = tekst.ToString();

        var blokke = new List<Blok>();
        for (int start = 0; start < alt.Length; start += stoerrelse)
        {
            int slut = Math.Min(start + stoerrelse, alt.Length);
            // Gavmild regel: en blok rører en chunk, hvis de har mindst ét tegn fælles.
            var rørte = placeringer.Where(p => p.Start < slut && start < p.Slut).Select(p => p.Chunk).ToList();
            int side = rørte.FirstOrDefault()?.Side ?? blokke[^1].Chunk.Side;
            blokke.Add(new Blok(new Chunk(null, null, null, null, side, null, alt[start..slut]),
                rørte.Select(c => c.Henvisning).ToList()));
        }
        return blokke;
    }
}

/// <summary>En fast tekstblok (eksperiment 2) og henvisningerne på de chunks, den rører.</summary>
/// <param name="Chunk">Blokken som chunk, så den kan indekseres og søges i som alle andre. Kun tekst og side er sat.</param>
/// <param name="Henvisninger">Henvisningerne på de chunks, blokken har mindst ét tegn fælles med.</param>
public sealed record Blok(Chunk Chunk, IReadOnlyList<string> Henvisninger);
