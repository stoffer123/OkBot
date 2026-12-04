using AiToolkit.Contracts;
using AiToolkit.Providers.OpenAI;
using MudBlazor.Services;
using OkBot.Core;
using OkBot.Web.Components;
using OpenAI.Responses;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddMudServices();

// Indstillinger fra sektionen "OkBot" i appsettings.json
builder.Services.Configure<OkBotOptions>(builder.Configuration.GetSection(OkBotOptions.Section));

// Hemmeligheder: user secrets lokalt, miljøvariabler i drift. Aldrig i appsettings.json.
string apiKey = builder.Configuration["OpenAI:ApiKey"]
    ?? throw new InvalidOperationException("OpenAI API key is missing. Set 'OpenAI:ApiKey' in user secrets.");
string connectionString = builder.Configuration.GetConnectionString("OkBot")
    ?? throw new InvalidOperationException("Connection string is missing. Set 'ConnectionStrings:OkBot' in user secrets.");

// AiToolkit
builder.Services.AddSingleton(new ResponsesClient(apiKey));
builder.Services.AddSingleton<IAiService, OpenAiService>();

// TODO (fase 2-4): registrér embeddings, ChunkRepository og RagService her.
// connectionString bruges af ChunkRepository.
_ = connectionString;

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
