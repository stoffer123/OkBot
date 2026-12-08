# Præsentation (fase 7)

Eksamen: ca. 7 minutters oplæg, 14-16 minutters samtale om løsningen og faget, 5-7 minutters votering. Oplægget viser det vigtigste. Dybden kommer i samtalen.

Indholdet af hver slide står i [slides/](slides/), én fil pr. slide.

## Svaret på problemformuleringen

OkBot gør det lettere at finde sine rettigheder med ordrette citater og kildehenvisning, og den afviser, når svaret ikke står i cirkulæret. Men den kan ikke det, problemformuleringen fremhæver: rettigheder **for en konkret opgavetype**. Spørgsmålene om felten (3) og udsendelse (16) afvises i alle kørsler, fordi søgningen ikke finder bestemmelserne. Kildetroskaben virker. Retrieval er flaskehalsen.

## Oplægget på 7 minutter

Oplægget følger casens metodeovervejelser i samme rækkefølge, så censor ser, hvad der blev lovet, og hvad der blev gjort. Hver metodeslide har samme mønster:

**Casen sagde** (én linje) → **Sådan gjorde jeg** (skærmbillede af koden) → **Testsættet viste** (ét tal)

**0:00-0:45 Problem og problemformulering.** Én sætning om at have været konstabel og om, at cirkulæret er langt og juridisk. Derefter problemformuleringen.

**0:45-2:15 Demo med tre spørgsmål.** Hold tempoet oppe, forklaringen kommer på slides:

1. *"Hvor lang tids varsel skal jeg have, hvis de vil af med mig?"* viser citatet af § 18, stk. 3 med kildehenvisning.
2. *"Hvad hvis jeg selv vil sige op?"* viser "Søgte efter: …" og § 18, stk. 4. Det er både hverdagssprog og en opfølgning.
3. *"Kan jeg få betalt mit fitnesskort?"* afvises. Det viser kildetroskab.

**2:15-5:45 Metodevalg, ca. 40 sekunder pr. slide:**

| Slide | Casen sagde | Skærmbillede | Testsættet viste |
|---|---|---|---|
| Empiri | 20 spørgsmål ud fra egne erfaringer | [data/testsaet.csv:1-8](../data/testsaet.csv): overskriften og spørgsmålene i hverdagssprog | Blev til 23 spørgsmål og 5 opfølgninger. 5 kørsler, der hver ændrer én ting |
| Chunking og vektordatabase | Én bestemmelse pr. chunk, metadata i felter | [db/schema.sql:19-35](../db/schema.sql): bilag, paragraf, stk, side, tekst, embedding | Bestemmelser 16/20 mod 14/20 for blokke på 500 tegn |
| Hybrid search | Semantisk til hverdagssprog, nøgleord til præcise opslag | [Rrf.cs:16-35](../src/OkBot.Core/Soegning/Rrf.cs): hele RRF på ca. 20 linjer | Hybrid 16/20, det samme som semantisk 16/20. Hybrid vinder på flere bestemmelser (4/5 mod 3/5), semantisk på hverdagssprog (5/7 mod 4/7) |
| Prompting | Faste regler, XML-tags med kilde-id, few-shot med "står ikke" | [RagPrompt.cs:16-25](../src/OkBot.Core/Generering/RagPrompt.cs): reglerne | 3/3 "står ikke" afvist. Korrekte afvisninger 20/23 med few-shot, 19/23 uden |
| Model og parametre | gpt-6-luna, effort None, lav temperatur, koden indsætter citatet | [RagService.cs:65-86](../src/OkBot.Core/Generering/RagService.cs): effort, temperatur og "Koden citerer hele chunken" | 22/23 stabile svar ved temperatur 0, 20/23 ved temperatur 1 og ved Low |

**API-nøgler:** ingen slide, kun én sætning. Lokalt ligger nøglen i user secrets, i drift i en miljøvariabel, og den når aldrig browseren (README, Hemmeligheder).

**5:45-7:00 Konklusion:**

- **Kildetro?** Ja. Citaterne er ordrette, og 3/3 "står ikke"-spørgsmål afvises korrekt.
- **Konkret opgavetype?** Nej. Spørgsmålene om felt og udsendelse finder ikke de rigtige bestemmelser.
- **Afvigelser fra casen:** ingen eksempler i svarene, og botten kender ikke brugerens ansættelsesform (se nedenfor).
- **Næste skridt:** ansættelsesform på brugeren, bedre søgning på opgavetyper og evaluering med rigtige konstabler.

**To pointer fra koden:**

- **ADR 0004 er det, casen lovede.** Casen skriver selv, at "citatet indsættes af koden direkte fra chunken". Det er altså ikke en afvigelse, men et løfte, der er holdt.
- **Prompten forklarer, hvorfor der ingen eksempler var.** [RagPrompt.cs:35-36](../src/OkBot.Core/Generering/RagPrompt.cs) siger "null, hvis der ikke er et meningsfuldt eksempel". Prompten gav modellen lov til at springe eksemplet over, og det gjorde den hver gang. Den selvkritik hører med.

**Skærmbilleder og demo:**

- Højst ca. 15 linjer kode pr. skærmbillede og med stor skrift. De danske kommentarer forklarer koden på slidesen.
- Lav tallene som en lille tabel på slidesen. Brug ikke skærmbilleder af CSV-filerne.
- Hav Visual Studio åbent med de fem filer, så den rigtige kode kan vises, hvis censor spørger.
- Tag tid på demoen. Et svar tager ca. 1,5 sekund, en opfølgning lidt mere.
- Hav skærmbilleder af de tre svar klar, hvis netværket eller OpenAI svigter.

## Kursusmaterialet, casen og OkBot

| Kursusemne | Materialet siger | OkBot | Belæg |
|---|---|---|---|
| RAG | Udvalgte brudstykker mindsker hallucinationer | Top-4 chunks. Modellen vælger kilde-id'er, koden citerer (ADR 0004) | Citater i facit 0,775 |
| Chunking | Hitchhiker-guiden: 1000/100 tegn. For små chunks mister mening | Én bestemmelse pr. chunk med metadata (ADR 0001) | Eksperiment 2: blokke på 500 tegn er dårligere med alle tre metoder (BM25 10/20 mod 14/20) |
| Embeddings og vektordatabase | Cosinus, pgvector, HNSW, metadata og vektor sammen | text-embedding-3-small, pgvector, gyldighedsperiode i SQL | Ved 139 rækker bruges HNSW ikke. Søgningen er eksakt (3.4) |
| Hybrid search | BM25 + vektor, "nyttig i juridiske tekster". RRF nævnes ikke | BM25 i C#, RRF med k=60, direkte opslag af henvisninger (ADR 0002, 0003) | Se oplægget |
| Prompting | Systeminstruktioner, klare instruktioner, kontekst, XML-tags, few-shot sammen med instruktioner | XML-tags, kilde-id, few-shot med en afvisning, afvisningsteksten skrevet af koden | Eksperiment 3: uden few-shot 0,76/0,6 og 19/23 korrekte afvisninger, men 1.420 i stedet for 2.316 tokens ind |
| Parametre | Lav temperatur giver reproducerbart output, max tokens, top-p | Effort None, temperatur 0, max tokens | Eksperiment 4: Low gav 20/23 stabile og citerede Bilag 7 til fritidsjobbet |
| API-nøgler | Kun på serveren, miljøvariabel eller secret manager, aldrig i git | User secrets, og Blazor Server sender aldrig nøglen til browseren | – |
| REST | Timeouts, backoff, idempotens, statuskoder | Intet REST-endpoint og ingen egen retry eller timeout | – |
| Agenter og MCP | Tool calling: modellen udtrykker en hensigt, koden udfører | Ikke brugt. Omskrivning af opfølgninger er det nærmeste, og der styrer koden kæden | Opfølgninger: rå 3/5, omskrevet 5/5 |

## Afvigelser fra casen

1. **"Konkret opgavetype"** indfris ikke. Spørgsmål 3 og 16 fejler i søgningen. Spørgsmål 4 afvises også.
2. **"En forsigtig forklaring med et konkret eksempel":** ingen af de 17 svar havde et eksempel, fordi prompten tillader `null` ([RagPrompt.cs:35-36](../src/OkBot.Core/Generering/RagPrompt.cs)).
3. **Ansættelsesform:** Bilag 3 (tidsubestemt korttidstjeneste) blev citeret til en almindelig konstabel i spørgsmål 2 og 7. Botten ved ikke, hvem brugeren er.

## Ud over casen

- BM25 er skrevet i C#.
- Henvisninger slås op direkte (ADR 0003).
- Opfølgninger omskrives (ADR 0005). Samtalen bruges kun til at forstå spørgsmålet (ADR 0006).
- Opfølgningerne har deres eget testsæt.
- 5 kørsler, hvor hver ændrer én ting.

## Gemt til samtalen: forventede spørgsmål

- **Hvorfor hybrid, når den ikke slår semantisk?** De vinder hver sin spørgsmålstype, og 20 spørgsmål er et lille testsæt.
- **Hvorfor RRF og k=60?** Står ikke i materialet. De to scorer har forskellige skalaer, og 60 er standardværdien fra den oprindelige artikel (3.1).
- **Hvorfor intet overlap i blokkene?** Reglen tæller allerede en halv sætning som hit. Den er gavmild mod blokkene med vilje.
- **Hvorfor ikke top-p?** Ved temperatur 0 har top-p reelt ingen effekt, og ved Low tager modellen ingen af dem.
- **Hvad med prompt injection?** Spørgsmålet står i XML-tags, og koden skriver citaterne. Et injiceret svar kan højst vælge forkerte kilder eller give en dårlig forklaring. Det kan ikke forfalske et citat.
- **Hvorfor husker svaret ikke samtalen?** ADR 0006: kildetroskab, ingen forurening fra tidligere svar, og en lang samtale koster det samme.
- **Hvorfor ikke REST, agenter eller MCP?** Blazor Server holder nøglen på serveren uden et API. En fast RAG-kæde er forudsigelig og kan evalueres. En agent vælger selv, hvornår den søger, og det strider mod kildetroskaben.
- **Hvad koster et svar?** Ca. 2.316 tokens ind og 79 ud. Prisen regnes i hånden med dato (mangler).

## Mangler

- [ ] Gennemgå de 17 forklaringsvurderinger i hovedkørslen i hånden (Claude har vurderet dem).
- [ ] Regn prisen pr. svar ud fra OpenAI's prisliste, med dato.
- [ ] Lav slides efter metodeopbygningen og tag de fem skærmbilleder af koden.
- [ ] Øv demoen med tidtagning, og tag skærmbilleder som reserve.
