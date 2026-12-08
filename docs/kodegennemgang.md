# Kodegennemgang: ét spørgsmål gennem koden

Fra brugeren skriver, til svaret vises. Linjenumrene passer med koden 8. december 2026.

## Svaret på et spørgsmål

**1. Brugeren skriver** ([Home.razor](../src/OkBot.Web/Components/Pages/Home.razor), linje 29-33)
Chatvinduet kalder `SvarAsync` med spørgsmålet og samtalen indtil nu. Når svaret kommer, gemmes turen i `_samtale`, så næste spørgsmål kan være en opfølgning.

**2. RagService styrer det hele** ([RagService.cs](../src/OkBot.Core/Generering/RagService.cs), linje 52)
Den kalder de andre dele i rækkefølge:
- Er der en samtale, bliver spørgsmålet først omskrevet (linje 56, `OmskrivAsync`). Det er et kald til sprogmodellen (ADR 0005).
- Derefter søger den (linje 59).

**3. Søgningen** ([Soeger.cs](../src/OkBot.Core/Soegning/Soeger.cs), linje 47-79)
- Linje 50: nævner spørgsmålet en paragraf, slås den op direkte (ADR 0003).
- Linje 53: **kald til OpenAI's embedding-model**. Spørgsmålet bliver til 1.536 tal med samme model som chunksene, så vektorerne kan sammenlignes.
- Linje 54: **databasen** (pgvector) rangerer alle 139 chunks efter cosinus-lighed med spørgsmålets vektor.
- Linje 65-68: **BM25** rangerer de samme 139 chunks efter fælles ord. Det sker i C#, i hukommelsen. Indekset blev bygget, da appen startede (linje 43-44).
- Linje 66: de to ranglister slås sammen efter placering (`Rrf.Kombiner`).
- Linje 73-77: de 4 bedste tages med (`TopK`).

**4. Prompten bygges** ([RagService.cs](../src/OkBot.Core/Generering/RagService.cs), linje 65-79)
Den indeholder:
- instruktionerne;
- effort None og temperatur 0;
- de 3 few-shot-eksempler;
- de 4 kilder med id og henvisning og spørgsmålet (`RagPrompt.Brugerbesked`);
- til sidst en påmindelse.

**5. Kald til sprogmodellen** ([RagService.cs](../src/OkBot.Core/Generering/RagService.cs), linje 80)
gpt-6-luna svarer med JSON: `{"kilder": [1], "forklaring": "…", "eksempel": null}`.

**6. Koden citerer** ([RagService.cs](../src/OkBot.Core/Generering/RagService.cs), linje 83-90)
- Linje 83: JSON'en læses og tjekkes. En kilde, der ikke findes, er en fejl.
- Linje 86: hvert kilde-id slås op blandt de 4 kilder, og hele chunken bliver citatet (ADR 0004).
- Linje 89: en tom kildeliste er en afvisning, og modellens tekst smides væk.

**7. Svaret vises** ([SvarVisning.razor](../src/OkBot.Web/Components/SvarVisning.razor))
- Citaterne ordret, med henvisning og side.
- Forklaringen, markeret som "OkBots ord".
- TR/HR nederst.
- Ved en opfølgning også "Søgte efter: …".

## Indekseringen (én gang, ikke ved hvert spørgsmål)

Kommandoen `OkBot.Eval index` kører [Indekserer.cs](../src/OkBot.Core/Indeksering/Indekserer.cs):

1. `PdfLineReader` læser PDF'en linje for linje, med position og fed skrift.
2. `CirkulaereParser` finder bilag, kapitler, paragraffer og stykker.
3. `Chunker` laver én chunk pr. bestemmelse (ADR 0001).
4. Alle chunks embeddes i ét kald til OpenAI.
5. `ChunkRepository.GemAsync` gemmer chunks, vektorer og metadata i PostgreSQL og lukker en ældre version af cirkulæret.

## Gode at kunne sige

- **To kald til OpenAI pr. spørgsmål:** embedding (trin 3) og sprogmodel (trin 5). Ved en opfølgning er der tre, fordi omskrivningen også er et kald.
- **Databasen gør kun den semantiske del.** BM25 kører i C#, fordi PostgreSQL's egen tekstsøgning ikke er rigtig BM25 (ADR 0002).
- **Sprogmodellen søger ikke og citerer ikke.** Den peger på kilder og forklarer. Søgning og citering er kode.
