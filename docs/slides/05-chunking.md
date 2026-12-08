# Slide 5: Chunking og vektordatabase

**Status:** gennemgået

## På sliden

**Overskrift:** Én chunk = én bestemmelse

- **Casen sagde:** cirkulæret deles efter sin egen struktur, og metadata gemmes i almindelige felter
- **Sådan gjorde jeg:** én chunk pr. paragraf. Lange paragraffer (over 1.500 tegn) deles på stykker, og Bilag 1 deles pr. tillæg. 139 chunks i alt. Skærmbillede af `db/schema.sql`, linje 19-35: bilag, paragraf, stk, side, tekst og embedding i samme række
- **Testsættet viste:** søgningen fandt den rigtige bestemmelse i 16 af 20 spørgsmål med én bestemmelse pr. chunk, mod 14 af 20 med faste blokke på 500 tegn

## Det siger du

- **Kildehenvisningen:** bilag + paragraf + stk. er bestemmelsens adresse, næsten som en nøgle. Henvisningen ("§ 18, stk. 3") bygges af kolonnerne, ikke af sprogmodellen. Et paragrafnummer er ikke nok alene, fordi hvert bilag starter forfra ved § 1.
- **Citatet:** koden citerer altid hele chunken. Når chunken er en hel bestemmelse, er citatet en hel bestemmelse fra start til slut. En blok på 500 tegn kan starte midt i en sætning og mangler en henvisning.
- **Søgningen:** en embedding er én vektor for hele chunken. Handler chunken om én ting, rammer den spørgsmålet præcist. En blok kan blande slutningen af én bestemmelse med starten af den næste, og så bliver vektoren udvandet.

## Hvis censor spørger

- **Hvorfor 1.500 tegn?** Et kvalificeret gæt, ikke målt. Det ændrer kun få chunks (fx § 13 og Bilag 7, § 10). Eksperimentet målte i stedet selve valget: bestemmelser mod blokke.
- **Hvorfor ingen overlap i blokkene?** Blokkene fik en gavmild regel: en blok tæller som fundet, hvis den har bare ét tegn fælles med den rigtige bestemmelse. Bestemmelserne vandt alligevel.
- **Hvor stor var forskellen?** Med semantisk søgning 16 mod 15, med nøgleordssøgning 14 mod 10, med hybrid 16 mod 14. Bestemmelserne vinder med alle tre metoder.
