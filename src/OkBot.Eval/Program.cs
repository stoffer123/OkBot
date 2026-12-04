using System.Text.Encodings.Web;
using System.Text.Json;
using AiToolkit.Contracts;
using AiToolkit.Providers.OpenAI;
using Microsoft.Extensions.Configuration;
using OkBot.Core;
using OkBot.Core.Chunking;
using OpenAI.Responses;

// OkBot.Eval: kommandolinjeværktøj til chunking (fase 1), indeksering (fase 2) og evaluering (fase 6).
//
//   dotnet run --project src/OkBot.Eval -- chunk data/C20260964109.pdf [chunks.json]
//   dotnet run --project src/OkBot.Eval -- index <sti-til-cirkulære>
//   dotnet run --project src/OkBot.Eval -- eval <sti-til-testsæt>

// ---------- Opsætning ----------
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddUserSecrets<Program>()
    .AddEnvironmentVariables()
    .Build();

OkBotOptions options = config.GetSection(OkBotOptions.Section).Get<OkBotOptions>() ?? new OkBotOptions();

#pragma warning disable CS8321 // ConnectionString og CreateAi tages i brug i fase 2 (index)
// Nøgle og database hentes først, når en kommando skal bruge dem, så "chunk" virker uden.
string ApiKey() => config["OpenAI:ApiKey"]
    ?? throw new InvalidOperationException("OpenAI API key is missing. Set 'OpenAI:ApiKey' in user secrets.");
string ConnectionString() => config.GetConnectionString("OkBot")
    ?? throw new InvalidOperationException("Connection string is missing. Set 'ConnectionStrings:OkBot' in user secrets.");
IAiService CreateAi() => new OpenAiService(new ResponsesClient(ApiKey()));
#pragma warning restore CS8321

// ---------- Kommandoer ----------
string command = args.FirstOrDefault() ?? "";

switch (command)
{
    case "chunk":
        Chunk(args.ElementAtOrDefault(1) ?? "data/C20260964109.pdf", args.ElementAtOrDefault(2) ?? "chunks.json");
        break;

    case "index":
        // TODO (fase 2): chunk cirkulæret, lav embeddings og gem i databasen.
        Console.WriteLine("index er ikke lavet endnu.");
        break;

    case "eval":
        // TODO (fase 6): kør testsættet gennem RagService og skriv resultaterne til en CSV.
        Console.WriteLine("eval er ikke lavet endnu.");
        break;

    default:
        Console.WriteLine("Brug: OkBot.Eval chunk <pdf> [json] | index <cirkulære> | eval <testsæt>");
        Console.WriteLine($"Chatmodel: {options.ChatModel}, embeddingmodel: {options.EmbeddingModel}, top-k: {options.TopK}");
        break;
}

// Læser PDF'en, chunker den og skriver chunks til en JSON-fil, så de kan tjekkes i hånden.
static void Chunk(string pdf, string output)
{
    IReadOnlyList<PdfLine> linjer = PdfLineReader.Read(pdf);
    IReadOnlyList<Bestemmelse> bestemmelser = CirkulaereParser.Parse(linjer);
    IReadOnlyList<Chunk> chunks = Chunker.Chunk(bestemmelser);

    var json = JsonSerializer.Serialize(
        chunks.Select(c => new { c.Henvisning, c.Bilag, c.Kapitel, c.Paragraf, c.Stk, c.Side, c.Overskrift, c.Tekst }),
        new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    File.WriteAllText(output, json);

    Console.WriteLine($"{linjer.Count} linjer -> {bestemmelser.Count} bestemmelser -> {chunks.Count} chunks");
    foreach (var gruppe in chunks.GroupBy(c => c.Bilag))
        Console.WriteLine($"  {(gruppe.Key is null ? "Overenskomstaftalen" : $"Bilag {gruppe.Key}"),-20} {gruppe.Count(),3} chunks");

    int[] længder = chunks.Select(c => c.Tekst.Length).Order().ToArray();
    Console.WriteLine($"Længde (tegn): min {længder[0]}, median {længder[længder.Length / 2]}, max {længder[^1]}");
    foreach (Chunk lang in chunks.Where(c => c.Tekst.Length > Chunker.DefaultMaxChars))
        Console.WriteLine($"  Over {Chunker.DefaultMaxChars} tegn: {lang.Henvisning} ({lang.Tekst.Length})");
    Console.WriteLine($"Skrevet til {Path.GetFullPath(output)}");
}
