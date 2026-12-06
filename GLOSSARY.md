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
Det id, modellen peger på i sit svar for at angive en chunk. Ikke det samme som henvisningen.

**Afvisning**:
Når botten svarer, at noget ikke står i cirkulæret, og henviser videre til TR, HR eller den aftale, cirkulæret henviser til.

### Personel

**Ufaglært konstabel**:
En konstabel, der endnu ikke har faglært basisløn, og derfor får den laveste basisløn i overenskomsten.
_Undgå_: almindelig konstabel (brugernes hverdagsord for netop denne gruppe)

**Faglært konstabel**:
En konstabel med faglært basisløn, som er højere end den ufaglærtes.
