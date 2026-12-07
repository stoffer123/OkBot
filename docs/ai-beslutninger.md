# AI-beslutninger: hvordan får vi OkBot til at svare rigtigt?

Dette dokument samler de valg i OkBot, der påvirker **svarkvaliteten**: om botten finder den rigtige bestemmelse, citerer den ordret, henviser korrekt og afviser, når svaret ikke står i cirkulæret. Kodestil og arkitektur står ikke her.

For hver beslutning: **hvad** vi gør, **hvorfor** det giver bedre svar (mekanismen), og **hvordan vi måler** det i evalueringen (fase 6). Dokumentet opdateres løbende, fase for fase.

Målet for et godt svar:

1. **Rigtig kilde**: den relevante bestemmelse er blandt de fundne chunks (hit@k).
2. **Ordret citat**: citatet står præcis sådan i cirkulæret.
3. **Korrekt henvisning**: fx "§ 13, stk. 2" eller "Bilag 1, Militærtillæg (P)".
4. **Ingen fortolkning**: botten gengiver, den rådgiver ikke.
5. **Afvisning**: står svaret ikke i cirkulæret, siger botten det og henviser videre (TR/HR eller den aftale, der henvises til).

---

## Fase 1: Data og chunking ✅

RAG kan aldrig svare bedre end det, retrieval finder. Chunkingen bestemmer, *hvad* der kan findes, og *hvad* der kan citeres.

| # | Beslutning | Hvorfor det giver bedre svar | Måles i fase 6 |
|---|---|---|---|
| 1.1 | **Én chunk pr. paragraf**, ikke faste tekstblokke ([ADR 0001](adr/0001-chunking-strategi.md)) | En chunk er en hel bestemmelse, så citatet starter og slutter, hvor bestemmelsen gør, og den kan henføres til netop én paragraf. Faste blokke skærer midt i sætninger og blander bestemmelser, så embeddingen bliver et gennemsnit af to emner. | Eksperiment 2: paragraf-chunks mod faste blokke på 500 tegn (kun søgningen: hit@4, recall@4) |
| 1.2 | **Lange paragraffer (> 1.500 tegn) deles på stykker** | En embedding er én vektor for hele teksten. Jo flere emner en chunk dækker, jo mere udvandet bliver den, og jo dårligere matcher den et konkret spørgsmål. Korte chunks giver også korte citater. | Måles ikke: grænsen ændrer kun få chunks (3.000 slår § 13 og § 18 sammen, 800 deler cirka 15 paragraffer), så 23 spørgsmål kan ikke vise en forskel. 1.500 forbliver et kvalificeret gæt |
| 1.3 | **Paragraffens overskrift følger med hvert stykke** | "Stk. 4. Medarbejderens opsigelsesvarsel i prøvetiden er 14 dage" ved ikke selv, at det handler om opsigelse. Overskriften "Opsigelse og afskedigelse" giver embedding og fuldtekstsøgning den kontekst. | Hit@k på spørgsmål, der rammer delte paragraffer |
| 1.4 | **Metadata i egne kolonner** (bilag, kapitel, paragraf, stk, side, overskrift) med cirkulærets egne ord | Henvisningen bygges af koden ud fra kolonnerne (`Chunk.Henvisning`), ikke af sprogmodellen. Så kan den ikke opfinde et paragrafnummer. | Korrekt henvisning: 100 % forventet |
| 1.5 | **Bilag 1 chunkes pr. tillæg** (én række = én chunk), læst som tabel via x-position | Spørgsmål som "hvor meget er FN-tillægget?" skal ramme én række med navn, beløb og reference. Læst som almindelig tekst ville kolonnerne flyde sammen, og beløb kunne blive koblet til det forkerte tillæg. | Hit@4 på tillægsspørgsmål |
| 1.6 | **Støj fjernes**: sidehoveder, sidetal, orddeling, underskrifter, generelle bemærkninger | Støj kommer med i embeddingen og i citatet. "tjeneste-mandspensionsloven" matcher dårligere end "tjenestemandspensionsloven" i fuldtekstsøgning. Generelle bemærkninger er et resumé og ville konkurrere med selve bestemmelsen. | Ingen hits på resumé (hit@4) |
| 1.7 | **Henvisninger ("jf. § 8") følges ikke automatisk** | Holder chunks præcise. Ulempen er, at svar, der kræver to bestemmelser, afhænger af top-k. | Testspørgsmål med flere bestemmelser (3 stk.) |
| 1.8 | **Kontrol i hånden**: `OkBot.Eval chunk` → chunks.json, stikprøver i tests | Fejl i chunkingen forplanter sig til alt efter den. Det er billigere at finde dem her end i svarene. | — |

**Scope** (åben beslutning): Cirkulæret henviser ca. 22 gange til andre "til enhver tid gældende" aftaler (arbejdstid, ferie, barsel …). Spørgsmål om dem kan botten kun besvare med en henvisning videre. Det testes med de 3 "står ikke i cirkulæret"-spørgsmål.

---

## Fase 2: Indeksering ✅

| # | Beslutning | Hvorfor det giver bedre svar | Måles i fase 6 |
|---|---|---|---|
| 2.1 | **text-embedding-3-small** (1536 dim.) | God nok kvalitet på dansk til korte juridiske tekster og billig. Samme model *skal* bruges til chunks og spørgsmål, ellers er vektorerne ikke sammenlignelige. | Evt. sammenligning med -large |
| 2.2 | **Hvad der embeddes**: overskrift + tekst, ikke henvisningen (samme tekst som `tsv`) | Overskriften giver et stykke kontekst, jf. 1.3. Henvisningen udelades: embeddings fanger paragrafnumre dårligt, og "Bilag 6, § 8" og "§ 8" ville ligne hinanden i vektoren. Præcise ord og navne er BM25's opgave; paragrafhenvisninger slås op direkte (3.7). | Hit@k med/uden overskrift; eksperiment 1 |
| 2.3 | **Fuldtekstindeks på dansk** (tsvector 'danish') ved siden af vektorerne | Embeddings fanger betydning ("fyret" ≈ "afskedigelse"), men er svage på præcise ord og tal ("§ 13", "FN-tillæg", "Kr. 19.800"). Fuldtekst fanger netop dem. `tsv` giver de danske ordstammer, som BM25 regnes på i C# ([ADR 0002](adr/0002-bm25-i-csharp.md)). | Eksperiment 1 |
| 2.4 | **Gyldighed** (`valid_from`/`valid_to`) på dokumentet | Kun gældende regler må komme med i svaret. | Test: samme cirkulære indekseret to gange, den ene version udløbet. Teksterne er identiske, så kun gyldighedsfilteret kan skille dem ad, og søgningen må kun returnere chunks fra den gyldige version |
| 2.5 | **Genindeksering**: samme `source_url` erstattes; et nyt cirkulære sætter `valid_to` på de ældre, og et ældre cirkulære, der indekseres igen, forbliver udløbet | Uden erstatning ville en ny kørsel give dubletter, og samme bestemmelse ville fylde flere pladser i top-k. Uden automatisk `valid_to` kunne et udløbet cirkulære blive citeret. | Antal chunks efter to kørsler = 139 |

## Fase 3: Søgning ✅

| # | Beslutning | Hvorfor det giver bedre svar | Måles i fase 6 |
|---|---|---|---|
| 3.1 | **Hybrid search med RRF** (semantisk + BM25, [ADR 0002](adr/0002-bm25-i-csharp.md)) | Hverdagssprog ("hvornår kan jeg blive fyret?") rammes semantisk, præcise opslag ("FN-tillæg") rammes af BM25. RRF kombinerer rangeringer uden at skulle sammenligne to forskellige score-skalaer (cosinus 0-1, BM25 0 til ca. 20): hver rangering giver 1 / (60 + plads). K = 60 er standardværdien fra den oprindelige artikel. | Eksperiment 1: semantisk / BM25 / hybrid |
| 3.2 | **BM25 med k1 = 1,2 og b = 0,75**, IDF = ln(1 + (N − n + 0,5) / (n + 0,5)) | IDF vægter sjældne ord: "fn" står i få chunks og tæller mere end "løn", som står i mange. Det gør PostgreSQL's `ts_rank` ikke. k1 mætter ordfrekvensen, så et ord, der gentages, ikke dominerer. b straffer lange chunks, som ellers ville matche alt. "+ 1" i IDF holder den positiv for meget almindelige ord. | Eksperiment 1 |
| 3.3 | **Semantisk søgning i pgvector** (`embedding <=> spørgsmål`, cosinus-afstand) | Vektordatabasen gør søgningen, og gyldighedsfilteret står i samme SQL, så et udløbet cirkulære aldrig kommer med (2.4). | Test: udløbet cirkulære findes ikke |
| 3.4 | **Begge metoder rangerer alle gyldige chunks** før RRF | Med 139 chunks er det billigt, og så er der ingen ekstra parameter for antal kandidater. `EXPLAIN` viser sekventiel scanning + sortering, så søgningen er eksakt; HNSW-indekset (som højst returnerer `ef_search` = 40 rækker) bruges ikke ved så få rækker. Ulempe: BM25's svage fund (et enkelt fælles ord) får også en plads og kan skubbe semantiske fund ned (se observationer). | Eksperiment 1 pr. spørgsmålstype |
| 3.5 | **top-k = 4** | For lav: anden nødvendig bestemmelse mangler. For høj: støj i konteksten, som modellen kan citere forkert fra. | hit@1, hit@3, hit@5 |
| 3.6 | **Tærskel (MinScore) på bedste cosinus-lighed**, standard 0 (slået fra) | Under tærsklen gives ingen kontekst, og botten afviser i stedet for at svare ud fra noget irrelevant. Cosinus er et absolut mål (hvor tæt ligger spørgsmålet på den nærmeste chunk); RRF-scoren bygger kun på pladser og kan ikke skelne relevant fra irrelevant. Samme tærskel for alle tre metoder, så eksperiment 1 kun måler rangeringen. | Bedste cosinus pr. spørgsmål i CSV'en. Tærsklen bliver på 0: stikprøverne viser, at den ikke kan skille "står ikke" fra hverdagssprog, og en tærskel sat ud fra de 23 testspørgsmål ville være tilpasset netop dem. Afvisningen kommer fra prompten (4.6) |
| 3.7 | **Henvisninger slås op direkte** ([ADR 0003](adr/0003-direkte-opslag-af-henvisninger.md)): nævner spørgsmålet "Bilag 6, § 8", "§ 2 d" eller "§ 18, stk. 6", hentes de chunks fra kolonnerne og står først; søgningen fylder resten af top-k. Opslaget afvises ikke af tærsklen og gælder ens for alle tre søgemetoder | BM25 ser kun en pose ord: "Bilag 6, § 8" og "Bilag 8, § 6" giver de samme ord (bilag, 6, 8), og begge paragraffer findes. Embeddings fanger paragrafnumre endnu dårligere (2.2). En henvisning har ét rigtigt svar, så den skal slås op, ikke søges. | Hit@1 på spørgsmål 9 og 12 |

**Første observationer** (`OkBot.Eval search`, rigtige embeddings, 6/12-2026). Det er stikprøver, ikke evaluering:

- *"Hvor lang tids varsel skal jeg have, hvis de vil af med mig?"*: semantisk og hybrid har § 18, stk. 3 som nr. 1. BM25 alene har Bilag 8, § 4 som nr. 1 (ordet "varsel").
- *"Får jeg noget ekstra, når vi ligger i felten en uge?"*: semantisk finder § 12 og § 13, stk. 2. BM25 rammer støj ("uge" i Bilag 7), og i hybrid skubber det de semantiske fund ud af top-4. RRF belønner chunks, der ligger midt i begge lister, frem for chunks, der ligger højt i kun den ene.
- *"Hvad står der i Bilag 6, § 8?"*: ingen af metoderne fandt den. "Bilag 6" står kun i metadata, ikke i embeddingen eller `tsv` (2.2). Løst med direkte opslag (3.7): nu nr. 1.
- *"Kan jeg få kørsel til tandlægen refunderet?"* (står ikke) har bedste cosinus 0,476, mens felten-spørgsmålet (står i cirkulæret) har 0,485. En cosinus-tærskel kan altså ikke skille dem ad, og afvisningen må i praksis også komme fra prompten i fase 4.

## Fase 4: Generering ✅

| # | Beslutning | Hvorfor det giver bedre svar | Måles i fase 6 |
|---|---|---|---|
| 4.1 | **System instructions** (`RagPrompt`: Rolle, Regler, Format): svar kun ud fra kilderne, fortolk ikke, giv ingen råd, svar med tom kildeliste, hvis ingen kilde svarer. Citat og TR/HR indsætter koden (4.3, 4.6). En påmindelse som developer-besked efter spørgsmålet | Rollen og grænserne står over brugerens besked, så de holder, selvom brugeren beder om rådgivning. | Fortolkning/afvisning |
| 4.2 | **Kontekst i XML-tags** med henvisning pr. chunk og kilde-id som løbenummer 1 til k | Klar adskillelse mellem instruktion, kilde og spørgsmål. Modellen peger på et nummer i stedet for at skrive en paragraf, og et nummer uden for 1 til k er let at fange. | Korrekt henvisning |
| 4.3 | **Koden citerer hele chunks** ud fra kilde-id'erne i modellens JSON (`kilder`, `forklaring`, valgfrit `eksempel`) (ADR 0004) | Modellen kan ikke fejlcitere det, den ikke selv skriver. Det er den stærkeste garanti for ordret citat. En hel chunk er én bestemmelse, så den giver mening alene. | Måles ikke: sikret af koden, fordi modellen aldrig skriver citatet |
| 4.4 | **Few-shot eksempler**: § 22 med eksempel, § 23 der henviser videre, og en afvisning. Alle tre er rigtige chunks, der ikke er facit i testsættet | Viser formatet, et eksempel der holder sig til teksten, og afvisningen i praksis, mere præcist end at beskrive det. | Eksperiment 3: med/uden few-shot |
| 4.5 | **gpt-6-luna, reasoning effort None, temperature 0** | Opgaven er at gengive, ikke ræsonnere. Temperature 0 giver samme svar på samme spørgsmål (stabilitet). Effort None er hurtigere og billigere. Verificeret 4/12-2026: modellen accepterer temperature, når effort er None. | Eksperiment 4: None/0, None/1 og Low; stabilitet (samme spørgsmål 3 gange) |
| 4.6 | **Afvisning = tom kildeliste**, med fast tekst fra koden og henvisning til TR/HR (ADR 0004) | Tærsklen kan ikke skille afvisninger ad (3.6), så modellen afgør det. Teksten skrives af koden, så afvisningen aldrig bliver til gode råd. | Korrekt afvisning |
| 4.7 | **Prompten er dansk hele vejen**, også JSON-nøglerne | Samme ord som cirkulæret og ordlisten, så modellen ikke oversætter mellem instruktion og kilde. | - |
| 4.8 | **To regler tilføjet efter første live-kørsel**: "§ X" uden bilag betyder overenskomstaftalen (som ADR 0003), og forklaringen nævner bestemmelser ved henvisning, aldrig som "kilde 1" | Ved "Hvad står der i § 13?" citerede modellen også Bilag 7, § 13 og skrev "kilde 1" og "kilde 4" i forklaringen, men brugeren ser aldrig kildernes numre. Med reglerne blev svaret § 13, stk. 1-2 med "stk. 2" i forklaringen. | Korrekt henvisning |

**Første observationer** (`OkBot.Eval ask`, gpt-6-luna, 6/12-2026). Det er stikprøver, ikke evaluering:

- "varsel … af med mig" citerer § 18, stk. 3. "Feriedage" og "barsel som far" citerer § 15 og § 16 med forklaringen, at svaret står i den anden aftale. "Tandlæge" bliver afvist. Det er 1.300-2.800 input-tokens, 20-130 output-tokens og 1-2,5 sekunder pr. svar.
- "Felten en uge" og "udsendes i 6 måneder" bliver **afvist**, fordi hybridens top-4 ikke indeholder § 13, stk. 2, § 24 eller § 12. Modellen gætter ikke på den forkerte kontekst. Det er den kildetro opførsel, men fejlen ligger i søgningen, og fase 6 skal måle, hvor ofte det sker.

## Fase 5: Brugerflade ✅

| # | Beslutning | Hvorfor | Måles i fase 6 |
|---|---|---|---|
| 5.1 | **Citat og forklaring vises adskilt**: citatet ordret i en neutral boks med henvisning og side, forklaring og eksempel i en farvet boks med labelen "OkBots ord, ikke cirkulærets", og TR/HR nederst. En afvisning viser kun afvisningsteksten og TR/HR | Brugeren skal kunne se forskel på cirkulærets ord og bottens ord. Det er det, der gør svaret kildetro i praksis, også når forklaringen er god. | - (vurderes i hånden) |
| 5.2 | ~~**Ingen historik i UI'et**~~ Afløst af [ADR 0005](adr/0005-opfoelgning-omskrives-foer-soegning.md): samtalen huskes, mens fanen er åben, og en opfølgning skrives om til et selvstændigt spørgsmål, før der søges. Svaret viser "Søgte efter: …". "Ryd" glemmer samtalen | Brugeren skal kunne spørge videre. Svarkaldet ser stadig kun det selvstændige spørgsmål og kilderne, så hvert svar kan stå alene og tjekkes mod sine citater ([ADR 0006](adr/0006-samtalen-forstaar-spoergsmaalet-ikke-svaret.md)): samtalen bruges til at forstå spørgsmålet, ikke til at svare. | `eval --opfoelgninger`: hit@4 rå 3/5, omskrevet 5/5 |
| 5.3 | **Én structured log-linje pr. spørgsmål** (`ILogger`): spørgsmål, det selvstændige spørgsmål, der blev søgt på, hentede henvisninger, valgte citater, afvist, tokens og tid. Ingen tabel | Nok til fejlfinding. Evalueringen sker med testsættet i konsolprogrammet, og der gemmes ikke noget, brugerne skriver, i databasen. | - |

Uden for AI-valgene:
- `AiToolkit.Blazor` (Razor Class Library i AiToolkit-repoet) får en ny generisk `ChatWindow<TReply>`. Den tager en `Send`-delegate og en `RenderFragment<TReply>` (`ReplyTemplate`), så OkBot kan vise et struktureret `Svar`. Biblioteket får også en lille `Citation`-komponent (`Text` og `Reference`). Navnene er engelske ligesom resten af AiToolkit, og OkBots `SvarVisning` sætter dem sammen.
- **Fravalgt:** Gui.Web flyttes ikke over til biblioteket, i modsætning til planen for fase 0. Den gamle `ChatWindow` er bundet til `Conversation` med historik og streaming, og en omlægning ville fjerne streaming fra de gamle opgaver uden at sige noget om AI-valgene.
- Søgeren oprettes én gang ved opstart og deles som singleton (BM25-indekset er kun læsbart, ADR 0002).
- Intet REST-endpoint. Blazor Server holder nøglen på serveren.

---

## Evaluering (fase 6): sådan vises det, at valgene virker

23 testspørgsmål i [data/testsaet.csv](../data/testsaet.csv): 7 hverdagssprog, 6 præcise, 5 der kræver flere bestemmelser, 2 der henviser videre, og 3 der ikke står i cirkulæret. Spørgsmålene er skrevet med en konstabels egne ord, før søgningen blev bygget, så de ikke er tilpasset systemet. Facit er de forventede henvisninger, skrevet præcis som `Chunk.Henvisning`, så hit@k kan beregnes automatisk.

Spørgsmålene om ferie (19) og barsel (20) har typen "henviser videre". Det rigtige svar er et citat af § 15 eller § 16, som henviser til den anden aftale, ikke en afvisning (se Afvisning i [GLOSSARY.md](../GLOSSARY.md)). De talte først som "står ikke", men så ville evalueringen kalde den kildetro opførsel en fejl. Derfor er der skrevet 2 nye "står ikke"-spørgsmål (22: fitnesskort, 23: fritidsjob), så korrekt afvisning måles på 3 spørgsmål og ikke kun på tandlægen (21). De er skrevet efter fase 5, men før systemet blev spurgt, og det er tjekket i chunks.json, at cirkulæret ikke regulerer emnerne. Fritidsjobbet er bevidst svært: det ligger tæt på "civilt erhverv" og uddannelse i Bilag 3 og 7.

Spørgsmål 4 ("hvornår bliver jeg overkonstabel, og stiger lønnen så?") står "delvist" i cirkulæret: lønnen står i § 5, men ikke hvornår man bliver overkonstabel. De automatiske mål regner "delvist" som "ja" (forventet citat af § 5). Om forklaringen siger fra på resten uden at gætte, vurderes i hånden.

| Mål | Hvad det viser |
|---|---|
| hit@k | Finder retrieval den rigtige bestemmelse? Hit@4 = mindst én facit-henvisning i top-4. Ved siden af: recall@4 (andel af facit i top-4, vigtig ved flere bestemmelser) og plads for første facit i top-4 (giver hit@1). Kun inden for top-4, så `Soeger` er uændret (fase 1-3) |
| Korrekt henvisning | Valgte modellen de rigtige kilder? To tal pr. svar: hvor mange af citaterne er facit (et irrelevant citat er den værste fejl), og hvor mange af facit er citeret (ufuldstændigt svar). Læses sammen med recall@4: står facit ikke blandt kilderne, er fejlen i søgningen, ikke i modellen. Citater uden for facit tjekkes i hånden; facit rettes ikke bagefter (fase 1 + 4) |
| Korrekt afvisning | Siger botten fra, når svaret ikke findes? (fase 3 + 4) |
| Stabilitet | Samme svar ved gentagelse? Hvert spørgsmål stilles 3 gange i alle kørsler, der spørger modellen. Stabil = samme citater (henvisninger) og samme afvist/ikke afvist alle 3 gange. Forklaringen tæller ikke: den er bottens ord, citatet er det, brugeren stoler på. De andre mål bruger svar nr. 1 (fase 4) |
| Tid og pris | Input-tokens, output-tokens og sekunder pr. spørgsmål (gennemsnit af de 3 gentagelser). Ved effort Low er ræsonnementet med i output-tokens. Prisen beregnes i hånden ud fra OpenAI's prisliste med dato i analysen, ikke i koden |
| Forklaring | Holder forklaringen sig til citaterne? Vurderes i hånden, kun i hovedkørslen (hybrid, few-shot, None, temperatur 0): 3 = siger kun, hvad citaterne siger (eksempel kun med deres tal og betingelser); 2 = tilføjer en lille ting, der ikke er forkert og ikke et råd; 1 = fortolker, rådgiver eller siger noget, der ikke står. Afvisninger vurderes ikke (koden skriver teksten). Spørgsmål 4: siger den fra på resten? |
| Fejl | Et ugyldigt modelsvar (ikke JSON eller en kilde, der ikke findes) bliver en række med "fejl" og fejlbeskeden, og kørslen fortsætter. En fejl tæller som forkert i alle mål og gør spørgsmålet ustabilt. Antallet af fejl er selv et mål, fx i eksperiment 3 (ADR 0004) |

Eksperimenter: (1) semantisk / BM25 / hybrid, (2) bestemmelser mod faste blokke på 500 tegn uden overlap (kun søgningen), (3) few-shot, (4) effort og temperatur i tre kørsler: None/0, None/1 og Low. Hvert eksperiment ændrer én ting og holder resten fast.

I eksperiment 4 kan Low ikke køre med temperatur (AiToolkit afviser det, fordi modellen kun tager temperatur ved effort None). Derfor er der tre kørsler: None/0 mod None/1 viser, hvad temperatur 0 gør for stabiliteten, og None/1 mod Low viser, hvad effort gør. Ingen af sammenligningerne ændrer to ting. `RagService` sætter kun temperatur, når effort er None.

I eksperiment 2 har en blok ingen henvisning. En blok tæller som hit for en facit-bestemmelse, hvis den har mindst ét tegn fælles med den. Blokke og bestemmelser er skåret af samme tekst, så overlappet kan beregnes ud fra positionerne. Reglen er gavmild over for blokkene med vilje: vinder bestemmelserne alligevel, holder konklusionen. Blokkene har intet overlap: overlap hjælper på sætninger, der skæres over, men reglen tæller allerede en halv sætning som hit. Blokkene indekseres i en separat database (`okbot_blokke`) i samme container, så den normale indeksering, som alle andre målinger og demoen bygger på, aldrig røres. Blokkene har ingen paragraf, så direkte opslag af henvisninger (3.7) virker ikke for dem. Det er en del af forskellen: metadata pr. bestemmelse er en fordel, blokke ikke har.

Knapperne til eksperimenterne blev bevidst ikke bygget i fase 4. Fase 6 tilføjer dem som felterne `ReasoningEffort` og `BrugFewShot` i `OkBotOptions` med de hidtidige værdier (None, ja) som standard. `RagService` bruger stadig altid hybrid. Så kører web-appen uændret, mens eksperiment 3 og 4 kan skifte én ting ad gangen. Eksperiment 1 kører direkte på `Soeger.SoegAsync(spørgsmål, metode)` og kræver ingen ny knap. Indstillingerne vælges med miljøvariabler (fx `OkBot__ReasoningEffort=Low`), som `OkBot.Eval` allerede læser, så der kommer ingen nye kommandolinjevalg. Hver kørsel skriver sine indstillinger i CSV'en, så en fil altid viser, hvad den målte.

Én kørsel af `eval` gør for hvert spørgsmål to ting: søger med alle tre metoder og skriver søgemålene for hver (så eksperiment 1 er med i alle kørsler), og spørger modellen 3 gange gennem `RagService` (hybrid) og skriver svarmålene. `eval --blokke` (eksperiment 2) springer modellen over og tæller hit som overlap; det er det eneste nye kommandolinjevalg, fordi en blok ikke har en henvisning.

Hver kørsel skriver én fil, `resultater/<åååå-mm-dd-ttmm>.csv`, med én række pr. spørgsmål: indstillinger (i hver række, så kørsler kan lægges sammen), testsættets kolonner, søgemål for hver metode, svarmål, forklaring og eksempel fra svar nr. 1 og en tom kolonne til forklaring (1-3). Semikolon og UTF-8 med BOM som testsættet. Filerne committes: de er empirien. Beregningerne af målene (hit, recall, plads, citater mod facit, stabilitet, blokkes overlap) er rene funktioner i `OkBot.Core` med unit tests, fordi analysen står på de tal. Efter hver kørsel skriver konsollen et kort sammendrag: hit@4 og recall@4 pr. spørgsmålstype for hver søgemetode, og i alt citater der er facit, facit der er citeret, korrekte afvisninger, stabile svar, fejl og gennemsnitlige tokens og sekunder.

Forklaringen i hovedkørslen (`resultater/2026-12-06-2137.csv`) er vurderet af Claude efter skalaen, ikke af et menneske, og skal derfor gennemgås i hånden: 16 svar fik 3 og 1 fik 2. Spørgsmål 7 fik 2, fordi "korporaler er placeret i basisløngruppe 2" læser mere ud af den udfladede tabel i Bilag 3, § 2, end teksten siger. Spørgsmål 4 ("delvist") blev afvist, så det kunne ikke vurderes, om botten siger fra på den del, der ikke står i cirkulæret.
