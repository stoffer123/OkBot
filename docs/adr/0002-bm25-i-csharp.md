# ADR 0002: BM25 beregnes i C#, PostgreSQL laver den danske stemming

**Status:** Accepteret, 6. december 2026

## Kontekst

Casen lover hybrid search med semantisk søgning og BM25. PostgreSQL's indbyggede `ts_rank` er ikke BM25: den tæller, hvor ofte søgeordene står i chunken, men vægter ikke efter, hvor sjældne ordene er i hele cirkulæret (IDF), og normaliserer kun længden groft. Et sjældent ord som "FN-tillæg" ville altså ikke veje tungere end et almindeligt ord som "løn".

## Beslutning

- **PostgreSQL laver tokenisering og dansk stemming.** Kolonnen `tsv` (`to_tsvector('danish', overskrift + tekst)`) giver hver chunks ordstammer, så "tillægget" og "tillæg" bliver samme ord, og stopord falder fra. Spørgsmålet stemmes på samme måde med `to_tsvector('danish', spørgsmål)`, så chunks og spørgsmål bruger præcis samme stemmer.
- **C# beregner BM25-scoren.** Ordstammerne for alle gyldige chunks hentes ind i hukommelsen, og BM25 regnes med standardparametrene k1 = 1,2 og b = 0,75.

## Konsekvenser

- Med 139 chunks koster det intet at holde dem i hukommelsen. Indekset bygges, når appen starter, og skal bygges igen, når der indekseres et nyt cirkulære.
- GIN-indekset på `tsv` bruges ikke til rangering. Det kan blive stående, hvis vi senere vil filtrere kandidater i SQL.
- Formlen ligger i vores egen kode, så den kan forklares og testes: IDF, ordfrekvens, k1 og b.

## Fravalgte alternativer

- **`ts_rank` og kalde det fuldtekstsøgning:** mindst kode, men det er ikke BM25, så casens ordlyd og eksperiment 1 (semantisk / BM25 / hybrid) ville ikke passe.
- **En BM25-udvidelse til PostgreSQL (fx ParadeDB):** ægte BM25 i databasen, men det kræver et andet Docker-billede og er en ekstra komponent at forklare.
- **Tokenisering og stemming i C#:** kræver en dansk stemmer i .NET, og så kunne chunks og spørgsmål ende med at blive stemmet forskelligt fra `tsv`-kolonnen.
