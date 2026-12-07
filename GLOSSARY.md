# OkBot

En kildetro chatbot over overenskomsten for konstabelgruppen i Hæren. Ordlisten bruger cirkulærets egne begreber; brugernes hverdagsord står under _Undgå_, så botten forstår dem, men svarer med cirkulærets ord.

## Sprog

### Cirkulæret

**Cirkulære**:
Én version af overenskomstdokumentet, fx CIR1H nr. 9641.
_Undgå_: overenskomst, dokument

**Overenskomstaftalen**:
Cirkulærets hoveddel med § 1-27, i modsætning til bilagene.

**Bilag**:
En selvstændig del bagest i cirkulæret med sin egen paragrafnummerering, der starter forfra ved § 1.

**Bestemmelse**:
En paragraf, et tillæg eller et bilags indledning: den mindste del af cirkulæret, der giver mening alene.

**Stykke**:
En nummereret del af en paragraf ("Stk. 2.").

**Tillæg**:
Én række i Bilag 1 med navn, beløb og reference, fx "FN-tillæg (IP)".

### Søgning og svar

**Chunk**:
Den enhed, der søges i og citeres: en hel bestemmelse eller ét stykke af en lang bestemmelse.

**Henvisning**:
Den læsbare angivelse af, hvor en chunk står i cirkulæret, fx "Bilag 6, § 8, stk. 2".
_Undgå_: kildehenvisning, kilde

**Kilde-id**:
Det nummer, en chunk har blandt kilderne (de chunks, modellen får som kontekst), og som modellen peger på i sit svar. Ikke det samme som henvisningen.

**Citat**:
En hel chunks tekst, gengivet ordret i svaret med sin henvisning. Et svar kan have flere citater.
_Undgå_: uddrag

**Forklaring**:
Bottens egne ord om, hvad citaterne siger, evt. med et eksempel. Vises markeret for sig, så den ikke forveksles med cirkulærets ord.

**Samtale**:
De spørgsmål og svar, en bruger har haft med botten, mens fanen er åben. Gemmes ikke.

**Opfølgning**:
Et spørgsmål, der bygger på samtalen før, fx "Hvad så efter prøvetiden?". Kan ikke forstås alene.

**Selvstændigt spørgsmål**:
En opfølgning skrevet om, så den kan forstås uden samtalen. Det er det, der søges på.

**Afvisning**:
Når botten svarer, at noget ikke står i cirkulæret, uden citater, og henviser til TR eller HR. Henviser cirkulæret selv videre til en anden aftale (fx ferieaftalen), er det et svar med citat af den bestemmelse, ikke en afvisning.

### Evaluering

**Testsæt**:
De faste spørgsmål, botten måles på, hvert med type og facit. Skrevet før søgningen blev bygget.

**Facit**:
De henvisninger, et testspørgsmål forventer, at botten finder og citerer. Et spørgsmål, der ikke står i cirkulæret, har intet facit.
_Undgå_: forventet paragraf, rigtigt svar

**Blok**:
En fast tekstblok på 500 tegn, skåret uden hensyn til bestemmelserne. Findes kun i eksperimentet med chunking, som alternativet til chunks; botten bruger aldrig blokke.

**Hovedkørsel**:
Evalueringen med bottens egne indstillinger, som eksperimenterne sammenlignes med.

### Personel

**Ufaglært konstabel**:
En konstabel, der endnu ikke har faglært basisløn, og derfor får den laveste basisløn i overenskomsten.
_Undgå_: almindelig konstabel (brugernes hverdagsord for netop denne gruppe)

**Faglært konstabel**:
En konstabel med faglært basisløn, som er højere end den ufaglærtes.
