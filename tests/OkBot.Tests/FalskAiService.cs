using AiToolkit.Contracts;

namespace OkBot.Tests;

/// <summary>
/// Falsk sprogmodel, fordi OpenAI er en ekstern tjeneste: svarer altid med <paramref name="svar"/>
/// og husker de requests, den fik, så testene kan se prompten.
/// </summary>
public sealed class FalskAiService(string svar) : IAiService
{
    public List<AiRequest> Requests { get; } = [];
    public IReadOnlyList<ModelInfo> SupportedModels => [];

    public Task<AiResult> GetResultAsync(AiRequest request, CancellationToken ct = default)
    {
        Requests.Add(request);
        return Task.FromResult(new AiResult(svar, request.Model, new TokenUsage(100, 20, 0, 0), TimeSpan.FromSeconds(1)));
    }

    public async Task<string> GetResponseAsync(AiRequest request, CancellationToken ct = default) =>
        (await GetResultAsync(request, ct)).Text;

    public IAsyncEnumerable<string> StreamResponseAsync(AiRequest request, CancellationToken ct = default) =>
        throw new NotSupportedException();
}
