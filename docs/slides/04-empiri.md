# Slide 4: Empiri

**Status:** gennemgået

## På sliden

**Overskrift:** Empiri: et testsæt fra hverdagen

- **Casen sagde:** 20 typiske spørgsmål ud fra egne erfaringer
- **Sådan gjorde jeg:** 23 spørgsmål i fem typer og 5 opfølgninger, hver med facit: de bestemmelser, svaret skal citere
- Skærmbillede af `data/testsaet.csv`, linje 1-8 (overskrift og hverdagssprog)

| Type | Antal | Eksempel |
|---|---|---|
| Hverdagssprog | 7 | Får jeg noget ekstra, når vi ligger i felten en uge? |
| Præcise | 6 | Hvor meget er FN-tillægget? |
| Flere bestemmelser | 5 | Jeg skal udsendes i 6 måneder. Hvilke tillæg får jeg, og hvordan optjener jeg frihed? |
| Henviser videre | 2 | Ferie, barsel |
| Står ikke | 3 | Fitnesskort, fritidsjob, tandlæge |

- 5 kørsler, der hver ændrer én ting

**Hvert spørgsmål tjekkes to steder**

1. **Søgningen:** fandt den den rigtige paragraf blandt de 4, modellen fik at se?
2. **Svaret:** citerede botten de rigtige paragraffer? Sagde den fra, når svaret ikke står der? Svarede den det samme hver gang?

Så kan jeg se, om en fejl skyldes søgningen eller modellen.

## Det siger du

- Spørgsmålene er dem, jeg kan huske, at konstabler typisk spurgte om: løn, tillæg, frihed, opsigelse.
- Jeg har finpudset dem med Claude for at få forskellige formuleringer, så evalueringen bliver bredere end mit eget sprog.
- De er skrevet, før søgningen blev bygget, så de ikke er tilpasset det, botten kan finde. Skriver man spørgsmålene bagefter, vælger man ubevidst dem, botten klarer.
- "Står ikke" og "henviser videre" er med, fordi en kildetro bot også skal vise, at den ved, hvornår den skal sige fra.
- Søgning og svar måles hver for sig, fordi modellen kun kan citere det, søgningen har fundet. Så kan jeg se, hvor en fejl opstår:
  - Spørgsmål 5 (varsel): § 18, stk. 3 er blandt de 4 kilder, og botten citerer den. Begge trin virker.
  - Spørgsmål 3 (felten): ingen af de 4 kilder er de rigtige, og botten afviser. Det er søgningen, der fejler. Modellen gør det rigtige, når den ikke gætter.

- **Præcise spørgsmål** opstår, når TR eller føreren nævner en paragraf, når man ser et tillæg på lønsedlen, eller når botten selv har vist en henvisning. Casen nævner selv de to slags spørgsmål: hverdagssprog og præcise.
- Analogi: bibliotekaren skal lægge den rigtige bog på bordet (søgningen), og du skal pege på den rigtige side (modellen).

## Pas på

- **"Har Claude tilpasset spørgsmålene til cirkulærets ord?"** Nej, formålet var variation i formuleringen. Hverdagssprog er netop skrevet uden cirkulærets fagudtryk.
- **"23 spørgsmål er ikke ret mange."** Enig. Tallene viser retninger, ikke statistisk sikre forskelle. En forskel på 1-2 spørgsmål kan være tilfældig.
- **"Hvorfor 23 og ikke 20?"** Ferie og barsel viste sig at henvise videre til andre aftaler, hvilket er et korrekt svar. Derfor kom 2 nye "står ikke"-spørgsmål til, så afvisning måles på 3 spørgsmål og ikke kun ét.
