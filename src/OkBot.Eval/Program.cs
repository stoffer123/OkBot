using AiToolkit.Contracts;
using AiToolkit.Providers.OpenAI;
using Microsoft.Extensions.Configuration;
using OkBot.Core;
using OpenAI.Responses;

// OkBot.Eval: kommandolinjeværktøj til indeksering (fase 2) og evaluering (fase 6).
//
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

string apiKey = config["OpenAI:ApiKey"]
    ?? throw new InvalidOperationException("OpenAI API key is missing. Set 'OpenAI:ApiKey' in user secrets.");
string connectionString = config.GetConnectionString("OkBot")
    ?? throw new InvalidOperationException("Connection string is missing. Set 'ConnectionStrings:OkBot' in user secrets.");

IAiService ai = new OpenAiService(new ResponsesClient(apiKey));

// ---------- Kommandoer ----------
string command = args.FirstOrDefault() ?? "";

switch (command)
{
    case "index":
        // TODO (fase 1-2): læs cirkulæret, chunk det, lav embeddings og gem i databasen.
        Console.WriteLine("index er ikke lavet endnu.");
        break;

    case "eval":
        // TODO (fase 6): kør testsættet gennem RagService og skriv resultaterne til en CSV.
        Console.WriteLine("eval er ikke lavet endnu.");
        break;

    default:
        Console.WriteLine("Brug: OkBot.Eval index <cirkulære> | eval <testsæt>");
        Console.WriteLine($"Chatmodel: {options.ChatModel}, embeddingmodel: {options.EmbeddingModel}, top-k: {options.TopK}");
        break;
}
