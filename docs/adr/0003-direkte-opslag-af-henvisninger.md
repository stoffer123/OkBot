# ADR 0003: Henvisninger i spørgsmålet slås op direkte, ikke søges

**Status:** Accepteret, 6. december 2026

## Kontekst

Planen lader BM25 tage præcise opslag som "Hvad står der i Bilag 6, § 8?" (testspørgsmål 12). Det virkede ikke, fordi henvisningen kun står i metadata (kolonnerne bilag, paragraf, stk) og hverken er med i embeddingen eller i `tsv` (ai-beslutninger 2.2).

At lægge henvisningen ind i `tsv` løser det ikke. BM25 ser kun en pose ord uden rækkefølge, så "Bilag 6, § 8" og "Bilag 8, § 6" giver de samme ord (bilag, 6, 8). Begge paragraffer findes i cirkulæret. På samme måde adskiller "§ 2 d" sig fra "§ 2 a/b/c" med kun ét bogstav.

## Beslutning

- `Paragrafopslag` finder henvisninger i spørgsmålet med et regulært udtryk: `[Bilag N,] § X [bogstav] [, stk. N]`. Uden "Bilag" menes selve overenskomstaftalen.
- De chunks, henvisningen peger på, hentes fra kolonnerne og står først i resultatet med scoren ∞, i cirkulærets rækkefølge. Søgningen fylder resten af top-k uden dubletter.
- Er stykket nævnt, og er paragraffen delt på stykker, er det kun det stykke.
- Et opslag afvises ikke af tærsklen, fordi paragraffen er nævnt ved navn og findes.
- Opslaget gælder ens for semantisk, BM25 og hybrid (ligesom tærsklen), så eksperiment 1 kun måler selve rangeringen.

## Konsekvenser

- Spørgsmål 9 ("§ 13") og 12 ("Bilag 6, § 8") rammer nr. 1, og opslaget er deterministisk og let at teste.
- Det kræver hverken nyt skema eller genindeksering.
- Kun henvisninger med §-tegn genkendes. "paragraf 13" og "bilag 6" uden paragraf findes stadig kun af søgningen.
- En paragraf med flere stykker end top-k (fx § 18 med 6 stykker) fylder hele top-k, når hele paragraffen er nævnt.

## Fravalgte alternativer

- **Henvisningen i `tsv`:** én linje i skemaet, men BM25 kan ikke skelne "Bilag 6, § 8" fra "Bilag 8, § 6".
- **Henvisningen i embeddingen:** embeddings fanger tal og paragrafnumre dårligt (ai-beslutninger 2.2).
- **Ingen ændring:** spørgsmål 9 og 12 ville fejle i fase 6.
