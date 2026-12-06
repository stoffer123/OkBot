# ADR 0004: Modellen peger på kilder, koden citerer

**Status:** Accepteret, 6. december 2026

## Kontekst

Botten skal citere cirkulæret ordret med henvisning og må ikke fortolke (ai-beslutninger 4.3). En sprogmodel kan omskrive, forkorte eller blande tekst sammen, selv med temperatur 0, og den kan skrive en paragraf, der ikke findes. Fase 3 viste også, at tærsklen ikke kan skille afvisninger ad: "tandlæge" (står ikke i cirkulæret) fik bedste cosinus 0,476 og "felten" (står der) 0,485. Det er altså modellen, der skal afgøre, om konteksten svarer på spørgsmålet.

## Beslutning

- Konteksten nummererer de top-k chunks fra 1 til k i det enkelte kald: `<kilde id="1" henvisning="§ 18, stk. 3">…</kilde>`.
- Modellen svarer i JSON: `{"kilder": [1, 3], "forklaring": "…", "eksempel": "…"}`. Den skriver aldrig selv citater eller henvisninger.
- Koden slår hvert id op og citerer **hele** chunken ordret med dens henvisning. En chunk er én bestemmelse eller ét stykke (ADR 0001), så den giver mening alene. Den er højst 2.542 tegn og typisk omkring 300.
- Svaret har én forklaring og højst ét eksempel. Eksemplet er valgfrit (`null`) og må kun bruge tal og betingelser fra citaterne.
- En **tom kildeliste er en afvisning**. Koden viser en fast tekst ("Det kan jeg ikke finde i cirkulæret") og henviser til TR/HR. Henviser cirkulæret selv videre til en anden aftale (fx ferieaftalen i § 15), er det et almindeligt svar med citat af den bestemmelse.
- Ugyldigt JSON eller et id uden for 1 til k giver en fejl, og der prøves ikke igen. Dubletter fjernes.

## Konsekvenser

- Et citat kan ikke være forkert gengivet, fordi modellen aldrig skriver det. Henvisningen kan heller ikke pege på en paragraf, der ikke er hentet. Fase 6 måler derfor kun, om modellen **valgte** de rigtige kilder.
- Afvisningen er deterministisk og let at måle: en tom liste.
- Citatet kan være længere end nødvendigt, når kun én sætning i en chunk svarer på spørgsmålet.
- Modelfejl bliver synlige som fejl i evalueringen i stedet for at gemme sig som afvisninger.

## Fravalgte alternativer

- **Modellen skriver uddraget, og koden tjekker, at det står ordret:** citatet bliver mere præcist, men garantien bliver erstattet af et tjek, der kan fejle.
- **Henvisningen som kilde-id** (`"§ 18, stk. 3"`): modellen skriver igen paragrafnumre og kan skrive nogle, der ikke er i konteksten.
- **Modellen skriver selv afvisningen:** det er netop der, den begynder at rådgive ("det står ikke her, men normalt …").
- **Et ugyldigt svar bliver til en afvisning:** brugeren ser ingen fejl, men fejlene gemmer sig som "korrekte afvisninger" i evalueringen.
