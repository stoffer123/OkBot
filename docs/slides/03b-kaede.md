# Slide 3b: Sådan svarer OkBot

**Status:** udkast (tilføjet i deck'et)

## På sliden

**Overskrift:** Sådan svarer OkBot

Fem trin som en kæde:

1. **Spørgsmål:** brugerens egne ord. En opfølgning omskrives først, så den kan stå alene
2. **Søgning:** betydning (embeddings) og ord (BM25), slået sammen. Ingen sprogmodel
3. **4 kilder:** de 4 bedste af 139 bestemmelser, hver med id og henvisning
4. **Modellen peger:** vælger kilde-id'er og skriver en kort forklaring (gpt-6-luna)
5. **Koden citerer:** hele bestemmelsen ordret, med henvisning og TR/HR nederst. Ingen sprogmodel

Nederst: „Søgningen finder. Modellen peger. Koden citerer.“

## Det siger du

Overblik på 20 sekunder, før metodevalgene. Søgningen er ikke en sprogmodel: embeddings laver tekst om til tal, og BM25 tæller ord. Sprogmodellen bruges kun i trin 4 (og til at omskrive en opfølgning). Modellen skriver aldrig selv citatet: den peger på et kilde-id, og koden indsætter teksten ordret.
