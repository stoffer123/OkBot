# Plan for eksamensprojektet: kildetro overenskomst-chatbot

> **Oprindelig plan (28/11), rettes ikke længere.** Gældende beslutninger står i [ai-beslutninger.md](ai-beslutninger.md) og [docs/adr/](adr/). Fasestatus står i [CLAUDE.md](../CLAUDE.md).

Nov 28, 2026 · @Christopher

## Overblik

Projektet deles i 8 faser, hvor hver fase leverer noget, du kan vise eller måle, og hver fase følger direkte et metodevalg i casen. Så kan du til eksamen sige "jeg valgte X i casen, sådan byggede jeg det, og sådan virkede det".

Eksamen består af tre dele med én samlet karakter:

| Del | Status | Hvad den kræver |
| --- | --- | --- |
| Erhvervscase (PDF, max 4.800 tegn) | Skrevet, gældende version er din .docx | Problemstilling, problemformulering, metodevalg |
| Programmet | Skal bygges | En kørende RAG-chatbot, der citerer ordret med kilde |
| Mundtlig eksamen (30 min, Zoom) | Skal forberedes | 6-8 min præsentation, derefter samtale om løsning og fag |

Analysen og konklusionen skrives ikke i casen. De bygger på resultaterne fra testsættet (fase 6) og præsenteres mundtligt. Derfor skal programmet logge og måle fra starten, ikke kun virke.

## Faserne

Faserne bygger oven på hinanden, så hver fase kan testes, før den næste starter.

| # | Fase | Leverer | Kursusemne | Metodevalg i casen |
| --- | --- | --- | --- | --- |
| 0 | Opsætning og udvidelse af AiToolkit | Selvstændig løsning, chat-komponentbibliotek, AiToolkit med embeddings og effort "none" | OpenAI API, API-nøgler | "OpenAI API og API-nøgler" |
| 1 | Data og chunking | Cirkulæret som chunks med metadata (JSON) | RAG, chunking | "Chunking og vektordatabase" |
| 2 | Indeksering | PostgreSQL med pgvector og fuldtekstindeks, fyldt med chunks | Embeddings, vektordatabaser | "Chunking og vektordatabase" |
| 3 | Retrieval | Hybrid search, der returnerer top-k chunks | Hybrid search | "Hybrid search" |
| 4 | Generering | Svar i fast format med ordret citat | System instructions, kontekst, few-shot, parametre | "Prompting", "Modelvalg og parametre" |
| 5 | Brugerflade | Selvstændig Blazor-app med citat og kilde | REST-baserede webservices | "OpenAI API og API-nøgler" (nøglen på serveren) |
| 6 | Evaluering | Konsolprogram, der kører testsættet og skriver CSV | Alle ovenstående | "Empiri" |
| 7 | Analyse, konklusion, præsentation | Manus og demo til 6-8 min | Hele faget | Problemformuleringen |

### Fase 0: Opsætning og genbrug

- [ ] Opret en selvstændig løsning i sit eget repo, adskilt fra kursusopgaverne, med tre projekter:
  - [ ] `OverenskomstChat.Core`: klassebibliotek med chunking, indeks, BM25, hybrid search og `RagService`
  - [ ] `OverenskomstChat.Web`: Blazor Server med MudBlazor, den app du viser til eksamen
  - [ ] `OverenskomstChat.Eval`: konsolprogram, der kører testsættet
- [ ] Træk chat-komponenterne ud af Gui.Web i et lille Razor-komponentbibliotek (Razor Class Library), fx `AiToolkit.Blazor`, med `ChatWindow`. Lad Gui.Web bruge biblioteket bagefter, så de gamle opgaver stadig virker
- [ ] Referer AiToolkit og komponentbiblioteket fra den nye løsning. Gui.Web bruger i dag en relativ sti (`..\..\..\AiToolkit`), så læg repoerne side om side, eller brug et git submodule
- [ ] Behold nøglehåndteringen, du allerede har: `OpenAI:ApiKey` fra user secrets i udvikling og miljøvariabel i drift. Opret separate nøgler og et forbrugsloft
- [ ] AiToolkit: tilføj `ReasoningEffort.None`. Enum'en har i dag kun Low, Medium og High, og casen bygger på "none"
- [ ] AiToolkit: `OpenAiModels` markerer gpt-6-luna med `SupportsSampling: false`, så `Validate` afviser temperatur. Ret reglen, så temperatur er tilladt, når effort er None
- [ ] AiToolkit: tilføj embeddings, fx `IEmbeddingService` og `OpenAiEmbeddingService` med `EmbeddingClient` fra samme OpenAI-pakke (2.14.0)
- [ ] AiToolkit: lad svaret også returnere token-forbrug (`ResponseResult.Usage`) til evalueringen af tid og pris
- [ ] Prøv det af i AiToolkit.Sandbox: ét kald til gpt-6-luna med effort None og temperatur 0, og ét embedding-kald

### Infrastruktur: database og konfiguration

Jeg anbefaler PostgreSQL med udvidelsen pgvector, kørt lokalt i Docker. Én database dækker både vektorsøgning, fuldtekstsøgning på dansk og metadata i almindelige kolonner. Det er præcis det, casen lover under "Chunking og vektordatabase" og "Hybrid search".

| Mulighed | Fordel for din case | Ulempe |
| --- | --- | --- |
| **PostgreSQL + pgvector (anbefalet)** | Vektor, fuldtekst og metadata i samme tabel, SQL til kildeopslag, Npgsql og Pgvector-pakker til .NET | Indbygget fuldtekst-rangering er ikke ægte BM25 |
| Qdrant | Bygget til vektorer, har hybrid search med sparse vectors | Metadata som JSON-payload, en ekstra tjeneste at forklare |
| Chroma | Simpel at komme i gang med | Lavet til Python, svag .NET-klient |
| FAISS (nævnt i kursusmaterialet) | Hurtig vektorsøgning | Et bibliotek, ikke en database: ingen metadata eller persistens, og ikke til .NET |

**Tabeller.** Metadata ligger i almindelige kolonner, så kildehenvisningen kommer fra databasen og ikke fra modellen.

```sql
CREATE EXTENSION IF NOT EXISTS vector;

CREATE TABLE documents (
  id          serial PRIMARY KEY,
  title       text NOT NULL,      -- cirkulærets titel
  source_url  text NOT NULL,      -- link til Retsinformation
  valid_from  date NOT NULL,
  valid_to    date,               -- NULL = gælder stadig
  imported_at timestamptz DEFAULT now()
);

CREATE TABLE chunks (
  id          serial PRIMARY KEY,
  document_id int  NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
  chapter     text,
  paragraph   text NOT NULL,      -- fx "§ 12"
  stk         text,               -- fx "stk. 2"
  page        int,
  heading     text,
  content     text NOT NULL,      -- den ordrette tekst, som citeres
  embedding   vector(1536),       -- text-embedding-3-small
  tsv         tsvector GENERATED ALWAYS AS
              (to_tsvector('danish', coalesce(heading,'') || ' ' || content)) STORED
);

CREATE INDEX ON chunks USING hnsw (embedding vector_cosine_ops);
CREATE INDEX ON chunks USING gin (tsv);
```

- [ ] Lav en `docker-compose.yml` med billedet `pgvector/pgvector` (PostgreSQL 17), en navngiven volume, så data overlever genstart, og port 5432
- [ ] Læg ovenstående i `db/schema.sql`, og lad Docker køre den ved første start (`docker-entrypoint-initdb.d`)
- [ ] Tilføj `Npgsql` og `Pgvector` til `OverenskomstChat.Core`, og lav en `ChunkRepository` med `InsertAsync`, `VectorSearchAsync` og `KeywordSearchAsync`
- [ ] Filtrér altid på gyldighed (`valid_to IS NULL OR valid_to >= current_date`), så en udløbet overenskomst aldrig citeres
- [ ] Konfiguration i `appsettings.json`: modelnavne, top-k, tærskel og temperatur, så de kan ændres uden ny kode
- [ ] Hemmeligheder uden for koden: `ConnectionStrings:Overenskomst` og `OpenAI:ApiKey` i user secrets lokalt og som miljøvariabler i drift. Database-password i en `.env` til Docker, som står i `.gitignore`
- [ ] Lav en `README` med de tre kommandoer, der starter det hele: `docker compose up -d`, indeksering og `dotnet run`. Det er også din nødplan, hvis noget driller på eksamensdagen

### Fase 1: Data og chunking

- [ ] Hent det gældende cirkulære fra Retsinformation (PDF eller HTML) og notér gyldighedsperioden
- [ ] Udtræk teksten og bevar strukturen: kapitel, paragraf, stykke og side
- [ ] Chunk efter cirkulærets egen struktur, så én chunk er én bestemmelse. Lange paragraffer deles på stykker
- [ ] Giv hver chunk metadata: dokument, paragraf, stk., side, gyldighedsperiode, kilde-id
- [ ] Gem chunks som JSON, og tjek 10 tilfældige chunks i hånden: giver de mening alene?

### Fase 2: Indeksering

- [ ] Lav en indekseringskommando (fx `dotnet run --project OverenskomstChat.Eval -- index cirkulaere.pdf`), der opretter dokumentet, chunker, laver embeddings og gemmer det hele i `chunks`
- [ ] Send embeddings i batches med `GenerateEmbeddingsAsync`, så et helt cirkulære kun koster få kald
- [ ] Ny version af cirkulæret: sæt `valid_to` på det gamle dokument og indeksér det nye. Det er casens argument for RAG, vist i praksis
- [ ] Tjek indekset med SQL: antal chunks, ingen tomme embeddings, og at et kendt paragrafnummer findes
- [ ] BM25: PostgreSQL's `ts_rank` minder om, men er ikke ægte BM25. Vælg mellem at bruge `ts_rank` og kalde det fuldtekstsøgning, eller at beregne BM25 selv i C# over chunks fra databasen. Det sidste matcher casens ordlyd og er cirka 50 linjer

### Fase 3: Retrieval med hybrid search

- [ ] Implementér semantisk søgning (cosinus-lighed) og BM25-søgning hver for sig
- [ ] Kombinér dem, fx med Reciprocal Rank Fusion, og vælg top-k (start med k = 4)
- [ ] Tilføj en tærskel: er bedste match for svagt, svarer systemet "det kan jeg ikke finde"
- [ ] Prøv begge spørgsmålstyper fra casen: hverdagssprog ("i felten en uge") og præcist (paragrafnummer, tillægsnavn)

### Fase 4: Generering

- [ ] Lav en `RagService` i samme stil som `TextRewriteService`: den tager spørgsmålet, henter chunks og bygger prompten med `PromptBuilder`
- [ ] Skriv system instructions som en `RagPrompt`-klasse med Role, Rules og Format, ligesom `GuidePrompt` i turistguiden
- [ ] Indsæt hentede chunks som kontekst i XML-lignende tags med kilde-id i brugerbeskeden
- [ ] Lav 2-3 few-shot-eksempler med `AddUserMessage` og `AddAssistantMessage`, heraf ét hvor svaret er "det står ikke i cirkulæret"
- [ ] Brug `AddDeveloperMessage` til en kort påmindelse efter spørgsmålet: kun ud fra konteksten, ingen tolkning
- [ ] Lad modellen svare i JSON (kilde-id, forklaring, eksempel), som du allerede gør i TextRewriteService. Koden slår citatet op i chunken via kilde-id og sætter det ind ordret
- [ ] Ét spørgsmål ad gangen uden historik: hvert svar skal kunne stå alene og bygge på sin egen retrieval
- [ ] Parametre: `ReasoningEffort.None`, temperatur 0-0,2 og `MaxOutputTokens`. Log dem pr. kald
- [ ] Fast svarformat: 1) citat med kilde, 2) markeret forklaring med eksempel, 3) henvisning til kilden og TR/HR

### Fase 5: Brugerflade

- [ ] Byg siden i `OverenskomstChat.Web` med MudBlazor og komponenterne fra dit nye komponentbibliotek
- [ ] Tilføj en svarkomponent til biblioteket, der viser citat og kilde i en boks for sig og forklaringen markeret nedenunder. `ChatWindow` viser i dag kun ren tekst i bobler, så den skal kunne vise et struktureret svar, fx via en `RenderFragment`-skabelon
- [ ] Blazor Server kører koden på serveren, så nøglen aldrig når browseren. Det er præcis casens krav og et godt eksamenspunkt
- [ ] Vis en note om ikke at skrive personoplysninger
- [ ] Log spørgsmål, hentede chunks og svar til brug i evalueringen
- [ ] Valgfrit, hvis du vil vise REST-emnet: et lille `MapPost("/api/ask")`-endpoint, der kalder samme `RagService`

## Fase 6: Evaluering

Testsættet på 20 spørgsmål er din empiri, og det er det, analysen står på. Skriv det, før du tuner noget, så du ikke kommer til at tilpasse spørgsmålene til systemet.

**Testsættet.** Hvert spørgsmål får en række i et regneark med: spørgsmål, type, opgavetype, forventet paragraf (facit), og om svaret findes i cirkulæret. En god fordeling:

| Type | Antal | Eksempel | Tester |
| --- | --- | --- | --- |
| Hverdagssprog | 8 | "Får jeg noget ekstra, når vi ligger i felten en uge?" | Semantisk søgning |
| Præcist (paragraf, tillægsnavn, forkortelse) | 6 | "Hvad står der i § X?" | BM25 |
| Kræver flere bestemmelser | 3 | Udsendelse kombineret med frihed | Effort "none" mod "low" |
| Står ikke i cirkulæret | 3 | Et spørgsmål om noget, cirkulæret ikke regulerer | At modellen ikke gætter |

**Målepunkter pr. spørgsmål.**

- Retrieval: er den rigtige paragraf i top-k (hit@k), og på hvilken plads?
- Citat: er citatet ordret? Kan tjekkes automatisk mod chunkens tekst
- Kilde: peger henvisningen på den rigtige paragraf og side?
- Afvisning: siger systemet "det kan jeg ikke finde" de 3 steder, hvor det bør?
- Forklaring: vurdér i hånden (1-3), om forklaringen holder sig til teksten uden at tolke
- Stabilitet: stil samme spørgsmål 3 gange og se, om svaret er det samme
- Tid og pris pr. svar (fra API-svarets token-forbrug)

**Eksperimenter, der giver analysen noget at sammenligne.**

1. Semantisk alene mod BM25 alene mod hybrid: hit@k pr. spørgsmålstype. Det underbygger valget af hybrid search.
2. Chunking efter paragraf mod faste tekstblokke (fx 500 tegn): hit@k og om citatet giver mening alene.
3. Med og uden few-shot: følger svaret formatet, og afvises de 3 "står ikke"-spørgsmål?
4. Effort "none" med lav temperatur mod effort "low": kvalitet på de 3 spørgsmål med flere bestemmelser, stabilitet, tid og pris.

Kør evalueringen som et konsolprogram ligesom dit ProgrammeringAfAI-projekt: det læser testsættet, kalder `RagService` og skriver resultaterne til en CSV. Så kan du køre det igen efter hver ændring og vise tallene til eksamen. Fordi `RagService` og retrieval ligger i `OverenskomstChat.Core`, bruger web-appen og konsolprogrammet præcis samme kode.

## Fase 7: Analyse, konklusion og præsentation

Analysen svarer på problemformuleringen med tallene fra fase 6: finder chatbotten den rigtige bestemmelse, er citatet ordret, og holder den sig fra at tolke?

**Analysen**, struktureret efter casens metodevalg, så hver del får et belagt svar:

- Chunking: virkede "én bestemmelse pr. chunk", og hvor gik det galt (fx lange paragraffer, henvisninger mellem paragraffer)?
- Hybrid search: hvilke spørgsmålstyper fandt kun den ene søgemetode?
- Prompting: hvor ofte fulgte svaret formatet, og afviste den, når den skulle?
- Model og parametre: var "none" godt nok, eller krævede spørgsmål med flere bestemmelser "low"? Hvad kostede det i tid og pris?
- Begrænsninger: hvad kan systemet ikke, fx lokalaftaler, tolkningsspørgsmål og få testspørgsmål

**Konklusionen** svarer direkte på "Hvordan kan man ..." i 3-5 sætninger og peger på begrundede handlemuligheder, fx flere dokumenter, test med kolleger eller TR-godkendelse af svarformatet.

**Præsentationen på 6-8 minutter.**

| Minut | Indhold |
| --- | --- |
| 0-1 | Problemet fra din tid som konstabel og problemformuleringen |
| 1-4 | Live demo: et hverdagssprogsspørgsmål, et præcist spørgsmål og et, der ikke står i cirkulæret |
| 4-6 | Arkitekturen kort og de vigtigste valg med tal fra evalueringen |
| 6-8 | Konklusion, begrænsninger og næste skridt |

Forbered til samtalen et kort svar på hvert kursusemne: hvorfor netop dette valg til netop dette problem. Hav en optaget backup-demo klar, hvis API'et eller netværket svigter på Zoom.

## Rækkefølge, afhængigheder og genbrug

&#91;embedded content: programmets dele og de faser, der bygger dem\]

Indeksering (øverste række) køres én gang pr. cirkulære. Hvert spørgsmål går gennem nederste række, og citatet springer modellen over, så det ikke kan ændres.

**Rækkefølge.** Fase 0-4 skal i rækkefølge, fordi hver bruger den forriges output. Testsættet fra fase 6 skrives allerede ved siden af fase 1, så du kan måle retrieval i fase 3, før modellen kommer på. Brugerfladen (fase 5) kan vente til sidst: alt kan testes fra et script først.

**Minimum først.** Byg hele kæden simpelt først (semantisk søgning alene, en kort prompt), og forbedr så ét led ad gangen med en måling før og efter. Det er netop de målinger, der bliver din analyse.

**Genbrug af AiToolkit og tidligere opgaver.** Eksamensprojektet står alene i sin egen løsning og bygges i C#/.NET 10. Det genbruger [AiToolkit](https://github.com/stoffer123/AiToolkit) og et nyt chat-komponentbibliotek, der trækkes ud af Gui.Web i [ProgrammeringAfAI](https://github.com/stoffer123/ProgrammeringAfAI). API-laget og chatvinduet findes allerede. Det nye er retrieval-delen.

| Findes allerede | Hvor | Bruges i |
| --- | --- | --- |
| `IAiService` og `OpenAiService` (Responses API) | AiToolkit | Fase 4 |
| `PromptBuilder` med instructions, developer-beskeder og parametre | AiToolkit | Fase 4 |
| Nøgle fra user secrets og miljøvariabel | AiToolkit.Sandbox, Gui.Web/Program.cs | Fase 0 |
| JSON-svar og parsing | TextRewriteService | Fase 4 |
| Opdelt system prompt (Role, Tone, Attractions) | GuidePrompt | Fase 4 |
| Chatvindue med MudBlazor | ChatWindow, flyttes til komponentbiblioteket | Fase 0, 5 |
| Konsolprogram med user secrets | ProgrammeringAfAI/Program.cs | Fase 6 |

| Mangler og skal bygges | Fase |
| --- | --- |
| Selvstændig løsning (Core, Web, Eval) | 0 |
| Chat-komponentbibliotek med `ChatWindow` | 0 |
| `ReasoningEffort.None` og temperatur tilladt ved None | 0 |
| Embedding-service | 0, 2 |
| Token-forbrug i svaret | 0, 6 |
| PostgreSQL + pgvector i Docker, chunking, BM25 og hybrid search | 1-3 |
| `RagService`, `RagPrompt` og svarkomponent med citat | 4-5 |
| Evalueringsprogram og testsæt | 6 |

OpenAI-pakken 2.14.0 ser ud til at have en "none"-værdi for reasoning effort, men det er kun set i pakkens filer. Bekræft det med det første live-kald i fase 0.

**Åbne spørgsmål**

- Hvilken frist har eksamen og aflevering af casen?
- Har du det gældende cirkulære som fil, eller skal det hentes fra Retsinformation?
- Vil du udvide AiToolkit direkte (alle opgaver får embeddings), eller holde RAG-delen i eksamensprojektet?
