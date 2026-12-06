# ADR 0001: Chunking-strategi for cirkulæret

**Status:** Accepteret, 4. december 2026
**Gælder:** CIR1H nr. 9641 af 23/06/2026 (`data/C20260964109.pdf`)

## Kontekst

OkBot skal citere bestemmelser ordret og henvise præcist til kilden. Chunken er derfor både det, der søges i, og det, der citeres. Cirkulæret har denne struktur:

- Overenskomstaftalen med § 1-27 (og § 2 a-2 d) i 7 kapitler, delt i "Stk." og nogle steder i nummererede punkter.
- 8 bilag, hvor hvert bilag starter forfra ved § 1. Et paragrafnummer er altså ikke unikt alene.
- Bilag 1, Centrale tillæg, er en tabel (navn, beskrivelse, reference) uden paragraffer.
- 85 paragraffer i alt (inkl. bilag) med en median på cirka 400 tegn. Få er lange: § 13 (cirka 2.800), Bilag 4 § 1 (cirka 3.300) og Bilag 7 § 10 (cirka 4.300).
- Forrest står "Generelle bemærkninger" (punkt a-i), et resumé af ændringerne.

## Beslutning

1. **Én chunk pr. paragraf.** En bestemmelse er den mindste enhed, der giver mening alene, og den enhed, der citeres.
2. **Lange paragraffer deles på stykker.** Er en paragraf over 1.500 tegn (cirka 350 tokens), bliver hvert "Stk." sin egen chunk. Paragraffens overskrift følger med, så stykket giver mening alene.
3. **Bilag 1 chunkes pr. tillæg.** Én chunk pr. række, med tillæggets navn som overskrift og beskrivelse og reference som tekst.
4. **En chunk identificeres af bilag + paragraf + stk.** Kolonnerne `bilag`, `kapitel`, `paragraf`, `stk`, `side`, `overskrift` og `tekst` bruger cirkulærets egne begreber (ubiquitous language), så der ikke er nogen oversættelse mellem kilde, kode og kildehenvisning. `bilag` er NULL for selve overenskomstaftalen.
5. **De generelle bemærkninger indekseres ikke.** De er et resumé, ikke bestemmelsen, og alt, hvad de nævner, står i paragrafferne.
6. **Støj fjernes før chunking:** sidehoveder ("CIR1H nr 9641 af 23/06/2026" og sidetal), orddeling over linjeskift og underskrifter.
7. **Henvisninger ("jf. § 8") bliver stående i teksten** og følges ikke automatisk.

## Konsekvenser

- Kildehenvisningen kommer direkte fra kolonnerne, fx "Bilag 6, § 8" eller "§ 13, stk. 2", og ikke fra sprogmodellen.
- Korte chunks giver præcise embeddings og korte citater. Til gengæld kan et svar, der kræver flere bestemmelser, have brug for flere chunks (top-k).
- En chunk fra et stykke mangler resten af paragraffen. Overskriften dæmper det, men en henvisning som "jf. stk. 1" kan stå alene.
- § 13, stk. 2 (cirka 2.500 tegn, en nummereret liste) er stadig over grænsen, fordi den ikke har flere stykker at dele på. Den bliver én chunk.
- Grænsen på 1.500 tegn er et kvalificeret gæt. Den måles ikke, fordi den kun ændrer få chunks. Fase 6 (eksperiment 2) måler i stedet selve valget: bestemmelser mod faste tekstblokke på 500 tegn uden overlap.
- Parseren læser PDF-versionen med ordenes position, ikke HTML-versionen. PDF'en giver sidetal til kolonnen `side`, og tabellen i Bilag 1 kan skilles ad i kolonner ud fra ordenes x-position. En simpel tekstudtrækning ville blande kolonnerne sammen. Overskrifter kendes på fed skrift.

## Fravalgte alternativer

- **Faste tekstblokke (fx 500 tegn med overlap):** simpelt, men skærer midt i bestemmelser, så et citat kan starte eller slutte midt i en sætning, og en chunk kan ikke henføres til én paragraf.
- **Én chunk pr. stykke overalt:** giver mange meget små chunks uden sammenhæng, fx et "Stk. 3", der kun giver mening med stk. 1.
- **Én chunk pr. kapitel:** for store til præcise embeddings og for lange til at citere.
