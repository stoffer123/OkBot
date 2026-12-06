using AiToolkit.Contracts;
using AiToolkit.Providers.OpenAI;
using MudBlazor.Services;
using Npgsql;
using OkBot.Core;
using OkBot.Core.Generering;
using OkBot.Core.Indeksering;
using OkBot.Core.Soegning;
using OkBot.Web.Components;
using OpenAI.Embeddings;
using OpenAI.Responses;
using Pgvector.Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddMudServices();

// Indstillinger fra sektionen "OkBot" i appsettings.json
OkBotOptions options = builder.Configuration.GetSection(OkBotOptions.Section).Get<OkBotOptions>() ?? new OkBotOptions();

// Hemmeligheder: user secrets lokalt, miljøvariabler i drift. Aldrig i appsettings.json.
// Blazor Server kører koden på serveren, så nøglen når aldrig browseren.
string apiKey = builder.Configuration["OpenAI:ApiKey"]
    ?? throw new InvalidOperationException("OpenAI API key is missing. Set 'OpenAI:ApiKey' in user secrets.");
string connectionString = builder.Configuration.GetConnectionString("OkBot")
    ?? throw new InvalidOperationException("Connection string is missing. Set 'ConnectionStrings:OkBot' in user secrets.");

// Database med pgvector
var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
dataSourceBuilder.UseVector();
NpgsqlDataSource dataSource = dataSourceBuilder.Build();

// Søgeren oprettes én gang ved opstart og deles af alle brugere: BM25-indekset er kun læsbart (ADR 0002).
// Kører databasen ikke, fejler appen her og ikke midt i en samtale. Et nyt cirkulære kræver genstart.
var embeddings = new OpenAiEmbeddingService(new EmbeddingClient(options.EmbeddingModel, apiKey));
Soeger soeger = await Soeger.OpretAsync(embeddings, new ChunkRepository(dataSource), options);

builder.Services.AddSingleton(options);
builder.Services.AddSingleton(soeger);
builder.Services.AddSingleton<IAiService>(new OpenAiService(new ResponsesClient(apiKey)));
builder.Services.AddSingleton<RagService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
