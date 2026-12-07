# ADR 0006: Samtalen bruges til at forstå spørgsmålet, ikke til at svare

**Status:** Accepteret, 7. december 2026

## Kontekst

Botten husker samtalen, så brugeren kan spørge videre (ADR 0005). Den almindelige måde at bygge en chatbot med hukommelse på er at sende hele samtalen med i hvert kald, så modellen svarer med alt det, der er sagt før.

OkBot er bygget på, at hvert svar er kildetro: citaterne er cirkulærets ord, og forklaringen må kun sige, hvad citaterne lige under den siger (ADR 0004, ai-beslutninger 5.1). Det er det, brugeren kan tjekke, og det er det, evalueringen vurderer (forklaring 1-3).

## Beslutning

Samtalen bruges kun ét sted: til at skrive en opfølgning om til et selvstændigt spørgsmål (ADR 0005). Søgningen og svarkaldet ser kun det selvstændige spørgsmål og de hentede kilder, aldrig samtalen. Hvert svar bliver skrevet, som om det var det første spørgsmål.

## Konsekvenser

- **Kildetroskaben holder i en samtale.** Forklaringen kan ikke sige "som nævnt er varslet 3 måneder" ud fra et tidligere svar. Alt, hvad den siger, kan tjekkes mod citaterne lige under den. Det er hovedgrunden.
- **Samtalen forurener ikke svarene.** Et forkert eller upræcist svar tidligt i samtalen smitter ikke af på de næste. Modellen kan ikke glide væk fra cirkulæret, fordi den har snakket sig ind i noget.
- **En lang samtale koster ikke mere.** Svarkaldet har samme størrelse i tur 1 og tur 20. Kun omskrivningen ser samtalen, og den ser højst 3 ture.
- **Evalueringen gælder stadig.** Testsættet måler enkelte spørgsmål, og et svar i en samtale er bygget på præcis samme måde.
- **Prisen:** botten kan ikke sammenligne eller sammenfatte på tværs af svar ("hvad er forskellen på det, du sagde før, og det her?"), medmindre det selvstændige spørgsmål selv fører til begge bestemmelser. Og misforstår omskrivningen opfølgningen, svarer botten korrekt på det forkerte spørgsmål. Derfor viser svaret "Søgte efter: …" (ADR 0005).

## Fravalgte alternativer

- **Hele samtalen med i svarkaldet:** den almindelige chatbot. Svarene kan bygge videre på hinanden, men forklaringen kan påstå noget, der ikke står i citaterne under den, og en lang samtale bliver dyrere og mere uforudsigelig.
- **Tidligere citater med som ekstra kilder i svarkaldet:** kildetroskaben holder, fordi de er kilder, men konteksten vokser med samtalen, og gamle citater kan blive valgt til et spørgsmål, de ikke svarer på.
