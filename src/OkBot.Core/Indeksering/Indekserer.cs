using AiToolkit.Contracts;
using OkBot.Core.Chunking;

namespace OkBot.Core.Indeksering;

/// <summary>
/// Indekserer et cirkulære: chunker PDF'en, laver embeddings og gemmer det hele i databasen.
/// </summary>
public class Indekserer(IEmbeddingService embeddings, ChunkRepository repository)
{
    /// <summary>Indekserer cirkulæret i <paramref name="pdf"/> og returnerer antallet af chunks.</summary>
    /// <param name="blokke">Faste blokke i stedet for chunks. Kun til eksperiment 2, i en separat database.</param>
    public async Task<int> IndekserAsync(string pdf, Cirkulaere cirkulaere, bool blokke = false)
    {
        IReadOnlyList<Chunk> chunks = Chunker.Chunk(CirkulaereParser.Parse(PdfLineReader.Read(pdf)));
        if (blokke)
            chunks = Chunker.Blokke(chunks).Select(b => b.Chunk).ToList();

        IReadOnlyList<float[]> vektorer = await embeddings.EmbedManyAsync(chunks.Select(EmbeddingTekst).ToList());

        await repository.GemAsync(cirkulaere, chunks, vektorer);
        return chunks.Count;
    }

    /// <summary>
    /// Teksten, der embeddes: overskrift + tekst, ligesom kolonnen tsv. Henvisningen er udeladt,
    /// fordi embeddings fanger paragrafnumre dårligt; dem klarer BM25 (ai-beslutninger 2.2).
    /// </summary>
    private static string EmbeddingTekst(Chunk chunk) =>
        chunk.Overskrift is null ? chunk.Tekst : $"{chunk.Overskrift}\n{chunk.Tekst}";
}
