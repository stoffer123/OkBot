# OkBot

En kildetro chatbot til overenskomsten for konstabelgruppen (M100) i Hæren. OkBot finder de relevante bestemmelser med hybrid search (vektorsøgning og nøgleordssøgning), citerer dem ordret med kildehenvisning og forklarer forsigtigt. Den tolker ikke og henviser altid til kilden, tillidsrepræsentant eller HR.

Eksamensprojekt i Programmering af AI.

## Struktur

| Mappe | Indhold |
| --- | --- |
| `src/OkBot.Core` | RAG-logikken: chunking, indeksering, søgning og `RagService`. Bruges af både Web og Eval |
| `src/OkBot.Web` | Blazor Server-appen med MudBlazor, som brugerne chatter i |
| `src/OkBot.Eval` | Konsolprogram til chunking, indeksering, søgning og svar på spørgsmål og evaluering med testsættet |
| `tests/OkBot.Tests` | Tests af chunking, indeksering, søgning, generering og evalueringens mål, bl.a. stikprøver på den rigtige PDF |
| `data/testsaet.csv` | Testsættet: spørgsmål, type og facit |
| `data/opfoelgninger.csv` | 5 samtaler med opfølgning til målingen af omskrivningen (ADR 0005) |
| `resultater/` | Én CSV pr. evalueringskørsel. Det er projektets empiri |
| `db/schema.sql` | Databaseskemaet. Docker kører det ved første start |
| `docker-compose.yml` | PostgreSQL 17 med pgvector |

OkBot bygger på [AiToolkit](https://github.com/stoffer123/AiToolkit), som skal ligge ved siden af OkBot:

```
source\repos\AiToolkit
source\repos\OkBot
```

Ligger AiToolkit et andet sted, så angiv stien: `dotnet build -p:AiToolkitDir=C:\sti\til\AiToolkit\`

## Kom i gang

Kræver .NET 10 SDK og Docker Desktop.

**1. Start databasen**

```
copy .env.example .env        # vælg dit eget password i .env
docker compose up -d
```

**2. Sæt hemmeligheder** (én gang, gælder både Web og Eval)

```
cd src\OkBot.Web
dotnet user-secrets set "OpenAI:ApiKey" "<din nøgle>"
dotnet user-secrets set "ConnectionStrings:OkBot" "Host=localhost;Port=5432;Database=okbot;Username=okbot;Password=<password fra .env>"
```

**3. Indeksér cirkulæret og start appen**

```
dotnet run --project src\OkBot.Eval -- index data\C20260964109.pdf --titel "CIR1H nr. 9641" --url https://www.retsinformation.dk/eli/retsinfo/2026/9641 --fra 2026-04-01
dotnet run --project src\OkBot.Web
```

Indekseringen chunker PDF'en, laver embeddings og gemmer det hele i databasen. `--fra` er datoen, cirkulæret har virkning fra (§ 27). Kør kommandoen igen med samme `--url`, og cirkulæret erstattes uden dubletter. Et nyt cirkulære med senere `--fra` gør de ældre ugyldige, så de aldrig citeres.

## Chunking af cirkulæret

Chunk-kommandoen kræver hverken API-nøgle eller database. Den læser PDF'en og skriver alle chunks til en JSON-fil, så de kan tjekkes i hånden:

```
dotnet run --project src\OkBot.Eval -- chunk data\C20260964109.pdf chunks.json
dotnet test
```

Databasetestene starter selv en midlertidig PostgreSQL med Testcontainers, så Docker Desktop skal køre under `dotnet test`. De rører ikke databasen fra docker-compose.

Strategien står i [ADR 0001](docs/adr/0001-chunking-strategi.md). Alle valg, der påvirker svarkvaliteten, er samlet i [AI-beslutninger](docs/ai-beslutninger.md). Koden ligger i `src/OkBot.Core/Chunking`.

## Søgning (hybrid search)

Søg i det indekserede cirkulære med alle tre metoder på én gang, så de kan sammenlignes:

```
dotnet run --project src\OkBot.Eval -- search "Hvornår kan jeg blive fyret?"
```

Udskriften viser top-k for semantisk søgning (pgvector), BM25 (i C#) og hybrid (RRF) samt den bedste cosinus-lighed, som tærsklen `MinScore` måler på. Nævner spørgsmålet en paragraf (fx "Bilag 6, § 8"), slås den op direkte og står først med scoren ∞ ([ADR 0003](docs/adr/0003-direkte-opslag-af-henvisninger.md)). Koden ligger i `src/OkBot.Core/Soegning`, og valget af BM25 i C# står i [ADR 0002](docs/adr/0002-bm25-i-csharp.md).

## Svar (generering)

Stil et spørgsmål og få svaret i det faste format: citater, forklaring, eksempel og TR/HR:

```
dotnet run --project src\OkBot.Eval -- ask "Hvor lang tids varsel skal jeg have, hvis de vil af med mig?"
```

Modellen får de top-k chunks fra hybrid search nummereret 1 til k og svarer i JSON med de numre, der svarer på spørgsmålet. Koden citerer så hele chunks ordret, så modellen aldrig selv skriver et citat. Er listen tom, er det en afvisning med en fast tekst ([ADR 0004](docs/adr/0004-modellen-peger-koden-citerer.md)). Under svaret står, hvad søgningen fandt, og kaldets tokens og tid. Koden ligger i `src/OkBot.Core/Generering`.

## Opfølgninger

Brugeren kan spørge videre til et svar. En opfølgning som "Hvad hvis jeg selv vil sige op?" skrives først om af modellen til et selvstændigt spørgsmål, og det er det, der søges og svares på ([ADR 0005](docs/adr/0005-opfoelgning-omskrives-foer-soegning.md)). Svaret viser "Søgte efter: …", så brugeren kan se, om botten forstod spørgsmålet. Samtalen huskes kun, mens fanen er åben.

Omskrivningen måles med `data/opfoelgninger.csv`, der sammenligner søgning med opfølgningen rå og omskrevet:

```
dotnet run --project src\OkBot.Eval -- eval --opfoelgninger
```

## Brugerflade

`OkBot.Web` er en Blazor Server-app. Den kalder samme `RagService` som konsolprogrammet, og nøglen bliver på serveren. Chatvinduet (`ChatWindow<TReply>`) og citatboksen (`Citation`) kommer fra `AiToolkit.Blazor` i AiToolkit-repoet ved siden af. `SvarVisning` viser citaterne ordret med henvisning og side, forklaringen markeret som OkBots ord og TR/HR nederst (ai-beslutninger 5.1). Søgeren bygges ved opstart, så databasen skal køre, før appen startes. Hvert spørgsmål giver én log-linje i konsollen.

## Evaluering

Evalueringen kører testsættet og skriver én række pr. spørgsmål til `resultater/<dato-tid>.csv` og et sammendrag i konsollen:

```
dotnet run --project src\OkBot.Eval -- eval
```

For hvert spørgsmål søger den med alle tre metoder (hit@4, recall@4, plads) og spørger modellen 3 gange (citater mod facit, afvisning, stabilitet, tokens og tid). Et ugyldigt modelsvar bliver en række med "fejl", og kørslen fortsætter. Kolonnen "forklaring (1-3)" udfyldes i hånden i hovedkørslen. Målene og eksperimenterne er forklaret i [AI-beslutninger](docs/ai-beslutninger.md#evaluering-fase-6-sådan-vises-det-at-valgene-virker), og beregningerne ligger i `src/OkBot.Core/Evaluering`.

Hvert eksperiment ændrer én indstilling med en miljøvariabel. CSV-filen viser indstillingerne i hver række:

| Kørsel | Miljøvariabel | Kommando |
| --- | --- | --- |
| Hovedkørsel | ingen | `eval` |
| Eksperiment 3: uden few-shot | `$env:OkBot__BrugFewShot = "false"` | `eval` |
| Eksperiment 4a: temperatur 1 | `$env:OkBot__Temperature = "1"` | `eval` |
| Eksperiment 4b: effort Low | `$env:OkBot__ReasoningEffort = "Low"` | `eval` |
| Eksperiment 2: faste blokke | `$env:ConnectionStrings__OkBot = "...;Database=okbot_blokke;..."` | `eval --blokke` |

Eksperiment 1 (semantisk / BM25 / hybrid) er med i alle kørsler. Fjern variablen igen efter kørslen, fx `Remove-Item Env:OkBot__BrugFewShot`, ellers gælder den også for den næste.

**Eksperiment 2** bruger sin egen database, så de rigtige chunks aldrig erstattes af blokke. Opret den én gang:

```
docker exec okbot-db psql -U okbot -d okbot -c "CREATE DATABASE okbot_blokke"
docker exec okbot-db psql -U okbot -d okbot_blokke -f /docker-entrypoint-initdb.d/01-schema.sql
```

Indeksér så blokkene og kør evalueringen mod den (`index --blokke` nægter at køre mod en database, der ikke hedder noget med "blokke"):

```
$env:ConnectionStrings__OkBot = "Host=localhost;Port=5432;Database=okbot_blokke;Username=okbot;Password=<password fra .env>"
dotnet run --project src\OkBot.Eval -- index data\C20260964109.pdf --titel "CIR1H nr. 9641" --url https://www.retsinformation.dk/eli/retsinfo/2026/9641 --fra 2026-04-01 --blokke
dotnet run --project src\OkBot.Eval -- eval --blokke
Remove-Item Env:ConnectionStrings__OkBot
```

## Hemmeligheder

API-nøglen og database-passwordet ligger aldrig i koden eller i `appsettings.json`:

- Lokalt: user secrets (de to projekter deler samme `UserSecretsId`) og `.env` til Docker.
- I drift: miljøvariablerne `OpenAI__ApiKey` og `ConnectionStrings__OkBot`.
- `.env` er i `.gitignore`.

Brug separate API-nøgler til udvikling og drift, og sæt et forbrugsloft på OpenAI-kontoen.

## Indstillinger

Modelnavne og søgeparametre står i sektionen `OkBot` i `appsettings.json`, så de kan ændres uden ny kode:

| Indstilling | Standard | Betydning |
| --- | --- | --- |
| `ChatModel` | `gpt-6-luna` | Modellen, der skriver forklaringen |
| `EmbeddingModel` | `text-embedding-3-small` | Skal passe til `vector(1536)` i skemaet |
| `TopK` | 4 | Antal chunks, der sendes til modellen |
| `MinScore` | 0.0 | Laveste cosinus-lighed for bedste match, før OkBot svarer "det kan jeg ikke finde". 0 = slået fra, og den bliver slået fra (ai-beslutninger 3.6) |
| `ReasoningEffort` | `None` | Modellens reasoning effort. Eksperiment 4 bruger `Low` |
| `Temperature` | 0.0 | Bruges kun med reasoning effort `None` |
| `BrugFewShot` | `true` | Om prompten har few-shot eksemplerne. Eksperiment 3 slår dem fra |
| `MaxOutputTokens` | 1500 | Øvre grænse for svarets længde |

## Nulstil databasen

Ændrer du `db/schema.sql`, så slet databasen og start forfra. Det sletter alle data:

```
docker compose down -v
docker compose up -d
```
