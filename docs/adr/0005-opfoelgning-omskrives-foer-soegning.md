# ADR 0005: En opfølgning omskrives til et selvstændigt spørgsmål før søgningen

**Status:** Accepteret, 7. december 2026 (afløser ai-beslutninger 5.2)

## Kontekst

Brugeren skal kunne spørge videre til et svar, fx først "Hvor lang tids varsel skal jeg have, hvis de vil af med mig?" og så "Hvad så efter prøvetiden?". Indtil nu gik hvert spørgsmål alene gennem `RagService` (ai-beslutninger 5.2).

Problemet er søgningen, ikke modellen. Botten kan kun citere det, søgningen finder (ADR 0004). En opfølgning som "Hvad så efter prøvetiden?" har hverken ordene til BM25 ("opsigelse", "varsel") eller betydningen til en embedding. Søgningen vil derfor finde noget forkert, og botten vil afvise eller citere noget irrelevant.

## Beslutning

- Når der er en samtale før spørgsmålet, beder koden først modellen om at skrive opfølgningen om til et **selvstændigt spørgsmål**: et spørgsmål, der kan forstås uden samtalen, fx "Hvad er arbejdsgivers afskedigelsesvarsel efter prøvetiden?".
- Søgningen og resten af kæden kører på det selvstændige spørgsmål, præcis som i dag. Det første spørgsmål i en samtale omskrives ikke.
- Omskrivningen er et ekstra, kort kald med effort None og temperatur 0.
- Omskrivningen ser de sidste 3 ture af samtalen. For hver tur: det selvstændige spørgsmål (ikke det, brugeren skrev, så kæder af opfølgninger ikke bliver mere og mere uklare), henvisningerne på citaterne (ikke teksten) og forklaringen, eller "afvist". Det er få hundrede tokens. 3 ture er et kvalificeret gæt.
- Ved en opfølgning viser svaret det selvstændige spørgsmål i en lille grå linje ("Søgte efter: …"). Så kan brugeren selv se, om botten forstod spørgsmålet, og spørge igen. En forkert omskrivning giver ellers et korrekt svar på et andet spørgsmål, som brugeren ikke kan se er forkert.
- Svarkaldet ser kun det selvstændige spørgsmål og kilderne, ikke samtalen. Samtalen bruges alene til omskrivningen. Ellers kunne forklaringen gentage noget fra et tidligere svar, som citaterne under den ikke viser, og kildetroskaben kunne ikke tjekkes ud fra svaret alene.

## Konsekvenser

- Søgning, kilder, citater og afvisning (ADR 0001-0004) er uændrede. Testsættets spørgsmål er alle første spørgsmål, så evalueringen fra fase 6 gælder stadig.
- Omskrivningen måles med et lille testsæt, `data/opfoelgninger.csv`: 5 samtaler med første spørgsmål, opfølgning og facit for opfølgningen. `eval --opfoelgninger` søger med opfølgningen både rå og omskrevet og sammenligner hit@4. Kun én ting ændres, ligesom i de andre eksperimenter.
- Ét ekstra modelkald pr. opfølgning: mere tid og flere tokens.
- Et nyt sted, hvor modellen kan tage fejl: en dårlig omskrivning giver en forkert søgning. Det selvstændige spørgsmål skrives i log-linjen, så fejlen kan ses.
- Samtalen huskes kun, mens fanen er åben, og "Ryd" i chatvinduet glemmer den. Der gemmes stadig intet, brugerne skriver.
- Målt 7/12-2026 (`resultater/2026-12-07-1445-opfoelgninger.csv`): søgning med opfølgningen rå gav hit@4 3/5 og recall 0,5; omskrevet 5/5 og 1. Svarene citerede alle facit og blev ikke afvist. De to rå fejl var "Får jeg også noget for weekenderne derude?" og "Hvornår får jeg den faglærte?", hvor ordene først giver mening med samtalen.

## Fravalgte alternativer

- **Søg på forrige og nye spørgsmål sat sammen:** intet ekstra kald, men skifter brugeren emne ("Og hvad med pension?"), trækker det gamle emne søgningen i den forkerte retning.
- **Omskrivningen ser kun det forrige spørgsmål:** billigst, men "og § 12, som du nævnte før?" virker ikke, når § 12 kun stod i et svar eller var to ture tilbage.
- **Omskrivningen ser hele samtalen med citaterne:** dyrt og langsomt i en lang samtale, og citatteksten hjælper ikke med at omskrive.
- **Svarkaldet ser også samtalen:** modellen kan skrive "som nævnt før", men forklaringen kan så påstå noget, der ikke står i det nye svars citater.
- **Genbrug forrige svars citater som kilder og søg kun på det nye spørgsmål:** godt til "forklar det nærmere", men en opfølgning, der kræver en ny bestemmelse, kan det vage spørgsmål ikke selv finde.
