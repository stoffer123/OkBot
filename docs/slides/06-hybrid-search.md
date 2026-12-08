# Slide 6: Hybrid search

**Status:** gennemgået

## På sliden

- **Casen sagde:** semantisk søgning til hverdagssprog, nøgleordssøgning til præcise opslag
- **Sådan gjorde jeg:** to søgninger, hvis ranglister slås sammen efter placering. Skærmbillede af `src/OkBot.Core/Soegning/Rrf.cs`, linje 19-35 (sammenlægningen, uden klassenavnet)
- **Testsættet viste:** søgningen fandt den rigtige bestemmelse i 16 af 20 spørgsmål, det samme som semantisk søgning alene. Hybrid vandt ét spørgsmål (flere bestemmelser) og tabte ét (hverdagssprog)

## Det siger du

- Semantisk søgning: spørgsmålet og hver chunk er lavet om til en embedding, og de tætteste findes. Den forstår betydning, fx at "de vil af med mig" handler om afskedigelse.
- Nøgleordssøgning (BM25): giver point for ord, spørgsmålet og teksten har til fælles, og sjældne ord vejer mest. Den finder præcise ord som "FN-tillæg".
- De to ranglister slås sammen efter placering, så en bestemmelse, der ligger højt på begge, vinder.
- **Det ærlige resultat:** hybrid vandt ét spørgsmål og tabte ét i forhold til semantisk alene.
  - Vandt spørgsmål 17 (korporal midt i en udsendelse): nøgleordssøgningen fandt § 12, som semantisk søgning ikke fandt.
  - Tabte spørgsmål 3 (felten en uge): semantisk søgning fandt én af de rigtige bestemmelser, men nøgleordssøgningens ordmatch skubbede den ud af top 4.
- Med 20 spørgsmål er én frem og én tilbage ikke en forskel. Testsættet viser ikke, at hybrid er bedre her.

## Hvis censor spørger

- **Hvorfor beholdt du så hybrid?** Fordi begrundelsen fra casen og kursusmaterialet stadig holder: præcise ord som tillægsnavne og forkortelser rammes bedst af nøgleord. Testsættet kan bare ikke vise det, fordi paragrafnumre slås direkte op, og de præcise spørgsmål blev fundet af semantisk søgning alene (6 af 6). Med et større testsæt med flere forkortelser kunne forskellen vise sig, eller hybrid kunne fravælges.
- **Hvordan slås listerne sammen?** Hver liste giver 1 / (60 + plads) point, og pointene lægges sammen. Det hedder Reciprocal Rank Fusion (RRF). Pladserne bruges, fordi de to metoders scorer ikke kan sammenlignes: cosinus går fra 0 til 1, BM25 fra 0 til ca. 20.
- **Hvorfor 60?** Det dæmper forskellen mellem pladserne, så det tæller mere at ligge højt på begge lister end at være nr. 1 på én. 60 er standardværdien fra den oprindelige artikel (Cormack m.fl., 2009) og er ikke justeret.
- **Hvad betyder BM25?** "Best Matching 25", en ordtællingsformel uden AI. 25 er nummeret fra forskningen.
