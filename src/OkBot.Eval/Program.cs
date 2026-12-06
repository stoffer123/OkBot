using System.Text.Encodings.Web;
using System.Text.Json;
using AiToolkit.Contracts;
using AiToolkit.Providers.OpenAI;
using Microsoft.Extensions.Configuration;
using Npgsql;
using OkBot.Core;
using OkBot.Core.Chunking;
using OkBot.Core.Generering;
using OkBot.Core.Indeksering;
using OkBot.Core.Soegning;
using OpenAI.Embeddings;
using OpenAI.Responses;
using Pgvector.Npgsql;

// OkBot.Eval: kommandolinjeværktøj til chunking (fase 1), indeksering (fase 2), søgning (fase 3), svar (fase 4)
// og evaluering (fase 6).
//
//   dotnet run --project src/OkBot.Eval -- chunk data/C20260964109.pdf [chunks.json]
//   dotnet run --project src/OkBot.Eval -- index data/C20260964109.pdf --titel "CIR1H nr. 9641" --url <link> --fra 2026-04-01
//   dotnet run --project src/OkBot.Eval -- search "Hvornår kan jeg blive fyret?"
//   dotnet run --project src/OkBot.Eval -- ask "Hvornår kan jeg blive fyret?"
//   dotnet run --project src/OkBot.Eval -- eval <sti-til-testsæt>

// ---------- Opsætning ----------
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddUserSecrets<Program>()
    .AddEnvironmentVariables()
    .Build();

OkBotOptions options = config.GetSection(OkBotOptions.Section).Get<OkBotOptions>() ?? new OkBotOptions();

// Nøgle og database hentes først, når en kommando skal bruge dem, så "chunk" virker uden.
string ApiKey() => config["OpenAI:ApiKey"]
    ?? throw new InvalidOperationException("OpenAI API key is missing. Set 'OpenAI:ApiKey' in user secrets.");
string ConnectionString() => config.GetConnectionString("OkBot")
    ?? throw new InvalidOperationException("Connection string is missing. Set 'ConnectionStrings:OkBot' in user secrets.");
IAiService CreateAi() => new OpenAiService(new ResponsesClient(ApiKey()));

// ---------- Kommandoer ----------
string command = args.FirstOrDefault() ?? "";

switch (command)
{
    case "chunk":
        Chunk(args.ElementAtOrDefault(1) ?? "data/C20260964109.pdf", args.ElementAtOrDefault(2) ?? "chunks.json");
        break;

    case "index":
        await Index(args);
        break;

    case "search":
        await Search(args.ElementAtOrDefault(1) ?? throw new ArgumentException("Mangler spørgsmålet."));
        break;

    case "ask":
        await Ask(args.ElementAtOrDefault(1) ?? throw new ArgumentException("Mangler spørgsmålet."));
        break;

    case "eval":
        // TODO (fase 6): kør testsættet gennem RagService og skriv resultaterne til en CSV.
        Console.WriteLine("eval er ikke lavet endnu.");
        break;

    default:
        Console.WriteLine("Brug: OkBot.Eval chunk <pdf> [json] | index <pdf> --titel <titel> --url <link> --fra <åååå-mm-dd> | search \"<spørgsmål>\" | ask \"<spørgsmål>\" | eval <testsæt>");
        Console.WriteLine($"Chatmodel: {options.ChatModel}, embeddingmodel: {options.EmbeddingModel}, top-k: {options.TopK}");
        break;
}

// Indekserer cirkulæret: chunker PDF'en, laver embeddings og gemmer det hele i databasen.
// Samme --url igen erstatter cirkulæret; et nyt cirkulære gør de ældre ugyldige (ai-beslutninger 2.5).
async Task Index(string[] argumenter)
{
    string Argument(string navn)
    {
        int i = Array.IndexOf(argumenter, navn);
        return i >= 0 && i + 1 < argumenter.Length ? argumenter[i + 1] : throw new ArgumentException($"Mangler {navn}. Se 'OkBot.Eval' uden argumenter.");
    }

    string pdf = argumenter.ElementAtOrDefault(1) ?? throw new ArgumentException("Mangler stien til PDF'en.");
    var cirkulaere = new Cirkulaere(Argument("--titel"), Argument("--url"), DateOnly.ParseExact(Argument("--fra"), "yyyy-MM-dd"));

    await using NpgsqlDataSource dataSource = CreateDataSource();
    var repository = new ChunkRepository(dataSource);
    var embeddings = new OpenAiEmbeddingService(new EmbeddingClient(options.EmbeddingModel, ApiKey()));

    int antal = await new Indekserer(embeddings, repository).IndekserAsync(pdf, cirkulaere);
    Console.WriteLine($"{antal} chunks indekseret med {embeddings.Model} ({embeddings.Dimensions} dimensioner).");
    Console.WriteLine($"{(await repository.HentGyldigeChunksAsync()).Count} gyldige chunks i databasen.");
    foreach (var (c, gyldigTil) in await repository.HentCirkulaererAsync())
        Console.WriteLine($"  {c.Titel,-16} gælder {c.GyldigFra:yyyy-MM-dd} til {(gyldigTil is null ? "nu" : $"{gyldigTil:yyyy-MM-dd}")}  {c.SourceUrl}");
}

// Søger med alle tre metoder og viser top-k for hver, så de kan sammenlignes (eksperiment 1).
async Task Search(string spørgsmål)
{
    await using NpgsqlDataSource dataSource = CreateDataSource();
    var embeddings = new OpenAiEmbeddingService(new EmbeddingClient(options.EmbeddingModel, ApiKey()));
    Soeger soeger = await Soeger.OpretAsync(embeddings, new ChunkRepository(dataSource), options);

    foreach (Soegemetode metode in Enum.GetValues<Soegemetode>())
    {
        Soegeresultat resultat = await soeger.SoegAsync(spørgsmål, metode);
        Console.WriteLine($"{metode} (bedste cosinus-lighed {resultat.BedsteLighed:F3}, tærskel {options.MinScore:F3}):");
        if (resultat.Fundne.Count == 0)
            Console.WriteLine($"  Ingen fund: {Svar.Afvisningstekst}");
        foreach (Fund fund in resultat.Fundne)
        {
            string tekst = fund.Chunk.Tekst.ReplaceLineEndings(" ");
            Console.WriteLine($"  {fund.Score,7:F4}  {fund.Chunk.Henvisning,-40} {tekst[..Math.Min(70, tekst.Length)]}");
        }
    }
}

// Svarer på ét spørgsmål og viser svaret i det faste format: citater, forklaring, eksempel og TR/HR (ADR 0004).
// Under svaret: hvad søgningen fandt, og kaldets parametre, tokens og tid (ai-beslutninger 4.5).
async Task Ask(string spørgsmål)
{
    await using NpgsqlDataSource dataSource = CreateDataSource();
    var embeddings = new OpenAiEmbeddingService(new EmbeddingClient(options.EmbeddingModel, ApiKey()));
    Soeger soeger = await Soeger.OpretAsync(embeddings, new ChunkRepository(dataSource), options);
    Svar svar = await new RagService(CreateAi(), soeger, options).SvarAsync(spørgsmål);

    if (svar.Afvist)
        Console.WriteLine(Svar.Afvisningstekst);
    foreach (Chunk citat in svar.Citater)
        Console.WriteLine($"\"{citat.Tekst}\"\n  ({citat.Henvisning}, side {citat.Side})\n");
    if (svar.Forklaring is not null)
        Console.WriteLine($"Forklaring: {svar.Forklaring}");
    if (svar.Eksempel is not null)
        Console.WriteLine($"Eksempel: {svar.Eksempel}");
    Console.WriteLine(Svar.SpoergTrHr);

    Console.WriteLine($"\n--- Søgning (hybrid, bedste cosinus-lighed {svar.Soegning.BedsteLighed:F3}):");
    for (int i = 0; i < svar.Soegning.Fundne.Count; i++)
        Console.WriteLine($"  kilde {i + 1}: {svar.Soegning.Fundne[i].Chunk.Henvisning}");
    if (svar.Kald is { } kald)
        Console.WriteLine($"--- {kald.Model}, effort {RagService.Effort}, temperatur {options.Temperature}, max {options.MaxOutputTokens} tokens: " +
            $"{kald.Usage.InputTokens} ind, {kald.Usage.OutputTokens} ud, {kald.Duration.TotalSeconds:F1} s");
    else
        Console.WriteLine("--- Modellen blev ikke spurgt: søgningen fandt intet over tærsklen.");
}

NpgsqlDataSource CreateDataSource()
{
    var builder = new NpgsqlDataSourceBuilder(ConnectionString());
    builder.UseVector();
    return builder.Build();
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
