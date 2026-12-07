using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AiToolkit.Contracts;
using AiToolkit.Providers.OpenAI;
using Microsoft.Extensions.Configuration;
using Npgsql;
using OkBot.Core;
using OkBot.Core.Chunking;
using OkBot.Core.Evaluering;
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
//   dotnet run --project src/OkBot.Eval -- eval [data/testsaet.csv] [--blokke]
//   dotnet run --project src/OkBot.Eval -- eval [data/opfoelgninger.csv] --opfoelgninger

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

    case "eval" when args.Contains("--opfoelgninger"):
        await EvalOpfoelgninger(args.ElementAtOrDefault(1) is { } opfSti && !opfSti.StartsWith("--") ? opfSti : "data/opfoelgninger.csv");
        break;

    case "eval":
        await Eval(args.ElementAtOrDefault(1) is { } sti && !sti.StartsWith("--") ? sti : "data/testsaet.csv", args.Contains("--blokke"));
        break;

    default:
        Console.WriteLine("Brug: OkBot.Eval chunk <pdf> [json] | index <pdf> --titel <titel> --url <link> --fra <åååå-mm-dd> | search \"<spørgsmål>\" | ask \"<spørgsmål>\" | eval [testsæt] [--blokke] | eval [opfølgninger] --opfoelgninger");
        Console.WriteLine($"Chatmodel: {options.ChatModel}, embeddingmodel: {options.EmbeddingModel}, top-k: {options.TopK}");
        break;
}

// Indekserer cirkulæret: chunker PDF'en, laver embeddings og gemmer det hele i databasen.
// Samme --url igen erstatter cirkulæret; et nyt cirkulære gør de ældre ugyldige (ai-beslutninger 2.5).
// --blokke indekserer faste blokke i stedet for chunks (eksperiment 2). Brug den kun mod databasen okbot_blokke.
async Task Index(string[] argumenter)
{
    string Argument(string navn)
    {
        int i = Array.IndexOf(argumenter, navn);
        return i >= 0 && i + 1 < argumenter.Length ? argumenter[i + 1] : throw new ArgumentException($"Mangler {navn}. Se 'OkBot.Eval' uden argumenter.");
    }

    string pdf = argumenter.ElementAtOrDefault(1) ?? throw new ArgumentException("Mangler stien til PDF'en.");
    bool blokke = argumenter.Contains("--blokke");
    // Blokkene må aldrig erstatte de rigtige chunks, som botten, demoen og alle andre målinger bygger på.
    if (blokke && !Database().Contains("blokke"))
        throw new InvalidOperationException($"--blokke må kun bruges mod databasen okbot_blokke, ikke '{Database()}'. Se README, Evaluering.");
    var cirkulaere = new Cirkulaere(Argument("--titel"), Argument("--url"), DateOnly.ParseExact(Argument("--fra"), "yyyy-MM-dd"));

    await using NpgsqlDataSource dataSource = CreateDataSource();
    var repository = new ChunkRepository(dataSource);
    var embeddings = new OpenAiEmbeddingService(new EmbeddingClient(options.EmbeddingModel, ApiKey()));

    int antal = await new Indekserer(embeddings, repository).IndekserAsync(pdf, cirkulaere, blokke);
    Console.WriteLine($"{antal} {(blokke ? $"blokke på {Chunker.BlokStoerrelse} tegn" : "chunks")} indekseret med {embeddings.Model} ({embeddings.Dimensions} dimensioner).");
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
        Console.WriteLine($"--- {kald.Model}, {Indstillinger()}, max {options.MaxOutputTokens} tokens: " +
            $"{kald.Usage.InputTokens} ind, {kald.Usage.OutputTokens} ud, {kald.Duration.TotalSeconds:F1} s");
    else
        Console.WriteLine("--- Modellen blev ikke spurgt: søgningen fandt intet over tærsklen.");
}

// Kører testsættet og skriver én række pr. spørgsmål til resultater/<tidspunkt>.csv og et sammendrag i konsollen
// (ai-beslutninger, Evaluering). For hvert spørgsmål: søg med alle tre metoder (eksperiment 1), og spørg modellen
// 3 gange gennem RagService. Med --blokke (eksperiment 2) springes modellen over, og et fund er en blok.
async Task Eval(string sti, bool blokke)
{
    const int gentagelser = 3;
    List<Testspoergsmaal> testsaet = LaesTestsaet(sti);

    await using NpgsqlDataSource dataSource = CreateDataSource();
    var embeddings = new OpenAiEmbeddingService(new EmbeddingClient(options.EmbeddingModel, ApiKey()));
    Soeger soeger = await Soeger.OpretAsync(embeddings, new ChunkRepository(dataSource), options);
    RagService? rag = blokke ? null : new RagService(CreateAi(), soeger, options);

    // En blok har ingen henvisning. Hvilke chunks den rører, findes ved at skære den samme PDF igen og slå blokken op på
    // dens tekst (gavmild regel: mindst ét fælles tegn).
    Dictionary<string, IReadOnlyList<string>> blokRoerer = blokke
        ? Chunker.Blokke(Chunker.Chunk(CirkulaereParser.Parse(PdfLineReader.Read("data/C20260964109.pdf"))))
            .GroupBy(b => b.Chunk.Tekst).ToDictionary(g => g.Key, g => g.First().Henvisninger)
        : [];
    IReadOnlyCollection<string> Roerer(Chunk chunk) =>
        !blokke ? [chunk.Henvisning]
        : blokRoerer.TryGetValue(chunk.Tekst, out var henvisninger) ? henvisninger
        : throw new InvalidOperationException($"Databasen '{Database()}' indeholder ikke blokke fra PDF'en. Er den indekseret med --blokke?");

    Console.WriteLine($"Evaluerer {testsaet.Count} spørgsmål: database {Database()}, {(blokke ? "blokke, kun søgning" : Indstillinger())}");
    var raekker = new List<Raekke>();
    foreach (Testspoergsmaal t in testsaet)
    {
        Console.Write($"  {t.Id,2} {t.Spoergsmaal[..Math.Min(60, t.Spoergsmaal.Length)],-60} ");

        // Søgning med alle tre metoder. Bedste lighed er den samme for alle tre (den semantiske rangering).
        var soegninger = new Dictionary<Soegemetode, (Soegemaal? Maal, IReadOnlyList<string> Fundne)>();
        double bedsteLighed = 0;
        foreach (Soegemetode metode in Enum.GetValues<Soegemetode>())
        {
            Soegeresultat resultat = await soeger.SoegAsync(t.Spoergsmaal, metode);
            bedsteLighed = resultat.BedsteLighed;
            var fundne = resultat.Fundne.Select(f => Roerer(f.Chunk)).ToList();
            soegninger[metode] = (Maal.Soegning(fundne, t.Facit), fundne.Select(h => string.Join(" + ", h)).ToList());
        }

        // Svar: samme spørgsmål 3 gange. Et ugyldigt modelsvar er en fejl, der tælles, ikke et stop (ADR 0004).
        var forsoeg = new List<Forsoeg>();
        for (int i = 0; rag is not null && i < gentagelser; i++)
        {
            var ur = Stopwatch.StartNew();
            try
            {
                Svar svar = await rag.SvarAsync(t.Spoergsmaal);
                forsoeg.Add(new Forsoeg(svar.Citater.Select(c => c.Henvisning).ToList(), svar, null, ur.Elapsed));
            }
            catch (InvalidOperationException e)
            {
                forsoeg.Add(new Forsoeg(null, null, e.Message, ur.Elapsed));
            }
        }

        var raekke = new Raekke(t, soegninger, bedsteLighed, forsoeg);
        raekker.Add(raekke);
        Console.WriteLine(string.Join("  ", soegninger.Select(s => $"{s.Key} {(s.Value.Maal is null ? "-" : s.Value.Maal.Hit ? "hit" : "miss")}"))
            + (forsoeg.Count == 0 ? "" : $"  svar: {(raekke.Svar1 is null ? "fejl" : raekke.Svar1.Count == 0 ? "afvist" : string.Join(", ", raekke.Svar1))}"));
    }

    string fil = SkrivCsv(raekker, blokke);
    SkrivSammendrag(raekker, blokke);
    Console.WriteLine($"\nSkrevet til {Path.GetFullPath(fil)}");
}

// Én række pr. spørgsmål. Indstillingerne står i hver række, så flere kørsler kan lægges i ét regneark.
// Semikolon og UTF-8 med BOM som testsættet, så dansk Excel åbner filen rigtigt.
string SkrivCsv(List<Raekke> raekker, bool blokke)
{
    var metoder = Enum.GetValues<Soegemetode>();
    var kolonner = new List<string> { "database", "blokke", "chatmodel", "effort", "temperatur", "few-shot", "top-k",
        "id", "spørgsmål", "type", "facit", "står i cirkulæret", "bedste lighed" };
    foreach (Soegemetode m in metoder)
        kolonner.AddRange([$"{m} hit@{options.TopK}", $"{m} recall@{options.TopK}", $"{m} plads", $"{m} fundne"]);
    kolonner.AddRange(["citater", "citater i facit", "facit citeret", "afvist", "korrekt afvisning", "stabil", "fejl", "fejlbesked",
        "tokens ind", "tokens ud", "tokens ræsonnement", "sekunder", "forklaring", "eksempel", "forklaring (1-3)"]);

    var linjer = new List<string> { string.Join(";", kolonner) };
    foreach (Raekke r in raekker)
    {
        var felter = new List<string?> { Database(), JaNej(blokke), options.ChatModel,
            blokke ? null : options.ReasoningEffort.ToString(), blokke ? null : Temperatur(), blokke ? null : JaNej(options.BrugFewShot),
            options.TopK.ToString(), r.T.Id.ToString(), r.T.Spoergsmaal, r.T.Type, string.Join("|", r.T.Facit), r.T.StaarI, Tal(r.BedsteLighed) };
        foreach (Soegemetode m in metoder)
        {
            var (maal, fundne) = r.Soegninger[m];
            felter.AddRange([maal is null ? null : JaNej(maal.Hit), Tal(maal?.Recall), maal?.Plads?.ToString(), string.Join("|", fundne)]);
        }
        if (r.Forsoeg.Count > 0)
        {
            Svarmaal svarmaal = Maal.Svar(r.Svar1, r.T.Facit, r.T.ForventAfvisning);
            var kald = r.Forsoeg.Select(f => f.Svar?.Kald).OfType<AiResult>().ToList();
            Svar? svar1 = r.Forsoeg[0].Svar;
            felter.AddRange([r.Svar1 is null ? null : string.Join("|", r.Svar1), Tal(svarmaal.CitaterIFacit), Tal(svarmaal.FacitCiteret),
                r.Svar1 is null ? null : JaNej(r.Svar1.Count == 0), JaNej(svarmaal.KorrektAfvisning), JaNej(r.Stabil),
                r.Fejl.ToString(), r.Forsoeg.FirstOrDefault(f => f.Fejl is not null)?.Fejl,
                Tal(kald.Count == 0 ? null : kald.Average(k => k.Usage.InputTokens), "F0"),
                Tal(kald.Count == 0 ? null : kald.Average(k => k.Usage.OutputTokens), "F0"),
                Tal(kald.Count == 0 ? null : kald.Average(k => k.Usage.ReasoningTokens), "F0"),
                Tal(r.Forsoeg.Average(f => f.Tid.TotalSeconds), "F1"),
                svar1?.Forklaring, svar1?.Eksempel, null]);
        }
        linjer.Add(string.Join(";", felter.Select(Felt)));
    }

    Directory.CreateDirectory("resultater");
    string fil = $"resultater/{DateTime.Now:yyyy-MM-dd-HHmm}.csv";
    if (File.Exists(fil))
        fil = $"resultater/{DateTime.Now:yyyy-MM-dd-HHmmss}.csv";
    File.WriteAllLines(fil, linjer, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    return fil;
}

// Sammendraget: søgemål pr. spørgsmålstype for hver metode og svarmål i alt (ai-beslutninger, Evaluering).
void SkrivSammendrag(List<Raekke> raekker, bool blokke)
{
    var metoder = Enum.GetValues<Soegemetode>();
    Console.WriteLine($"\nSøgning: hit@{options.TopK} og recall@{options.TopK} pr. type (kun spørgsmål med facit)");
    Console.WriteLine($"  {"type",-20} {"n",3}" + string.Concat(metoder.Select(m => $"  {m,14}")));
    foreach (var gruppe in raekker.GroupBy(r => r.T.Type).Append(raekker.GroupBy(_ => "i alt").Single()))
    {
        var medFacit = gruppe.Where(r => r.T.Facit.Count > 0).ToList();
        if (medFacit.Count == 0)
            continue;
        Console.WriteLine($"  {gruppe.Key,-20} {medFacit.Count,3}" + string.Concat(metoder.Select(m =>
        {
            var maal = medFacit.Select(r => r.Soegninger[m].Maal!).ToList();
            return $"  {$"{maal.Count(x => x.Hit)}/{maal.Count} {Tal(maal.Average(x => x.Recall))}",14}";
        })));
    }
    if (blokke)
        return;

    var svarmaal = raekker.Select(r => Maal.Svar(r.Svar1, r.T.Facit, r.T.ForventAfvisning)).ToList();
    var kald = raekker.SelectMany(r => r.Forsoeg).Select(f => f.Svar?.Kald).OfType<AiResult>().ToList();
    var medCitater = svarmaal.Where(s => s.CitaterIFacit is not null).ToList();
    var medFacitCiteret = svarmaal.Where(s => s.FacitCiteret is not null).ToList();
    var skalAfvises = raekker.Where(r => r.T.ForventAfvisning).ToList();
    Console.WriteLine($"\nSvar (svar nr. 1, {Indstillinger()})");
    Console.WriteLine($"  citater i facit       {Tal(medCitater.Count == 0 ? null : medCitater.Average(s => s.CitaterIFacit!.Value))}  (gennemsnit over {medCitater.Count} svar med citater)");
    Console.WriteLine($"  facit citeret         {Tal(medFacitCiteret.Count == 0 ? null : medFacitCiteret.Average(s => s.FacitCiteret!.Value))}  (gennemsnit over {medFacitCiteret.Count} spørgsmål med facit)");
    Console.WriteLine($"  korrekt afvisning     {svarmaal.Count(s => s.KorrektAfvisning)}/{raekker.Count}  (heraf afvist, når den skulle: {skalAfvises.Count(r => r.Svar1 is { Count: 0 })}/{skalAfvises.Count})");
    Console.WriteLine($"  stabil                {raekker.Count(r => r.Stabil)}/{raekker.Count}");
    Console.WriteLine($"  fejl                  {raekker.Sum(r => r.Fejl)} af {raekker.Sum(r => r.Forsoeg.Count)} svar");
    if (kald.Count > 0)
        Console.WriteLine($"  pr. svar              {kald.Average(k => k.Usage.InputTokens):F0} tokens ind, {kald.Average(k => k.Usage.OutputTokens):F0} ud " +
            $"({kald.Average(k => k.Usage.ReasoningTokens):F0} ræsonnement), {raekker.SelectMany(r => r.Forsoeg).Average(f => f.Tid.TotalSeconds):F1} s");
}

// Måler omskrivningen af opfølgninger (ADR 0005). For hver samtale: svar på første spørgsmål, svar på opfølgningen
// med samtalen, og søg med opfølgningen rå, som før omskrivningen. Rå mod omskrevet ændrer kun én ting. Hver samtale
// køres én gang: det er søgningens forbedring, der måles, ikke stabiliteten.
async Task EvalOpfoelgninger(string sti)
{
    var samtaler = File.ReadAllLines(sti).Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Split(';'))
        .Select(f => (Id: f[0], Foerste: f[1], Opfoelgning: f[2], Slags: f[3],
            Facit: (IReadOnlyCollection<string>)f[4].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        .ToList();

    await using NpgsqlDataSource dataSource = CreateDataSource();
    var embeddings = new OpenAiEmbeddingService(new EmbeddingClient(options.EmbeddingModel, ApiKey()));
    Soeger soeger = await Soeger.OpretAsync(embeddings, new ChunkRepository(dataSource), options);
    var rag = new RagService(CreateAi(), soeger, options);

    Console.WriteLine($"Evaluerer {samtaler.Count} opfølgninger: database {Database()}, {Indstillinger()}");
    var kolonner = new[] { "database", "chatmodel", "effort", "temperatur", "few-shot", "top-k", "id", "første spørgsmål", "opfølgning",
        "slags", "facit", "første svar", "selvstændigt spørgsmål", $"rå hit@{options.TopK}", $"rå recall@{options.TopK}", "rå plads", "rå fundne",
        $"omskrevet hit@{options.TopK}", $"omskrevet recall@{options.TopK}", "omskrevet plads", "omskrevet fundne",
        "citater", "citater i facit", "facit citeret", "afvist", "fejl", "sekunder", "forklaring" };
    var linjer = new List<string> { string.Join(";", kolonner) };
    var resultater = new List<(Soegemaal Raa, Soegemaal? Omskrevet, Svarmaal Svar)>();

    foreach (var s in samtaler)
    {
        Svar foerste = await rag.SvarAsync(s.Foerste);
        var ur = Stopwatch.StartNew();
        Svar? opfoelgning = null;
        string? fejl = null;
        try
        {
            opfoelgning = await rag.SvarAsync(s.Opfoelgning, [new Tur(s.Foerste, foerste)]);
        }
        catch (InvalidOperationException e)
        {
            fejl = e.Message;
        }
        TimeSpan tid = ur.Elapsed;

        // Rå: opfølgningen søgt, som brugeren skrev den. Det er sådan, det virkede før ADR 0005.
        var raaFundne = (await soeger.SoegAsync(s.Opfoelgning)).Fundne.Select(f => (IReadOnlyCollection<string>)[f.Chunk.Henvisning]).ToList();
        var omskrevetFundne = opfoelgning?.Soegning.Fundne.Select(f => (IReadOnlyCollection<string>)[f.Chunk.Henvisning]).ToList();
        Soegemaal raa = Maal.Soegning(raaFundne, s.Facit)!;
        Soegemaal? omskrevet = omskrevetFundne is null ? null : Maal.Soegning(omskrevetFundne, s.Facit);
        IReadOnlyCollection<string>? citater = opfoelgning?.Citater.Select(c => c.Henvisning).ToList();
        Svarmaal svarmaal = Maal.Svar(citater, s.Facit, forventAfvisning: false);
        resultater.Add((raa, omskrevet, svarmaal));

        Console.WriteLine($"  {s.Id} {s.Opfoelgning,-45} rå {(raa.Hit ? "hit " : "miss")}  omskrevet {(omskrevet is null ? "fejl" : omskrevet.Hit ? "hit " : "miss")}  " +
            $"„{opfoelgning?.SelvstaendigtSpoergsmaal ?? fejl}“");

        string Fundne(IEnumerable<IReadOnlyCollection<string>>? fundne) => fundne is null ? "" : string.Join("|", fundne.Select(f => f.First()));
        var felter = new List<string?> { Database(), options.ChatModel, options.ReasoningEffort.ToString(), Temperatur(), JaNej(options.BrugFewShot),
            options.TopK.ToString(), s.Id, s.Foerste, s.Opfoelgning, s.Slags, string.Join("|", s.Facit),
            foerste.Afvist ? "afvist" : string.Join("|", foerste.Citater.Select(c => c.Henvisning)), opfoelgning?.SelvstaendigtSpoergsmaal,
            JaNej(raa.Hit), Tal(raa.Recall), raa.Plads?.ToString(), Fundne(raaFundne),
            omskrevet is null ? null : JaNej(omskrevet.Hit), Tal(omskrevet?.Recall), omskrevet?.Plads?.ToString(), Fundne(omskrevetFundne),
            citater is null ? null : string.Join("|", citater), Tal(svarmaal.CitaterIFacit), Tal(svarmaal.FacitCiteret),
            citater is null ? null : JaNej(citater.Count == 0), fejl, Tal(tid.TotalSeconds, "F1"), opfoelgning?.Forklaring };
        linjer.Add(string.Join(";", felter.Select(Felt)));
    }

    Directory.CreateDirectory("resultater");
    string fil = $"resultater/{DateTime.Now:yyyy-MM-dd-HHmm}-opfoelgninger.csv";
    File.WriteAllLines(fil, linjer, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

    var medCitater = resultater.Where(r => r.Svar.CitaterIFacit is not null).ToList();
    Console.WriteLine($"\nSøgning med opfølgningen, hit@{options.TopK} og recall@{options.TopK}:");
    Console.WriteLine($"  rå          {resultater.Count(r => r.Raa.Hit)}/{resultater.Count}  {Tal(resultater.Average(r => r.Raa.Recall))}");
    Console.WriteLine($"  omskrevet   {resultater.Count(r => r.Omskrevet?.Hit == true)}/{resultater.Count}  {Tal(resultater.Average(r => r.Omskrevet?.Recall ?? 0))}");
    Console.WriteLine($"Svar på opfølgningen: citater i facit {Tal(medCitater.Count == 0 ? null : medCitater.Average(r => r.Svar.CitaterIFacit!.Value))}, " +
        $"facit citeret {Tal(resultater.Average(r => r.Svar.FacitCiteret ?? 0))}, afvist {resultater.Count - medCitater.Count}/{resultater.Count}");
    Console.WriteLine($"\nSkrevet til {Path.GetFullPath(fil)}");
}

// Testsættet: id;spørgsmål;type;forventede henvisninger;står i cirkulæret. Facit er adskilt af "|".
static List<Testspoergsmaal> LaesTestsaet(string sti) =>
    File.ReadAllLines(sti).Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Split(';')).Select(f =>
        new Testspoergsmaal(int.Parse(f[0]), f[1], f[2], f[3].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), f[4]))
    .ToList();

string Database() => new NpgsqlConnectionStringBuilder(ConnectionString()).Database ?? "";

// Kun None tager temperatur (ai-beslutninger 4.5).
string Temperatur() => options.ReasoningEffort == ReasoningEffort.None ? Tal(options.Temperature)! : "modellens standard";

string Indstillinger() => $"effort {options.ReasoningEffort}, temperatur {Temperatur()}, few-shot {JaNej(options.BrugFewShot)}";

static string JaNej(bool b) => b ? "ja" : "nej";

// Tal med dansk decimalkomma, så Excel læser dem som tal.
static string? Tal(double? tal, string format = "0.###") => tal?.ToString(format, CultureInfo.GetCultureInfo("da-DK"));

// Et felt med semikolon, anførselstegn eller linjeskift sættes i anførselstegn.
static string Felt(string? tekst) =>
    tekst is null ? ""
    : tekst.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{tekst.Replace("\"", "\"\"")}\""
    : tekst;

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

/// <summary>Én række i testsættet.</summary>
/// <param name="StaarI">"ja", "nej" eller "delvist". "Delvist" regnes som "ja": svaret skal citere facit (ai-beslutninger).</param>
record Testspoergsmaal(int Id, string Spoergsmaal, string Type, IReadOnlyList<string> Facit, string StaarI)
{
    public bool ForventAfvisning => StaarI == "nej";
}

/// <summary>Ét af de gentagne svar. Citater er null ved en fejl (ugyldigt modelsvar).</summary>
record Forsoeg(IReadOnlyCollection<string>? Citater, Svar? Svar, string? Fejl, TimeSpan Tid);

/// <summary>Resultatet for ét spørgsmål.</summary>
record Raekke(
    Testspoergsmaal T,
    Dictionary<Soegemetode, (Soegemaal? Maal, IReadOnlyList<string> Fundne)> Soegninger,
    double BedsteLighed,
    List<Forsoeg> Forsoeg)
{
    /// <summary>Svar nr. 1, som de andre mål end stabilitet bruges på. Null ved en fejl.</summary>
    public IReadOnlyCollection<string>? Svar1 => Forsoeg.FirstOrDefault()?.Citater;
    public bool Stabil => Maal.Stabil(Forsoeg.Select(f => f.Citater).ToList());
    public int Fejl => Forsoeg.Count(f => f.Fejl is not null);
}
