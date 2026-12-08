# Slide 7: Prompting

**Status:** gennemgået

## På sliden

**Overskrift:** Prompten: regler, kilder og eksempler

- **Casen sagde:** faste regler i system instructions, kilderne i XML-tags med kilde-id, few-shot med et "står ikke"-eksempel
- **Sådan gjorde jeg:**
  - Regler: svar kun ud fra kilderne, fortolk ikke, giv ingen råd, og svar med en tom kildeliste, når ingen kilde svarer. Skærmbillede af `src/OkBot.Core/Generering/RagPrompt.cs`, linje 16-25
  - Kilderne: `<kilde id="1" henvisning="§ 18, stk. 3">…</kilde>`
  - 3 few-shot-eksempler: et svar, et der henviser videre, og en afvisning ("Må jeg have skæg i tjenesten?" → tom kildeliste). Skærmbillede af afvisningen, `RagPrompt.cs`, linje 124-130
- **Testsættet viste:** 3 af 3 "står ikke"-spørgsmål blev afvist. Uden few-shot: 19 af 23 korrekte afvisninger mod 20 af 23, men kun 1.420 tokens ind pr. svar mod 2.316

## Det siger du

- Sprogmodeller er trænet til at være hjælpsomme og vil helst svare. Afvisningseksemplet viser, at en tom kildeliste er et helt normalt svar. Så ligger afvisningen nærmere end at tolke eller svare udenom.
- Modellen skriver ikke selv afvisningen. Den svarer med en tom kildeliste, og så skriver koden den faste afvisningstekst. Modellen kan altså ikke gøre en afvisning til et godt råd.
- Hvert eksempel har en kilde, der ikke er relevant, så modellen lærer at vælge og ikke bare tage alle kilder.
- Kilde-id'et er det, modellen peger på. Det bruger koden til at citere (næste slide).

## Hvis censor spørger

- **Gør few-shot en forskel?** Kun lidt i testsættet: ét spørgsmål mere afvises korrekt, og citaterne er en anelse mere præcise. Det koster ca. 900 tokens ekstra pr. svar. Jeg beholdt eksemplerne, fordi en forkert afvisning eller et forkert citat er den dyreste fejl i en kildetro bot.
- **Hvorfor ikke en tærskel på lighed i stedet?** Den blev afprøvet. Den kunne ikke skelne "står ikke" fra hverdagssprog, så afvisningen kommer fra prompten.
- **Hvorfor kom der ingen eksempler i svarene, når few-shot viser et?** Formatet siger, at eksemplet skal være `null`, hvis der ikke er et meningsfuldt eksempel. Modellen valgte `null` hver gang. Det er en afvigelse fra casen (se konklusionen).
