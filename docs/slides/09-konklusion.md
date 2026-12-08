# Slide 9: Konklusion

**Status:** gennemgået

## På sliden

**Overskrift:** Konklusion

**Det virker**
- Ordrette citater med kildehenvisning: koden citerer, modellen peger
- Siger fra: 3 af 3 spørgsmål, der ikke står i cirkulæret, blev afvist
- Stabilt: 22 af 23 spørgsmål fik de samme citater 3 gange
- Opfølgninger: søgningen fandt den rigtige bestemmelse i 5 af 5 efter omskrivning

**Det virker ikke endnu**
- Konkret opgavetype: spørgsmålene om felten og udsendelse finder ikke de rigtige bestemmelser
- Ingen eksempler i forklaringerne, selvom casen lovede det
- Botten kender ikke brugerens ansættelsesform

**Næste skridt:** bedre søgning på opgavetyper, ansættelsesform på brugeren, test med rigtige konstabler

## Det siger du

Svaret på problemformuleringen, i tre sætninger:

1. **Hvordan:** ved at lade søgningen finde bestemmelserne, lade modellen pege på kilderne og lade koden citere dem ordret, med en lille model uden ræsonnement, temperatur 0 og faste regler i prompten.
2. **Det lykkedes:** svarene bygger på ordrette citater med kildehenvisning, og botten siger fra i stedet for at gætte.
3. **Det lykkedes ikke helt:** "for en konkret opgavetype". Når spørgsmålet handler om en opgave som felt eller udsendelse, finder søgningen ikke bestemmelserne. Kildetroskaben er løst af designet. Flaskehalsen er søgningen.

## Pas på

- Sig ikke "frit tilgængelig". OkBot er en prototype, der kører lokalt.
- Kald cirkulæret det samme som i casen: overenskomsten for konstabelgruppen (CIR1H nr. 9641).
- "Lav frihed til at tolke" kommer fra reglerne i prompten og fra, at koden citerer. Temperatur 0 giver stabilitet.
