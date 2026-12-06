using AiToolkit.Contracts;

namespace OkBot.Tests;

/// <summary>
/// Falske embeddings, fordi OpenAI er en ekstern tjeneste. Uden argument får alle tekster den samme vektor;
/// med <paramref name="vektor"/> bestemmer testen selv vektoren for hver tekst. Husker de tekster, den fik.
/// </summary>
public sealed class FalskEmbeddingService(Func<string, float[]>? vektor = null) : IEmbeddingService
{
    public List<string> Tekster { get; } = [];
    public string Model => "falsk";
    public int Dimensions => 1536;

    public Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        Tekster.Add(text);
        return Task.FromResult(vektor?.Invoke(text) ?? Enumerable.Repeat(0.1f, Dimensions).ToArray());
    }

    public async Task<IReadOnlyList<float[]>> EmbedManyAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        var vektorer = new List<float[]>();
        foreach (string tekst in texts)
            vektorer.Add(await EmbedAsync(tekst, ct));
        return vektorer;
    }
}
