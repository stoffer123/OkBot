# Slide 8: Model og parametre

**Status:** gennemgået

## På sliden

**Overskrift:** Modellen peger, koden citerer

- **Casen sagde:** retrieval finder bestemmelsen, og koden indsætter citatet. Derfor en lille, hurtig model (gpt-6-luna) uden ræsonnement (effort "none") og lav temperatur
- **Sådan gjorde jeg:** gpt-6-luna, effort None, temperatur 0, max 1.500 output-tokens. Modellen svarer med kilde-id'er og en forklaring, og koden citerer hele chunken ud fra id'et. Skærmbillede af `src/OkBot.Core/Generering/RagService.cs`, linje 65-86
- **Testsættet viste:** stabil = samme citater, når spørgsmålet stilles 3 gange

| Indstilling | Stabile svar | Fejl |
|---|---|---|
| None, temperatur 0 | 22 af 23 | 0 |
| None, temperatur 1 | 20 af 23 | 1 (ugyldigt svar) |
| Low (med ræsonnement) | 20 af 23 | 0 |

## Det siger du

- Søgningen finder bestemmelserne. Modellen skal kun vælge, hvilke af de 4 kilder der svarer, og forklare dem kort. Det kræver ikke ræsonnement, så en lille, hurtig og billig model er nok.
- Modellen skriver aldrig selv citatet. Den peger på kilde-id'er, og koden indsætter teksten ordret. Så kan citatet ikke blive ændret eller opfundet.
- Temperatur 0 betyder, at modellen vælger det mest sandsynlige ord hver gang. Så giver samme spørgsmål de samme citater. Det handler om stabilitet: brugeren skal få samme svar som sin kollega.
- Ved temperatur 1 er teksten stadig fornuftig, men den varierer: 20 af 23 svar var stabile mod 22 af 23, og ét svar fik et forkert tegn, så JSON'en gik i stykker. Ved temperatur 0 skete det ikke. Derfor temperatur 0, når formatet og citaterne skal være ens hver gang.
- Ræsonnement (Low) hjalp ikke. Svarene blev mindre stabile, og til fritidsjobbet citerede den Bilag 7 i stedet for at afvise.
- API-nøglen: lokalt i user secrets, i drift som miljøvariabel. Den ligger kun på serveren og når aldrig browseren.

## Pas på

- **Temperatur 0 forhindrer ikke hallucinationer.** Det gør reglerne i prompten og det, at koden citerer. Temperaturen gør svarene stabile. Sig "stabil" eller "samme svar hver gang", ikke "den kan ikke hallucinere".
- **Søgningen er ikke kun vektorer.** Den er hybrid: vektorer og nøgleord.

## Hvis censor spørger

- **Hvorfor ikke 23 af 23 ved temperatur 0?** Temperatur 0 er ikke helt deterministisk hos OpenAI. Ét spørgsmål (14, kvalifikations- og funktionstillæg) citerede ikke de samme bestemmelser alle 3 gange.
- **Skrev den ikke volapyk ved temperatur 1?** Nej. OpenAI's skala går fra 0 til 2. Ved 1 er teksten normal, men varierer lidt. Tilfældige bogstaver kommer først tæt på 2, hvor modellen også vælger meget usandsynlige ord. Det ugyldige svar ved 1 (spørgsmål 11, anciennitetstillæg) var korrekt i indholdet, men sluttede med et løst `,""` efter eksemplet. Det er ikke gyldig JSON, så koden afviste svaret og talte det som en fejl.
- **Hvorfor kan Low ikke køre med temperatur 0?** Modellen tager kun imod temperatur ved effort None. Derfor blev der lavet tre kørsler, så hver sammenligning kun ændrer én ting.
- **Kan max tokens skære citatet af?** Nej. Citatet indsættes af koden og tæller ikke med i modellens output. 1.500 er rigeligt til kilde-id'er og forklaring (ca. 80 tokens i gennemsnit).
