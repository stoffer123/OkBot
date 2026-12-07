using AiToolkit.Contracts;

namespace OkBot.Tests;

/// <summary>
/// Falsk sprogmodel, fordi OpenAI er en ekstern tjeneste: svarer med <paramref name="svar"/> i rækkefølge (det sidste
/// gentages) og husker de requests, den fik, så testene kan se prompten. Flere svar bruges til en opfølgning, hvor
/// første kald er omskrivningen og andet er svaret (ADR 0005).
/// </summary>
public sealed class FalskAiService(params string[] svar) : IAiService
{
    public List<AiRequest> Requests { get; } = [];
    public IReadOnlyList<ModelInfo> SupportedModels => [];

    public Task<AiResult> GetResultAsync(AiRequest request, CancellationToken ct = default)
    {
        Requests.Add(request);
        string tekst = svar[Math.Min(Requests.Count, svar.Length) - 1];
        return Task.FromResult(new AiResult(tekst, request.Model, new TokenUsage(100, 20, 0, 0), TimeSpan.FromSeconds(1)));
    }

    public async Task<string> GetResponseAsync(AiRequest request, CancellationToken ct = default) =>
        (await GetResultAsync(request, ct)).Text;

    public IAsyncEnumerable<string> StreamResponseAsync(AiRequest request, CancellationToken ct = default) =>
        throw new NotSupportedException();
}
